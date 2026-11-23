using System.Net;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using XperienceCommunity.AddonManager.Agent;
using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.DependencyInjection;

/// <summary>
/// Registers the Add-on manager services.
/// </summary>
public static class AddonManagerServiceCollectionExtensions
{
    /// <summary>Name of the <see cref="IHttpClientFactory"/> client used for NuGet calls.</summary>
    public const string NuGetHttpClientName = "AddonManager.NuGet";

    /// <summary>
    /// Adds the Add-on manager admin application and its services.
    /// </summary>
    public static IServiceCollection AddXperienceCommunityAddonManager(
        this IServiceCollection services,
        Action<AddonManagerOptions>? configure = null)
    {
        services.AddOptions<AddonManagerOptions>();
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.AddHttpClient(NuGetHttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("XperienceCommunity.AddonManager/1.0");
        })
        // The NuGet registration resource is served gzip-compressed.
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All });

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IInstalledAddonProvider, DepsJsonInstalledAddonProvider>();
        services.TryAddSingleton<INuGetVersionSource, NuGetRegistrationVersionSource>();
        services.TryAddSingleton<IAddonVersionHistoryStore, SettingsKeyVersionHistoryStore>();
        services.TryAddSingleton<IAddonVersionHistory, AddonVersionHistory>();
        services.TryAddSingleton<IAddonUpdateChecker, AddonUpdateChecker>();
        services.TryAddSingleton<IAgentCliDetector, PathAgentCliDetector>();
        services.TryAddSingleton<IProcessStarter, ProcessStarter>();
        services.TryAddSingleton<IAgentLauncher, ProcessAgentLauncher>();
        services.AddHttpContextAccessor();
        services.TryAddScoped<IAgentLaunchGate, KenticoAgentLaunchGate>();

        return services;
    }
}
