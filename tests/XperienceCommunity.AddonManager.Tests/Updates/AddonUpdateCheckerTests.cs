using CMS.Core;

using Microsoft.Extensions.Options;

using NuGet.Versioning;

using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Updates;

public class AddonUpdateCheckerTests
{
    private sealed class FakeTimeProvider : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 9, 2, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class FakeInstalled(params InstalledAddon[] addons) : IInstalledAddonProvider
    {
        public InstalledAddon[] Addons { get; set; } = addons;
        public IReadOnlyList<InstalledAddon> GetInstalledAddons() => Addons;
    }

    private sealed class FakeSource : INuGetVersionSource
    {
        public int Calls { get; private set; }
        public Dictionary<string, Func<NuGetPackageInfo?>> Packages { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task<NuGetPackageInfo?> GetPackageAsync(string packageId, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Packages.TryGetValue(packageId, out var factory) ? factory() : null);
        }
    }

    private sealed class FakeEventLog : IEventLogService
    {
        public List<EventLogData> Events { get; } = [];
        public void LogEvent(EventLogData eventLogData) => Events.Add(eventLogData);
    }

    private static NuGetPackageInfo Package(string id, params string[] versions) =>
        new(id, versions.Select(v => new NuGetVersionEntry(NuGetVersion.Parse(v), true, null, null)).ToList());

    private static (AddonUpdateChecker checker, FakeSource source, FakeTimeProvider clock, FakeEventLog log) Build(AddonManagerOptions? options = null, params InstalledAddon[] installed)
    {
        var (checker, source, clock, log, _) = BuildWithInstalled(options, installed);
        return (checker, source, clock, log);
    }

    private static (AddonUpdateChecker checker, FakeSource source, FakeTimeProvider clock, FakeEventLog log, FakeInstalled installedProvider) BuildWithInstalled(AddonManagerOptions? options = null, params InstalledAddon[] installed)
    {
        var source = new FakeSource();
        var clock = new FakeTimeProvider();
        var log = new FakeEventLog();
        var installedProvider = new FakeInstalled(installed);
        var history = new AddonVersionHistory(new AddonVersionHistoryTests.InMemoryStore());
        var checker = new AddonUpdateChecker(installedProvider, source, Options.Create(options ?? new AddonManagerOptions()), log, clock, history);
        return (checker, source, clock, log, installedProvider);
    }

    [Fact]
    public async Task A_version_change_between_checks_shows_recently_updated_and_a_first_observation_does_not()
    {
        var (checker, source, clock, _, installedProvider) = BuildWithInstalled(null, new InstalledAddon("Acme.Widgets", "1.0.0", AddonSource.NuGet));
        source.Packages["Acme.Widgets"] = () => Package("Acme.Widgets", "1.0.0", "2.0.0");

        var first = await checker.GetOrCheckAsync(force: true, CancellationToken.None);
        Assert.Equal(AddonUpdateStatus.UpdateAvailable, first.Addons[0].Status);
        Assert.Null(first.Addons[0].UpdatedAtUtc);

        installedProvider.Addons = new[] { new InstalledAddon("Acme.Widgets", "2.0.0", AddonSource.NuGet) };
        clock.UtcNow = clock.UtcNow.AddDays(1);
        var second = await checker.GetOrCheckAsync(force: true, CancellationToken.None);

        Assert.Equal(AddonUpdateStatus.RecentlyUpdated, second.Addons[0].Status);
        Assert.Equal(clock.UtcNow, second.Addons[0].UpdatedAtUtc);

        clock.UtcNow = clock.UtcNow.AddDays(11);
        var third = await checker.GetOrCheckAsync(force: true, CancellationToken.None);
        Assert.Equal(AddonUpdateStatus.UpToDate, third.Addons[0].Status);
    }

    [Fact]
    public async Task Not_checked_rows_still_carry_the_recent_update_date()
    {
        var options = new AddonManagerOptions { AutoCheckOnLoad = false };
        var (checker, _, clock, _, installedProvider) = BuildWithInstalled(options, new InstalledAddon("Acme.Widgets", "1.0.0", AddonSource.NuGet));

        await checker.GetOrCheckAsync(force: false, CancellationToken.None);
        installedProvider.Addons = new[] { new InstalledAddon("Acme.Widgets", "2.0.0", AddonSource.NuGet) };
        clock.UtcNow = clock.UtcNow.AddHours(1);
        var result = await checker.GetOrCheckAsync(force: false, CancellationToken.None);

        Assert.Equal(AddonUpdateStatus.NotChecked, result.Addons[0].Status);
        Assert.Equal(clock.UtcNow, result.Addons[0].UpdatedAtUtc);
    }

    [Fact]
    public async Task First_load_with_auto_check_runs_the_check_and_caches_it()
    {
        var (checker, source, _, _) = Build(null, new InstalledAddon("Acme.Widgets", "1.0.0", AddonSource.NuGet));
        source.Packages["Acme.Widgets"] = () => Package("Acme.Widgets", "1.0.0", "2.0.0");

        var first = await checker.GetOrCheckAsync(force: false, CancellationToken.None);
        var second = await checker.GetOrCheckAsync(force: false, CancellationToken.None);

        Assert.True(first.Checked);
        Assert.Equal(1, first.UpdateCount);
        Assert.Same(first, second);
        Assert.Equal(1, source.Calls);
        Assert.Same(first, checker.Current);
    }

    [Fact]
    public async Task Force_re_checks_even_when_the_cache_is_fresh()
    {
        var (checker, source, _, _) = Build(null, new InstalledAddon("Acme.Widgets", "1.0.0", AddonSource.NuGet));
        source.Packages["Acme.Widgets"] = () => Package("Acme.Widgets", "1.0.0");

        await checker.GetOrCheckAsync(force: false, CancellationToken.None);
        await checker.GetOrCheckAsync(force: true, CancellationToken.None);

        Assert.Equal(2, source.Calls);
    }

    [Fact]
    public async Task Cache_expires_after_the_configured_duration()
    {
        var options = new AddonManagerOptions { CacheDuration = TimeSpan.FromHours(1) };
        var (checker, source, clock, _) = Build(options, new InstalledAddon("Acme.Widgets", "1.0.0", AddonSource.NuGet));
        source.Packages["Acme.Widgets"] = () => Package("Acme.Widgets", "1.0.0");

        await checker.GetOrCheckAsync(force: false, CancellationToken.None);
        clock.UtcNow = clock.UtcNow.AddMinutes(59);
        await checker.GetOrCheckAsync(force: false, CancellationToken.None);
        Assert.Equal(1, source.Calls);

        clock.UtcNow = clock.UtcNow.AddMinutes(2);
        await checker.GetOrCheckAsync(force: false, CancellationToken.None);
        Assert.Equal(2, source.Calls);
    }

    [Fact]
    public async Task Auto_check_off_with_nothing_cached_returns_not_checked_rows_without_calling_the_feed()
    {
        var options = new AddonManagerOptions { AutoCheckOnLoad = false };
        var (checker, source, _, _) = Build(options, new InstalledAddon("Acme.Widgets", "1.0.0", AddonSource.NuGet));

        var result = await checker.GetOrCheckAsync(force: false, CancellationToken.None);

        Assert.False(result.Checked);
        Assert.Null(result.CheckedAtUtc);
        Assert.Equal(AddonUpdateStatus.NotChecked, Assert.Single(result.Addons).Status);
        Assert.Equal(0, source.Calls);
        Assert.Null(checker.Current);
    }

    [Fact]
    public async Task A_failing_package_does_not_stop_the_others_and_is_logged_once()
    {
        var (checker, source, _, log) = Build(null,
            new InstalledAddon("Acme.Bad", "1.0.0", AddonSource.NuGet),
            new InstalledAddon("Acme.Good", "1.0.0", AddonSource.NuGet));
        source.Packages["Acme.Bad"] = () => throw new HttpRequestException("feed down");
        source.Packages["Acme.Good"] = () => Package("Acme.Good", "1.0.0", "1.5.0");

        var result = await checker.GetOrCheckAsync(force: false, CancellationToken.None);

        var bad = Assert.Single(result.Addons, a => a.PackageId == "Acme.Bad");
        Assert.Equal(AddonUpdateStatus.CheckFailed, bad.Status);
        Assert.Contains("feed down", bad.Error);
        var good = Assert.Single(result.Addons, a => a.PackageId == "Acme.Good");
        Assert.Equal(AddonUpdateStatus.UpdateAvailable, good.Status);
        Assert.True(result.HasFailures);
        Assert.Single(log.Events);
    }

    [Fact]
    public async Task Rows_keep_the_installed_order()
    {
        var (checker, source, _, _) = Build(null,
            new InstalledAddon("Acme.Alpha", "1.0.0", AddonSource.NuGet),
            new InstalledAddon("Acme.Beta", "1.0.0", AddonSource.Vendored));
        source.Packages["Acme.Alpha"] = () => Package("Acme.Alpha", "1.0.0");

        var result = await checker.GetOrCheckAsync(force: false, CancellationToken.None);

        Assert.Equal(new[] { "Acme.Alpha", "Acme.Beta" }, result.Addons.Select(a => a.PackageId).ToArray());
        Assert.Equal(AddonUpdateStatus.NotOnNuGet, result.Addons[1].Status);
    }
}
