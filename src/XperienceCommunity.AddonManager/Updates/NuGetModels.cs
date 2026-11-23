using NuGet.Versioning;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>One listed (or unlisted) version of a package as reported by the NuGet registration resource.</summary>
public sealed record NuGetVersionEntry(NuGetVersion Version, bool Listed, string? ProjectUrl, string? ReleaseNotes);

/// <summary>A package's versions as reported by NuGet.</summary>
public sealed record NuGetPackageInfo(string PackageId, IReadOnlyList<NuGetVersionEntry> Versions);

/// <summary>Reads package version information from a NuGet feed.</summary>
public interface INuGetVersionSource
{
    /// <summary>Returns the package's versions, or null when the feed does not know the id.</summary>
    public Task<NuGetPackageInfo?> GetPackageAsync(string packageId, CancellationToken cancellationToken);
}
