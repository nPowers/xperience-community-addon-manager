using XperienceCommunity.AddonManager.Agent;
using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Agent;

public class AgentPromptTemplateTests
{
    private static readonly DateTimeOffset now = new(2026, 9, 2, 12, 0, 0, TimeSpan.Zero);

    private static AddonUpdateInfo Row(string id, string installed, string latest) =>
        new(id, installed, AddonSource.NuGet, AddonUpdateStatus.UpdateAvailable, latest, null, $"https://www.nuget.org/packages/{id}/{latest}", null, now);

    [Fact]
    public void Renders_packages_as_a_bullet_list_and_fills_root_and_branch()
    {
        string rendered = AgentPromptTemplate.Render(
            "Root: {RepositoryRoot}\nBranch: {BranchName}\n{Packages}\nend",
            new[] { Row("Acme.Widgets", "1.0.0", "2.0.0"), Row("Acme.Gadgets", "3.1.0", "3.2.0") },
            @"C:\repo",
            "update/addons");

        Assert.Contains(@"Root: C:\repo", rendered);
        Assert.Contains("Branch: update/addons", rendered);
        Assert.Contains("- Acme.Widgets: 1.0.0 -> 2.0.0", rendered);
        Assert.Contains("- Acme.Gadgets: 3.1.0 -> 3.2.0", rendered);
        Assert.EndsWith("end", rendered);
    }

    [Fact]
    public void Default_template_renders_without_leftover_placeholders()
    {
        string rendered = AgentPromptTemplate.Render(AddonManagerOptions.DefaultPromptTemplate, new[] { Row("Acme.Widgets", "1.0.0", "2.0.0") }, "/repo", "update/acme-widgets-2.0.0");

        Assert.DoesNotContain("{Packages}", rendered);
        Assert.DoesNotContain("{RepositoryRoot}", rendered);
        Assert.DoesNotContain("{BranchName}", rendered);
        Assert.Contains("Acme.Widgets: 1.0.0 -> 2.0.0", rendered);
    }

    [Fact]
    public void Single_package_branch_name_uses_the_id_and_target_version()
    {
        string branch = AgentPromptTemplate.SuggestBranchName(new[] { Row("XperienceCommunity.DomainAliases", "1.2.0", "2.1.0") }, now);

        Assert.Equal("update/xperiencecommunity-domainaliases-2.1.0", branch);
    }

    [Fact]
    public void Multi_package_branch_name_is_dated()
    {
        string branch = AgentPromptTemplate.SuggestBranchName(new[] { Row("A.B", "1", "2"), Row("C.D", "1", "2") }, now);

        Assert.Equal("update/addons-20260902", branch);
    }
}
