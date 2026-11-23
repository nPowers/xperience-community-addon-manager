using System.Net;

using Microsoft.Extensions.Options;

using XperienceCommunity.AddonManager.DependencyInjection;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>
/// <see cref="INuGetVersionSource"/> over the NuGet v3 registration resource (resolved once from the service index).
/// </summary>
public sealed class NuGetRegistrationVersionSource : INuGetVersionSource
{
    private readonly IHttpClientFactory httpClientFactory;
    private readonly IOptions<AddonManagerOptions> options;
    private readonly SemaphoreSlim initGate = new(1, 1);
    private string? registrationBaseUrl;

    public NuGetRegistrationVersionSource(IHttpClientFactory httpClientFactory, IOptions<AddonManagerOptions> options)
    {
        this.httpClientFactory = httpClientFactory;
        this.options = options;
    }

    public async Task<NuGetPackageInfo?> GetPackageAsync(string packageId, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(AddonManagerServiceCollectionExtensions.NuGetHttpClientName);
        string baseUrl = await GetRegistrationBaseUrlAsync(client, cancellationToken);
        string indexUrl = $"{baseUrl.TrimEnd('/')}/{packageId.ToLowerInvariant()}/index.json";

        using var response = await client.GetAsync(indexUrl, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        var index = NuGetRegistrationParser.ParseIndex(await response.Content.ReadAsStringAsync(cancellationToken));
        var entries = new List<NuGetVersionEntry>(index.Entries);

        foreach (string pageUrl in index.PageUrls)
        {
            entries.AddRange(NuGetRegistrationParser.ParsePage(await client.GetStringAsync(pageUrl, cancellationToken)));
        }

        return new NuGetPackageInfo(packageId, entries);
    }

    private async Task<string> GetRegistrationBaseUrlAsync(HttpClient client, CancellationToken cancellationToken)
    {
        if (registrationBaseUrl is not null)
        {
            return registrationBaseUrl;
        }

        await initGate.WaitAsync(cancellationToken);
        try
        {
            registrationBaseUrl ??= NuGetRegistrationParser.ResolveRegistrationBaseUrl(
                await client.GetStringAsync(options.Value.NuGetServiceIndex, cancellationToken));
            return registrationBaseUrl;
        }
        finally
        {
            initGate.Release();
        }
    }
}
