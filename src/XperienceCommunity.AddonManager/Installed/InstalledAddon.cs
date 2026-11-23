namespace XperienceCommunity.AddonManager.Installed;

/// <summary>Where an installed add-on comes from.</summary>
public enum AddonSource
{
    /// <summary>A NuGet package reference.</summary>
    NuGet,

    /// <summary>A project reference (vendored source) whose id matches an add-on prefix.</summary>
    Vendored
}

/// <summary>An add-on found in the host application's dependency context.</summary>
public sealed record InstalledAddon(string PackageId, string InstalledVersion, AddonSource Source);

/// <summary>A library entry as reported by the dependency context (name, version, library type).</summary>
public sealed record DependencyLibraryInfo(string Name, string Version, string Type);

/// <summary>Lists the add-ons installed in the host application.</summary>
public interface IInstalledAddonProvider
{
    /// <summary>Returns the installed add-ons, ordered by package id.</summary>
    public IReadOnlyList<InstalledAddon> GetInstalledAddons();
}
