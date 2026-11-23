using NuGet.Versioning;

using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Updates;

public class NuGetRegistrationParserTests
{
    private const string ServiceIndex = """
        {
          "version": "3.0.0",
          "resources": [
            { "@id": "https://api.nuget.org/v3-flatcontainer/", "@type": "PackageBaseAddress/3.0.0" },
            { "@id": "https://api.nuget.org/v3/registration5-semver1/", "@type": "RegistrationsBaseUrl" },
            { "@id": "https://api.nuget.org/v3/registration5-gz-semver2/", "@type": "RegistrationsBaseUrl/3.6.0" }
          ]
        }
        """;

    private const string InlineIndex = """
        {
          "count": 1,
          "items": [
            {
              "@id": "https://api.nuget.org/v3/registration5-gz-semver2/acme.widgets/index.json#page/1.0.0/2.1.0",
              "count": 4,
              "items": [
                { "catalogEntry": { "id": "Acme.Widgets", "version": "1.0.0", "listed": true, "projectUrl": "https://example.invalid/acme" } },
                { "catalogEntry": { "id": "Acme.Widgets", "version": "1.1.0", "listed": false, "projectUrl": "https://example.invalid/acme" } },
                { "catalogEntry": { "id": "Acme.Widgets", "version": "2.0.0-beta.1", "listed": true, "projectUrl": null, "releaseNotes": "beta notes" } },
                { "catalogEntry": { "id": "Acme.Widgets", "version": "2.1.0", "listed": true, "projectUrl": "https://example.invalid/acme/v2" } }
              ]
            }
          ]
        }
        """;

    private const string PagedIndex = """
        {
          "count": 2,
          "items": [
            { "@id": "https://example.invalid/reg/acme.widgets/page/1.0.0/1.9.0.json", "count": 12, "lower": "1.0.0", "upper": "1.9.0" },
            { "@id": "https://example.invalid/reg/acme.widgets/page/2.0.0/2.1.0.json", "count": 2, "lower": "2.0.0", "upper": "2.1.0" }
          ]
        }
        """;

    [Fact]
    public void Resolves_the_semver2_registration_base_url_from_the_service_index()
    {
        string url = NuGetRegistrationParser.ResolveRegistrationBaseUrl(ServiceIndex);

        Assert.Equal("https://api.nuget.org/v3/registration5-gz-semver2/", url);
    }

    [Fact]
    public void Falls_back_to_the_plain_registration_base_url_when_no_semver2_resource_exists()
    {
        string url = NuGetRegistrationParser.ResolveRegistrationBaseUrl("""
            { "resources": [ { "@id": "https://example.invalid/reg/", "@type": "RegistrationsBaseUrl" } ] }
            """);

        Assert.Equal("https://example.invalid/reg/", url);
    }

    [Fact]
    public void Parses_inline_registration_items_with_listed_flag_project_url_and_release_notes()
    {
        var index = NuGetRegistrationParser.ParseIndex(InlineIndex);

        Assert.Empty(index.PageUrls);
        Assert.Equal(4, index.Entries.Count);

        var unlisted = Assert.Single(index.Entries, e => e.Version == NuGetVersion.Parse("1.1.0"));
        Assert.False(unlisted.Listed);

        var beta = Assert.Single(index.Entries, e => e.Version == NuGetVersion.Parse("2.0.0-beta.1"));
        Assert.True(beta.Version.IsPrerelease);
        Assert.Null(beta.ProjectUrl);
        Assert.Equal("beta notes", beta.ReleaseNotes);

        var latest = Assert.Single(index.Entries, e => e.Version == NuGetVersion.Parse("2.1.0"));
        Assert.Equal("https://example.invalid/acme/v2", latest.ProjectUrl);
    }

    [Fact]
    public void Reports_page_urls_when_items_are_not_inlined()
    {
        var index = NuGetRegistrationParser.ParseIndex(PagedIndex);

        Assert.Empty(index.Entries);
        Assert.Equal(2, index.PageUrls.Count);
        Assert.EndsWith("2.0.0/2.1.0.json", index.PageUrls[1]);
    }

    [Fact]
    public void Parses_a_registration_page_document()
    {
        var entries = NuGetRegistrationParser.ParsePage("""
            { "items": [ { "catalogEntry": { "id": "Acme.Widgets", "version": "3.0.0", "listed": true } } ] }
            """);

        var single = Assert.Single(entries);
        Assert.Equal(NuGetVersion.Parse("3.0.0"), single.Version);
        Assert.True(single.Listed);
    }

    [Fact]
    public void Treats_a_missing_listed_flag_as_listed()
    {
        var entries = NuGetRegistrationParser.ParsePage("""
            { "items": [ { "catalogEntry": { "id": "Acme.Widgets", "version": "3.0.0" } } ] }
            """);

        Assert.True(Assert.Single(entries).Listed);
    }
}
