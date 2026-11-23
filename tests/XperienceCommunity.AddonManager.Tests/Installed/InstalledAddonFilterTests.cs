using Microsoft.Extensions.Options;

using XperienceCommunity.AddonManager.Installed;

namespace XperienceCommunity.AddonManager.Tests.Installed;

public class InstalledAddonFilterTests
{
    private static readonly AddonManagerOptions defaults = new();

    private static DependencyLibraryInfo Package(string name, string version = "1.0.0") => new(name, version, "package");
    private static DependencyLibraryInfo Project(string name, string version = "1.0.0") => new(name, version, "project");

    [Fact]
    public void Keeps_packages_matching_an_include_prefix_with_their_exact_version()
    {
        var result = InstalledAddonFilter.Select(
            new[] { Package("XperienceCommunity.DomainAliases", "2.1.0"), Package("Newtonsoft.Json", "13.0.3") },
            defaults);

        var single = Assert.Single(result);
        Assert.Equal("XperienceCommunity.DomainAliases", single.PackageId);
        Assert.Equal("2.1.0", single.InstalledVersion);
        Assert.Equal(AddonSource.NuGet, single.Source);
    }

    [Fact]
    public void Drops_the_platform_packages_regardless_of_casing()
    {
        var result = InstalledAddonFilter.Select(
            new[] { Package("kentico.xperience.webapp", "31.7.3"), Package("Kentico.Xperience.Admin", "31.7.3"), Package("Kentico.Xperience.Lucene", "15.0.5") },
            defaults);

        var single = Assert.Single(result);
        Assert.Equal("Kentico.Xperience.Lucene", single.PackageId);
    }

    [Fact]
    public void Project_references_matching_a_prefix_are_vendored_and_other_library_types_are_ignored()
    {
        var result = InstalledAddonFilter.Select(
            new[]
            {
                Project("XperienceCommunity.CacheManager", "1.1.0"),
                new DependencyLibraryInfo("XperienceCommunity.Something", "1.0.0", "referenceassembly"),
                Project("SomeWebApplication", "1.0.0")
            },
            defaults);

        var single = Assert.Single(result);
        Assert.Equal("XperienceCommunity.CacheManager", single.PackageId);
        Assert.Equal(AddonSource.Vendored, single.Source);
    }

    [Fact]
    public void Prefix_match_is_case_insensitive_and_results_are_sorted_by_id()
    {
        var result = InstalledAddonFilter.Select(
            new[] { Package("xperiencecommunity.Zeta"), Package("XperienceCommunity.Alpha"), Package("Kentico.Xperience.TagManager") },
            defaults);

        Assert.Equal(
            new[] { "Kentico.Xperience.TagManager", "XperienceCommunity.Alpha", "xperiencecommunity.Zeta" },
            result.Select(r => r.PackageId).ToArray());
    }

    [Fact]
    public void Custom_prefixes_and_exclusions_replace_the_defaults()
    {
        var options = new AddonManagerOptions();
        options.IncludePrefixes.Clear();
        options.IncludePrefixes.Add("Acme.");
        options.ExcludePackageIds.Add("Acme.Core");

        var result = InstalledAddonFilter.Select(
            new[] { Package("Acme.Widgets"), Package("Acme.Core"), Package("XperienceCommunity.DomainAliases") },
            options);

        Assert.Equal(new[] { "Acme.Widgets" }, result.Select(r => r.PackageId).ToArray());
    }
}

public class DepsJsonInstalledAddonProviderTests
{
    [Fact]
    public void Reads_the_test_host_dependency_context_and_reports_this_module_as_vendored()
    {
        var provider = new DepsJsonInstalledAddonProvider(Options.Create(new AddonManagerOptions()));

        var addons = provider.GetInstalledAddons();

        var self = Assert.Single(addons, a => a.PackageId == "XperienceCommunity.AddonManager");
        Assert.Equal(AddonSource.Vendored, self.Source);
        Assert.DoesNotContain(addons, a => a.PackageId.Equals("Kentico.Xperience.Admin", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Returns_an_empty_list_when_there_is_no_dependency_context()
    {
        var provider = new DepsJsonInstalledAddonProvider(Options.Create(new AddonManagerOptions()), context: null);

        Assert.Empty(provider.GetInstalledAddons());
    }
}
