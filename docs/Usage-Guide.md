# Usage Guide

## Install and register

```powershell
dotnet add package XperienceCommunity.AddonManager
```

`Program.cs`:

```csharp
using XperienceCommunity.AddonManager.DependencyInjection;

builder.Services.AddXperienceCommunityAddonManager(options =>
{
    // Optional. Users added to the agent role at startup (idempotent).
    options.AgentRoleBootstrapMembers.Add("administrator");

    // Optional. Your own workflow; placeholders {Packages}, {RepositoryRoot}, {BranchName}.
    options.PromptTemplate = "...";
});
```

The application appears under **Development → Add-on manager** for roles with the **View** permission on it.
The launch actions additionally require the **Launch agent** permission and the role gate described below.

## What the page shows

| Column    | Meaning                                                                                                                                                                                                                                                                                                        |
| --------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Package   | NuGet id from `.deps.json`                                                                                                                                                                                                                                                                                     |
| Installed | exact version the app was built with                                                                                                                                                                                                                                                                           |
| Latest    | newest listed stable version (newest prerelease when the installed version is a prerelease)                                                                                                                                                                                                                    |
| Status    | coloured tag: **Updated recently** (green, for `RecentlyUpdatedWindow` = 10 days after the installed version changed) · **Needs update** (orange) · Up to date · Newer prerelease only · Not on NuGet · Check failed · Not checked. The tooltip carries the versions and when the installed version was first seen |
| Source    | NuGet package, or Vendored (a project reference whose id matches an add-on prefix)                                                                                                                                                                                                                             |
| Read more | project URL from NuGet, or the nuget.org package page, rendered as a link that opens in a new tab                                                                                                                                                                                                              |

The caption carries the count (`Add-ons (3 updates available)`) and a callout lists the updates.
**Check for updates** forces a check; otherwise a cached result is reused for `CacheDuration` (6 hours by default)
and refreshed on page load when stale (`AutoCheckOnLoad`).

### How "Updated recently" is known

The module keeps a small version history per environment: the installed version last seen for each package and
when it changed. It is stored in a hidden Xperience settings key (`VersionHistorySettingsKeyName`, default
`XperienceCommunity.AddonManager.VersionHistory`) rather than a new table. Settings keys are excluded from
Continuous Integration, so the history is local to each environment and survives deployments. The first observation
of a package is a baseline and shows nothing; a later version change starts the window. A pending update or a failed
check is never hidden by the green tag.

### Vendored add-ons (project references)

A project reference whose assembly name matches an add-on prefix (for example a fork of a community package that you
build from source) is listed with the source **Vendored**. Its version comes from the `<Version>` property of that
project, so declare the upstream base version there, for example `<Version>1.1.0</Version>` for a fork of the 1.1.0
release. Without it the project reports `1.0.0` and the fork is flagged as needing an update it already contains.

## Agent launch

The launch actions (**Apply with Claude Code**, **Open in VS Code**, **Update all with Claude Code**, and the mass
action **Apply selected with Claude Code**) render only when **all** of the following hold, and the same rule is
re-checked on the server when a command runs:

1. `IHostEnvironment.EnvironmentName` is in `AllowedAgentLaunchEnvironments` (default: `Development` only).
2. The signed-in admin user is a member of the role `AgentRoleName` (default `AIAdmin`, created at startup when
   `EnsureAgentRole` is on; membership is the only thing the role means, it carries no permissions).
3. `claude` (Claude Code) or `code` (VS Code) is found on the PATH of the process running the site. The GitHub
   Copilot CLI is detected and reported but not launched in this version.

A launch writes an instructions file under `InstructionsDirectory` (`App_Data/AddonManager` by default; git-ignore
it) rendered from `PromptTemplate`, then:

- **Claude Code**: opens a new console window in `RepositoryRoot` running `claude` with a pointer to that file. The
  session is interactive; you approve every edit. Nothing runs unattended, and the rendered prompt never travels on
  a command line.
- **VS Code**: `code <RepositoryRoot> <instructions file>`.

Every launch is written to the event log (source `AddonManager`, codes `AGENTLAUNCH` / `AGENTLAUNCHFAILED`).
Launching is Windows-only in this version.

### Prompt template

`PromptTemplate` supports three placeholders: `{Packages}` (one line per package, `Id: installed -> latest`),
`{RepositoryRoot}` and `{BranchName}` (a git-safe suggestion such as `update/xperiencecommunity-foo-2.1.0`).
The default template is deliberately generic. A host repository with its own contribution guide usually replaces it,
for example:

```csharp
options.PromptTemplate = """
    Apply the following add-on update(s) to the repository at {RepositoryRoot}:
    {Packages}

    Follow the repository's contribution guide exactly:
    1. Cut one branch per add-on from the integration branch; use {BranchName} only if the guide gives no name.
    2. Update the package reference without pinning an older version; the platform packages must not move.
    3. Build with 0 errors and run the repository's verification script; it must pass.
    4. Update the add-on catalog and changelog the guide requires.
    5. Commit with a conventional message. Do NOT push and do NOT open a pull request. Report what you verified.
    """;
```

## Options

| Option                                   | Default                                                                                                    | Notes                                                           |
| ---------------------------------------- | ---------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------- |
| `IncludePrefixes`                        | `XperienceCommunity.`, `Kentico.Xperience.`                                                                | Package ids that count as add-ons                               |
| `ExcludePackageIds`                      | Admin, Core, WebApp, AzureStorage, ImageProcessing, Mjml, Cloud, ManagementApi (all `Kentico.Xperience.*`) | Platform packages, never listed                                 |
| `CacheDuration`                          | 6 h                                                                                                        | Reuse window for a check result                                 |
| `AutoCheckOnLoad`                        | `true`                                                                                                     | Stale/empty cache triggers a check on page load                 |
| `RecentlyUpdatedWindow`                  | 10 days                                                                                                    | How long a version change shows as "Updated recently"           |
| `VersionHistorySettingsKeyName`          | `XperienceCommunity.AddonManager.VersionHistory`                                                           | Hidden settings key holding the per-environment version history |
| `NuGetServiceIndex`                      | `https://api.nuget.org/v3/index.json`                                                                      | Registration base URL is resolved from it                       |
| `AgentRoleName` / `AgentRoleDisplayName` | `AIAdmin` / `AI Admin`                                                                                     |                                                                 |
| `EnsureAgentRole`                        | `true`                                                                                                     | Create the role at startup if missing                           |
| `AgentRoleBootstrapMembers`              | empty                                                                                                      | User names added to the role at startup                         |
| `AllowedAgentLaunchEnvironments`         | `Development`                                                                                              | Environments where launch actions may render                    |
| `RepositoryRoot`                         | content root                                                                                               | Working directory for the agent / VS Code                       |
| `InstructionsDirectory`                  | `App_Data/AddonManager`                                                                                    | Relative to `RepositoryRoot`, or absolute                       |
| `PromptTemplate`                         | generic                                                                                                    | Placeholders `{Packages}`, `{RepositoryRoot}`, `{BranchName}`   |

## Continuous Integration (CI) notes

- The role the module ensures at startup is an ordinary CI-tracked object. With CI enabled, expect
  `cms.role/<rolename>.xml` and a `cms.userrole/...` file per bootstrap member in your CI repository after the first
  run; commit them with the code.
- The version history lives in a settings key, which CI excludes by design, so nothing else serializes.
- Instruction files under `InstructionsDirectory` can contain local paths. Git-ignore that folder.

## Security notes

- Keep `AllowedAgentLaunchEnvironments` at its default unless you know why a server should spawn processes.
- The role gate is evaluated server-side on every launch command; hidden buttons are not the boundary.
- Instruction files can contain local paths; they are written under `App_Data` and should not be committed.
- The update check only reads public NuGet metadata; nothing is installed from the UI.
