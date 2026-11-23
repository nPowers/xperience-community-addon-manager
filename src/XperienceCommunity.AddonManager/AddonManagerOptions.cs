namespace XperienceCommunity.AddonManager;

/// <summary>
/// Configuration for the Add-on manager admin application.
/// </summary>
public sealed class AddonManagerOptions
{
    /// <summary>Default prompt handed to the agent. Generic on purpose; hosts override it with their own workflow.</summary>
    public const string DefaultPromptTemplate =
        "Update the following NuGet package(s) in the repository at {RepositoryRoot}:\n" +
        "{Packages}\n" +
        "Follow the repository's contribution guide (AGENTS.md or CLAUDE.md if present): create branch {BranchName}, " +
        "update the package reference(s) without pinning older versions, build, run the project's verification steps, " +
        "update any add-on catalog or changelog the guide requires, and commit. Do not push or open a pull request.";

    /// <summary>Package id prefixes that count as add-ons.</summary>
    public IList<string> IncludePrefixes { get; } = ["XperienceCommunity.", "Kentico.Xperience."];

    /// <summary>Package ids that are never listed (the platform itself).</summary>
    public IList<string> ExcludePackageIds { get; } =
    [
        "Kentico.Xperience.Admin",
        "Kentico.Xperience.Core",
        "Kentico.Xperience.WebApp",
        "Kentico.Xperience.AzureStorage",
        "Kentico.Xperience.ImageProcessing",
        "Kentico.Xperience.Mjml",
        "Kentico.Xperience.Cloud",
        "Kentico.Xperience.ManagementApi"
    ];

    /// <summary>How long a check result is reused before the page triggers a new one.</summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromHours(6);

    /// <summary>When true, opening the page with a stale or empty cache runs a check.</summary>
    public bool AutoCheckOnLoad { get; set; } = true;

    /// <summary>How long after an installed version changes the row shows "Updated recently".</summary>
    public TimeSpan RecentlyUpdatedWindow { get; set; } = TimeSpan.FromDays(10);

    /// <summary>
    /// Name of the hidden Kentico settings key that stores the per-environment version history (last seen version and
    /// when it changed, per package). Settings keys are excluded from CI, so the history stays local to each environment.
    /// </summary>
    public string VersionHistorySettingsKeyName { get; set; } = "XperienceCommunity.AddonManager.VersionHistory";

    /// <summary>NuGet v3 service index. Only the registration and flat-container resources are used.</summary>
    public string NuGetServiceIndex { get; set; } = "https://api.nuget.org/v3/index.json";

    /// <summary>Code name of the role whose members may launch an agent.</summary>
    public string AgentRoleName { get; set; } = "AIAdmin";

    /// <summary>Display name used when the module creates the role.</summary>
    public string AgentRoleDisplayName { get; set; } = "AI Admin";

    /// <summary>When true, the module creates the role at startup if it is missing.</summary>
    public bool EnsureAgentRole { get; set; } = true;

    /// <summary>User names added to the role at startup (idempotent). Unknown users are skipped with a warning.</summary>
    public IList<string> AgentRoleBootstrapMembers { get; } = [];

    /// <summary>Environment names (IHostEnvironment.EnvironmentName) in which the launch buttons may render.</summary>
    public IList<string> AllowedAgentLaunchEnvironments { get; } = ["Development"];

    /// <summary>Working directory for the agent and VS Code. Null means the host content root.</summary>
    public string? RepositoryRoot { get; set; }

    /// <summary>Directory (relative to the content root, or absolute) for generated instruction files.</summary>
    public string InstructionsDirectory { get; set; } = "App_Data/AddonManager";

    /// <summary>Prompt handed to the agent. Placeholders: {Packages}, {RepositoryRoot}, {BranchName}.</summary>
    public string PromptTemplate { get; set; } = DefaultPromptTemplate;
}
