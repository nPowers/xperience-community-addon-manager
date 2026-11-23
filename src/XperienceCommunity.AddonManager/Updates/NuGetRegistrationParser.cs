using System.Text.Json;

using NuGet.Versioning;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>
/// Pure parsing of the NuGet v3 service index and registration documents.
/// </summary>
public static class NuGetRegistrationParser
{
    private const string RegistrationSemVer2 = "RegistrationsBaseUrl/3.6.0";
    private const string RegistrationLegacy = "RegistrationsBaseUrl";

    /// <summary>Result of parsing a registration index: inline entries plus page URLs whose items were not inlined.</summary>
    public sealed record RegistrationIndex(IReadOnlyList<NuGetVersionEntry> Entries, IReadOnlyList<string> PageUrls);

    /// <summary>Resolves the registration base URL (prefers RegistrationsBaseUrl/3.6.0) from a service index document.</summary>
    public static string ResolveRegistrationBaseUrl(string serviceIndexJson)
    {
        using var document = JsonDocument.Parse(serviceIndexJson);

        string? semVer2 = null;
        string? legacy = null;

        foreach (var resource in document.RootElement.GetProperty("resources").EnumerateArray())
        {
            string? type = GetString(resource, "@type");
            string? id = GetString(resource, "@id");
            if (id is null)
            {
                continue;
            }

            if (type == RegistrationSemVer2)
            {
                semVer2 ??= id;
            }
            else if (type == RegistrationLegacy)
            {
                legacy ??= id;
            }
        }

        return semVer2 ?? legacy ?? throw new InvalidOperationException("The NuGet service index has no RegistrationsBaseUrl resource.");
    }

    /// <summary>Parses a registration index document.</summary>
    public static RegistrationIndex ParseIndex(string registrationIndexJson)
    {
        using var document = JsonDocument.Parse(registrationIndexJson);

        var entries = new List<NuGetVersionEntry>();
        var pageUrls = new List<string>();

        if (document.RootElement.TryGetProperty("items", out var pages))
        {
            foreach (var page in pages.EnumerateArray())
            {
                if (page.TryGetProperty("items", out var items))
                {
                    entries.AddRange(ParseItems(items));
                }
                else if (GetString(page, "@id") is string pageUrl)
                {
                    pageUrls.Add(pageUrl);
                }
            }
        }

        return new RegistrationIndex(entries, pageUrls);
    }

    /// <summary>Parses a registration page document (the items of one page).</summary>
    public static IReadOnlyList<NuGetVersionEntry> ParsePage(string registrationPageJson)
    {
        using var document = JsonDocument.Parse(registrationPageJson);

        return document.RootElement.TryGetProperty("items", out var items)
            ? ParseItems(items).ToList()
            : Array.Empty<NuGetVersionEntry>();
    }

    private static IEnumerable<NuGetVersionEntry> ParseItems(JsonElement items)
    {
        foreach (var item in items.EnumerateArray())
        {
            if (!item.TryGetProperty("catalogEntry", out var entry))
            {
                continue;
            }

            if (GetString(entry, "version") is not string versionText || !NuGetVersion.TryParse(versionText, out var version))
            {
                continue;
            }

            // NuGet omits "listed" on old entries; absent means listed.
            bool listed = !entry.TryGetProperty("listed", out var listedElement) || listedElement.ValueKind != JsonValueKind.False;

            yield return new NuGetVersionEntry(version, listed, GetString(entry, "projectUrl"), GetString(entry, "releaseNotes"));
        }
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? value = property.GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
