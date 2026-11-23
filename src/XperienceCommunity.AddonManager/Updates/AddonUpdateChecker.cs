using CMS.Core;

using Microsoft.Extensions.Options;

using XperienceCommunity.AddonManager.Installed;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>Runs and caches the update check.</summary>
public interface IAddonUpdateChecker
{
    /// <summary>The last check result, or null when no check has run in this process.</summary>
    public AddonUpdateCheckResult? Current { get; }

    /// <summary>
    /// Returns the cached result when it is fresh; otherwise runs a check when <paramref name="force"/> is set or
    /// <see cref="AddonManagerOptions.AutoCheckOnLoad"/> is on. With auto-check off and nothing cached, returns the
    /// installed list with <see cref="AddonUpdateStatus.NotChecked"/> rows.
    /// </summary>
    public Task<AddonUpdateCheckResult> GetOrCheckAsync(bool force, CancellationToken cancellationToken);
}

/// <summary>Default <see cref="IAddonUpdateChecker"/>: in-memory cache with a TTL, one check at a time.</summary>
public sealed class AddonUpdateChecker : IAddonUpdateChecker
{
    internal const string EventSource = "AddonManager";
    internal const string EventCodeUpdateCheck = "UPDATECHECK";

    private readonly IInstalledAddonProvider installedAddonProvider;
    private readonly INuGetVersionSource versionSource;
    private readonly IOptions<AddonManagerOptions> options;
    private readonly IEventLogService eventLogService;
    private readonly TimeProvider timeProvider;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly IAddonVersionHistory versionHistory;

    public AddonUpdateChecker(
        IInstalledAddonProvider installedAddonProvider,
        INuGetVersionSource versionSource,
        IOptions<AddonManagerOptions> options,
        IEventLogService eventLogService,
        TimeProvider timeProvider,
        IAddonVersionHistory versionHistory)
    {
        this.installedAddonProvider = installedAddonProvider;
        this.versionSource = versionSource;
        this.options = options;
        this.eventLogService = eventLogService;
        this.timeProvider = timeProvider;
        this.versionHistory = versionHistory;
    }

    public AddonUpdateCheckResult? Current { get; private set; }

    public async Task<AddonUpdateCheckResult> GetOrCheckAsync(bool force, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var snapshot = Current;

        if (!force && snapshot is not null && !IsStale(snapshot, settings))
        {
            return snapshot;
        }

        if (!force && !settings.AutoCheckOnLoad)
        {
            // A stale snapshot beats nothing; with no snapshot at all, show the installed list unchecked.
            return snapshot ?? NotCheckedResult();
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            snapshot = Current;
            if (!force && snapshot is not null && !IsStale(snapshot, settings))
            {
                return snapshot;
            }

            var result = await RunCheckAsync(cancellationToken);
            Current = result;
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool IsStale(AddonUpdateCheckResult snapshot, AddonManagerOptions settings) =>
        snapshot.CheckedAtUtc is null || timeProvider.GetUtcNow() - snapshot.CheckedAtUtc.Value > settings.CacheDuration;

    private AddonUpdateCheckResult NotCheckedResult()
    {
        var now = timeProvider.GetUtcNow();
        var installed = installedAddonProvider.GetInstalledAddons();
        var rows = installed.Select(AddonUpdateEvaluator.NotChecked).ToList();

        return new AddonUpdateCheckResult(ApplyVersionHistory(rows, installed, now), CheckedAtUtc: null, Checked: false);
    }

    // Stamps each row with when its installed version was first seen, which turns quiet rows into "Updated recently"
    // inside the configured window. History failures are logged and never break the listing.
    private IReadOnlyList<AddonUpdateInfo> ApplyVersionHistory(List<AddonUpdateInfo> rows, IReadOnlyList<InstalledAddon> installed, DateTimeOffset now)
    {
        IReadOnlyDictionary<string, DateTimeOffset?> observed;
        try
        {
            observed = versionHistory.Observe(installed, now);
        }
        catch (Exception ex)
        {
            eventLogService.LogException(EventSource, "VERSIONHISTORY", ex);
            return rows;
        }

        var window = options.Value.RecentlyUpdatedWindow;
        return rows
            .Select(row => AddonUpdateEvaluator.WithRecentUpdate(row, observed.TryGetValue(row.PackageId, out var updatedAt) ? updatedAt : null, now, window))
            .ToList();
    }

    private async Task<AddonUpdateCheckResult> RunCheckAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var rows = new List<AddonUpdateInfo>();
        var failures = new List<string>();
        var installedAddons = installedAddonProvider.GetInstalledAddons();

        foreach (var installed in installedAddons)
        {
            try
            {
                var package = await versionSource.GetPackageAsync(installed.PackageId, cancellationToken);
                rows.Add(AddonUpdateEvaluator.Evaluate(installed, package, now));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                rows.Add(AddonUpdateEvaluator.Failed(installed, ex.Message, now));
                failures.Add($"{installed.PackageId}: {ex.Message}");
            }
        }

        if (failures.Count > 0)
        {
            eventLogService.LogWarning(EventSource, EventCodeUpdateCheck,
                $"The NuGet update check failed for {failures.Count} package(s):{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
        }

        return new AddonUpdateCheckResult(ApplyVersionHistory(rows, installedAddons, now), now, Checked: true);
    }
}
