using System.Text;
using System.Text.RegularExpressions;

using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Agent;

/// <summary>Renders the instructions handed to the agent.</summary>
public static partial class AgentPromptTemplate
{
    /// <summary>Replaces {Packages}, {RepositoryRoot} and {BranchName} in <paramref name="template"/>.</summary>
    public static string Render(string template, IReadOnlyList<AddonUpdateInfo> packages, string repositoryRoot, string branchName)
    {
        var list = new StringBuilder();
        foreach (var package in packages)
        {
            list.Append("- ").Append(package.PackageId).Append(": ").Append(package.InstalledVersion)
                .Append(" -> ").Append(package.LatestVersion ?? "latest").Append('\n');
        }

        return template
            .Replace("{Packages}", list.ToString().TrimEnd('\n'), StringComparison.Ordinal)
            .Replace("{RepositoryRoot}", repositoryRoot, StringComparison.Ordinal)
            .Replace("{BranchName}", branchName, StringComparison.Ordinal);
    }

    /// <summary>A git-safe branch name for the update set.</summary>
    public static string SuggestBranchName(IReadOnlyList<AddonUpdateInfo> packages, DateTimeOffset now)
    {
        if (packages.Count == 1)
        {
            var single = packages[0];
            string version = single.LatestVersion is null ? "latest" : SafeSegment(single.LatestVersion);
            return $"update/{Slug(single.PackageId)}-{version}";
        }

        return $"update/addons-{now:yyyyMMdd}";
    }

    /// <summary>Lower-case, non-alphanumerics collapsed to single hyphens.</summary>
    public static string Slug(string value) => NonAlphanumeric().Replace(value.ToLowerInvariant(), "-").Trim('-');

    /// <summary>Keeps version-like characters (letters, digits, dots, hyphens); everything else becomes a hyphen.</summary>
    private static string SafeSegment(string value) => NonVersionCharacter().Replace(value, "-").Trim('-');

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();

    [GeneratedRegex("[^A-Za-z0-9.\\-]+")]
    private static partial Regex NonVersionCharacter();
}
