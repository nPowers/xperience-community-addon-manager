namespace XperienceCommunity.AddonManager.Tests;

public class AddonManagerOptionsTests
{
    [Fact]
    public void Defaults_include_the_community_and_kentico_prefixes()
    {
        var options = new AddonManagerOptions();

        Assert.Contains("XperienceCommunity.", options.IncludePrefixes);
        Assert.Contains("Kentico.Xperience.", options.IncludePrefixes);
    }

    [Fact]
    public void Defaults_exclude_the_platform_packages()
    {
        var options = new AddonManagerOptions();

        foreach (string id in new[]
                 {
                     "Kentico.Xperience.Admin", "Kentico.Xperience.Core", "Kentico.Xperience.WebApp",
                     "Kentico.Xperience.AzureStorage", "Kentico.Xperience.ImageProcessing", "Kentico.Xperience.Mjml",
                     "Kentico.Xperience.Cloud", "Kentico.Xperience.ManagementApi"
                 })
        {
            Assert.Contains(id, options.ExcludePackageIds);
        }
    }

    [Fact]
    public void Defaults_gate_agent_launch_to_development_only()
    {
        var options = new AddonManagerOptions();

        Assert.Equal(new[] { "Development" }, options.AllowedAgentLaunchEnvironments);
        Assert.Equal("AIAdmin", options.AgentRoleName);
        Assert.Equal("AI Admin", options.AgentRoleDisplayName);
        Assert.True(options.EnsureAgentRole);
        Assert.Empty(options.AgentRoleBootstrapMembers);
    }

    [Fact]
    public void Defaults_cache_for_six_hours_and_check_on_load()
    {
        var options = new AddonManagerOptions();

        Assert.Equal(TimeSpan.FromHours(6), options.CacheDuration);
        Assert.True(options.AutoCheckOnLoad);
        Assert.Equal("https://api.nuget.org/v3/index.json", options.NuGetServiceIndex);
    }

    [Fact]
    public void Default_prompt_template_carries_the_three_placeholders()
    {
        var options = new AddonManagerOptions();

        Assert.Contains("{Packages}", options.PromptTemplate);
        Assert.Contains("{RepositoryRoot}", options.PromptTemplate);
        Assert.Contains("{BranchName}", options.PromptTemplate);
    }
}
