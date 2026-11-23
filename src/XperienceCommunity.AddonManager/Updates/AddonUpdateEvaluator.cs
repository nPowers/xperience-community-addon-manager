using NuGet.Versioning;

using XperienceCommunity.AddonManager.Installed;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>
/// Pure comparison of an installed add-on against the versions NuGet reports.
/// </summary>
public static class AddonUpdateEvaluator
{
    /// <summary>Builds the listing row for one add-on.</summary>
    public static AddonUpdateInfo Evaluate(InstalledAddon installed, NuGetPackageInfo? package, DateTimeOffset checkedAtUtc)
    {
        if (package is null)
        {
            return Build(installed, AddonUpdateStatus.NotOnNuGet, latest: null, projectUrl: null, error: null, checkedAtUtc);
        }

        if (!NuGetVersion.TryParse(installed.InstalledVersion, out var installedVersion))
        {
            return Build(installed, AddonUpdateStatus.CheckFailed, latest: null, projectUrl: null,
                error: $"Installed version '{installed.InstalledVersion}' is not a valid NuGet version.", checkedAtUtc);
        }

        var listed = package.Versions.Where(v => v.Listed).OrderByDescending(v => v.Version).ToList();
        var latestAny = listed.FirstOrDefault();
        var latestStable = listed.FirstOrDefault(v => !v.Version.IsPrerelease);

        NuGetVersionEntry? latest;
        AddonUpdateStatus status;

        if (installedVersion.IsPrerelease)
        {
            latest = latestAny;
            status = latest is not null && latest.Version > installedVersion ? AddonUpdateStatus.UpdateAvailable : AddonUpdateStatus.UpToDate;
        }
        else if (latestStable is not null && latestStable.Version > installedVersion)
        {
            latest = latestStable;
            status = AddonUpdateStatus.UpdateAvailable;
        }
        else if (latestAny is not null && latestAny.Version > installedVersion)
        {
            latest = latestAny;
            status = AddonUpdateStatus.PrereleaseOnly;
        }
        else
        {
            latest = latestStable ?? latestAny;
            status = AddonUpdateStatus.UpToDate;
        }

        string latestText = (latest?.Version ?? installedVersion).ToNormalizedString();
        var installedEntry = listed.FirstOrDefault(v => v.Version == installedVersion);
        string? projectUrl = latest?.ProjectUrl ?? installedEntry?.ProjectUrl;

        return Build(installed, status, latestText, projectUrl, error: null, checkedAtUtc);
    }

    /// <summary>Builds a row for an add-on whose check threw.</summary>
    public static AddonUpdateInfo Failed(InstalledAddon installed, string error, DateTimeOffset checkedAtUtc) =>
        Build(installed, AddonUpdateStatus.CheckFailed, latest: null, projectUrl: null, error, checkedAtUtc);

    /// <summary>Builds a row for an add-on that has not been checked.</summary>
    public static AddonUpdateInfo NotChecked(InstalledAddon installed) =>
        Build(installed, AddonUpdateStatus.NotChecked, latest: null, projectUrl: null, error: null, checkedAtUtc: null);

    /// <summary>
    /// Stamps <paramref name="updatedAtUtc"/> on the row and, when it falls within <paramref name="window"/> of
    /// <paramref name="now"/> and nothing newer is listed, turns the status into <see cref="AddonUpdateStatus.RecentlyUpdated"/>.
    /// A pending update or a failed check is never hidden by the recent-update tag.
    /// </summary>
    public static AddonUpdateInfo WithRecentUpdate(AddonUpdateInfo row, DateTimeOffset? updatedAtUtc, DateTimeOffset now, TimeSpan window)
    {
        if (updatedAtUtc is null)
        {
            return row;
        }

        bool withinWindow = now - updatedAtUtc.Value <= window;
        bool quiet = row.Status is AddonUpdateStatus.UpToDate or AddonUpdateStatus.PrereleaseOnly or AddonUpdateStatus.NotOnNuGet;

        return row with
        {
            UpdatedAtUtc = updatedAtUtc,
            Status = withinWindow && quiet ? AddonUpdateStatus.RecentlyUpdated : row.Status
        };
    }

    private static AddonUpdateInfo Build(InstalledAddon installed, AddonUpdateStatus status, string? latest, string? projectUrl, string? error, DateTimeOffset? checkedAtUtc) =>
        new(installed.PackageId, installed.InstalledVersion, installed.Source, status, latest, projectUrl,
            projectUrl ?? NuGetPackagePage(installed.PackageId, latest), error, checkedAtUtc);

    private static string NuGetPackagePage(string packageId, string? version) =>
        version is null ? $"https://www.nuget.org/packages/{packageId}" : $"https://www.nuget.org/packages/{packageId}/{version}";
}
