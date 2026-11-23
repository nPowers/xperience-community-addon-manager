using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using XperienceCommunity.AddonManager.DependencyInjection;

namespace XperienceCommunity.AddonManager.Tests.DependencyInjection;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddXperienceCommunityAddonManager_applies_the_configure_delegate_over_defaults()
    {
        var services = new ServiceCollection();

        services.AddXperienceCommunityAddonManager(options =>
        {
            options.AgentRoleName = "Bots";
            options.AgentRoleBootstrapMembers.Add("administrator");
        });

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AddonManagerOptions>>().Value;

        Assert.Equal("Bots", options.AgentRoleName);
        Assert.Equal(new[] { "administrator" }, options.AgentRoleBootstrapMembers);
        Assert.Contains("XperienceCommunity.", options.IncludePrefixes);
    }

    [Fact]
    public void AddXperienceCommunityAddonManager_registers_the_nuget_http_client()
    {
        var services = new ServiceCollection();

        services.AddXperienceCommunityAddonManager();

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        using var client = factory.CreateClient(AddonManagerServiceCollectionExtensions.NuGetHttpClientName);

        Assert.NotNull(client);
        Assert.Contains("XperienceCommunity.AddonManager", client.DefaultRequestHeaders.UserAgent.ToString());
    }
}
