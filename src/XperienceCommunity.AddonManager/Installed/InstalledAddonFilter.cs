namespace XperienceCommunity.AddonManager.Installed;

/// <summary>
/// Pure selection of add-ons from dependency-context libraries according to <see cref="AddonManagerOptions"/>.
/// </summary>
public static class InstalledAddonFilter
{
    /// <summary>
    /// Keeps libraries whose name starts with one of the include prefixes and is not excluded; NuGet packages
    /// become <see cref="AddonSource.NuGet"/>, project references become <see cref="AddonSource.Vendored"/>.
    /// Other library types (reference assemblies, runtime packs) are ignored. Matching is case-insensitive.
    /// </summary>
    public static IReadOnlyList<InstalledAddon> Select(IEnumerable<DependencyLibraryInfo> libraries, AddonManagerOptions options)
    {
        var results = new List<InstalledAddon>();

        foreach (var library in libraries)
        {
            AddonSource? source = library.Type.ToLowerInvariant() switch
            {
                "package" => AddonSource.NuGet,
                "project" => AddonSource.Vendored,
                _ => null
            };

            if (source is null)
            {
                continue;
            }

            bool included = options.IncludePrefixes.Any(prefix => library.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            bool excluded = options.ExcludePackageIds.Any(id => string.Equals(id, library.Name, StringComparison.OrdinalIgnoreCase));

            if (included && !excluded)
            {
                results.Add(new InstalledAddon(library.Name, library.Version, source.Value));
            }
        }

        return results.OrderBy(r => r.PackageId, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
