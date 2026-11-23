using XperienceCommunity.AddonManager.Installed;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>Outcome of comparing an installed add-on with NuGet.</summary>
public enum AddonUpdateStatus
{
    /// <summary>No check has run yet (auto-check disabled and nobody pressed the button).</summary>
    NotChecked,

    /// <summary>The installed version is the newest listed version.</summary>
    UpToDate,

    /// <summary>A newer version is listed on NuGet.</summary>
    UpdateAvailable,

    /// <summary>Only a newer prerelease is listed; the installed version is stable.</summary>
    PrereleaseOnly,

    /// <summary>The package id is not on the feed.</summary>
    NotOnNuGet,

    /// <summary>The check for this package failed (network, parse); see <see cref="AddonUpdateInfo.Error"/>.</summary>
    CheckFailed,

    /// <summary>The installed version changed within <see cref="AddonManagerOptions.RecentlyUpdatedWindow"/> and no newer version is listed.</summary>
    RecentlyUpdated
}

/// <summary>One row of the add-on listing.</summary>
public sealed record AddonUpdateInfo(
    string PackageId,
    string InstalledVersion,
    AddonSource Source,
    AddonUpdateStatus Status,
    string? LatestVersion,
    string? ProjectUrl,
    string ReadMoreUrl,
    string? Error,
    DateTimeOffset? CheckedAtUtc)
{
    /// <summary>When the installed version was first observed (null for the baseline observation or when unknown).</summary>
    public DateTimeOffset? UpdatedAtUtc { get; init; }
}

/// <summary>Snapshot returned by the checker: rows plus when (and whether) they were checked.</summary>
public sealed record AddonUpdateCheckResult(IReadOnlyList<AddonUpdateInfo> Addons, DateTimeOffset? CheckedAtUtc, bool Checked)
{
    public int UpdateCount => Addons.Count(a => a.Status == AddonUpdateStatus.UpdateAvailable);

    public bool HasFailures => Addons.Any(a => a.Status == AddonUpdateStatus.CheckFailed);
}
