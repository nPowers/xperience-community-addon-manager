using Microsoft.Extensions.DependencyModel;
using Microsoft.Extensions.Options;

namespace XperienceCommunity.AddonManager.Installed;

/// <summary>
/// Reads the host application's <c>.deps.json</c> (via <see cref="DependencyContext.Default"/>) and selects the add-ons.
/// The NuGet version recorded there is authoritative; assembly versions are not consulted.
/// </summary>
public sealed class DepsJsonInstalledAddonProvider : IInstalledAddonProvider
{
    private readonly IOptions<AddonManagerOptions> options;
    private readonly DependencyContext? context;

    public DepsJsonInstalledAddonProvider(IOptions<AddonManagerOptions> options)
        : this(options, DependencyContext.Default)
    {
    }

    internal DepsJsonInstalledAddonProvider(IOptions<AddonManagerOptions> options, DependencyContext? context)
    {
        this.options = options;
        this.context = context;
    }

    public IReadOnlyList<InstalledAddon> GetInstalledAddons()
    {
        if (context is null)
        {
            return Array.Empty<InstalledAddon>();
        }

        var libraries = context.RuntimeLibraries.Select(library => new DependencyLibraryInfo(library.Name, library.Version, library.Type));

        return InstalledAddonFilter.Select(libraries, options.Value);
    }
}
