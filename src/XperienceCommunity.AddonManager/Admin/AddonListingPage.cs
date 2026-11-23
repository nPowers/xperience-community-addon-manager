using CMS.Base;
using CMS.Helpers;
using CMS.Membership;

using Kentico.Xperience.Admin.Base;

using XperienceCommunity.AddonManager.Agent;
using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Admin;

/// <summary>
/// Lists the installed add-ons with their NuGet status. Rows are in-memory (no database objects).
/// </summary>
[UINavigation(false)]
[UIEvaluatePermission(SystemPermissions.VIEW)]
public class AddonListingPage : DataContainerListingPage
{
    internal const string RowIdColumn = "AddonManager_RowId";
    internal const string PackageColumn = "PackageId";
    internal const string InstalledColumn = "InstalledVersion";
    internal const string LatestColumn = "LatestVersion";
    internal const string StatusColumn = "Status";
    internal const string SourceColumn = "Source";
    internal const string ReadMoreColumn = "ReadMoreUrl";

    internal const string StatusTooltipColumn = "StatusTooltip";

    /// <summary>Built-in admin client cell that renders an anchor (opens in a new tab) from { text, url }.</summary>
    internal const string LinkCellComponent = "@kentico/xperience-admin-components/Link";

    /// <summary>Built-in admin client cell that renders a coloured tag from <see cref="TagTableCellComponentProps"/>.</summary>
    internal const string TagCellComponent = "@kentico/xperience-admin-components/Tag";

    /// <summary>Props for <see cref="LinkCellComponent"/>; serialized camel-case as text / url.</summary>
    internal sealed record LinkCellProps(string Text, string Url);

    private readonly IAddonUpdateChecker updateChecker;
    private readonly IAgentLaunchGate launchGate;
    private readonly IAgentLauncher agentLauncher;

    private AddonUpdateCheckResult? snapshot;

    public AddonListingPage(IAddonUpdateChecker updateChecker, IAgentLaunchGate launchGate, IAgentLauncher agentLauncher)
    {
        this.updateChecker = updateChecker;
        this.launchGate = launchGate;
        this.agentLauncher = agentLauncher;
    }

    protected override object GetIdentifier(IDataContainer dataContainer) =>
        ValidationHelper.GetInteger(dataContainer[RowIdColumn], -1);

    protected override async Task<IEnumerable<IDataContainer>> LoadDataContainers(CancellationToken cancellationToken)
    {
        var result = await GetSnapshotAsync(cancellationToken);

        return result.Addons.Select((row, index) =>
        {
            var container = new DataContainer
            {
                [RowIdColumn] = index,
                [PackageColumn] = row.PackageId,
                [InstalledColumn] = row.InstalledVersion,
                [LatestColumn] = row.LatestVersion ?? string.Empty,
                [StatusColumn] = row.Status.ToString(),
                [StatusTooltipColumn] = StatusTooltip(row),
                [SourceColumn] = row.Source == AddonSource.Vendored ? "Vendored (project reference)" : "NuGet",
                [ReadMoreColumn] = row.ReadMoreUrl
            };
            return (IDataContainer)container;
        });
    }

    public override async Task ConfigurePage()
    {
        var result = await GetSnapshotAsync(CancellationToken.None);
        var decision = await launchGate.EvaluateAsync(CancellationToken.None);

        PageConfiguration.Caption = result.UpdateCount switch
        {
            0 => "Add-ons",
            1 => "Add-ons (1 update available)",
            int n => $"Add-ons ({n} updates available)"
        };

        PageConfiguration.ColumnConfigurations
            .AddColumn(PackageColumn, "Package", searchable: true, minWidth: 30)
            .AddColumn(InstalledColumn, "Installed", minWidth: 12)
            .AddColumn(LatestColumn, "Latest", minWidth: 12)
            // Coloured tag: green "Updated recently" (10-day window after a version change), orange "Needs update".
            .AddComponentColumn(
                StatusColumn,
                TagCellComponent,
                "Status",
                modelRetriever: (value, rowData) => BuildStatusTag(value?.ToString(), rowData),
                minWidth: 18,
                sortable: false)
            .AddColumn(SourceColumn, "Source", minWidth: 14)
            // Kentico's built-in Link cell (@kentico/xperience-admin-components/Link) renders a real anchor with
            // target="_blank"; the admin-base variant and NavigateTo() are router links and cannot leave the admin.
            .AddComponentColumn(
                ReadMoreColumn,
                LinkCellComponent,
                "Read more",
                modelRetriever: (value, _) => new LinkCellProps(value?.ToString() ?? string.Empty, value?.ToString() ?? string.Empty),
                minWidth: 30,
                sortable: false);

        PageConfiguration.Callouts = BuildCallouts(result, decision);

        PageConfiguration.HeaderActions.AddCommand("Check for updates", nameof(CheckForUpdates), icon: Icons.RotateRight);

        if (decision.Allowed)
        {
            if (decision.Detection.Has(AgentCli.ClaudeCode))
            {
                PageConfiguration.HeaderActions.AddCommand("Update all with Claude Code", nameof(UpdateAllWithClaudeCode), icon: Icons.ArrowUpCircle);
                PageConfiguration.TableActions.AddCommand("Apply with Claude Code", nameof(ApplyWithClaudeCode), icon: Icons.ArrowUpCircle);
                PageConfiguration.MassActions.AddCommandWithConfirmation(
                    label: "Apply selected with Claude Code",
                    command: nameof(ApplySelectedWithClaudeCode),
                    icon: Icons.ArrowUpCircle,
                    confirmation: "Open a Claude Code session with instructions to update the selected add-ons? You approve every edit in that session.",
                    confirmationButton: "Open Claude Code");
            }

            if (decision.Detection.Has(AgentCli.VsCode))
            {
                PageConfiguration.TableActions.AddCommand("Open in VS Code", nameof(OpenInVsCode), icon: Icons.Cogwheel);
            }
        }

        await base.ConfigurePage();
    }

    [PageCommand(Permission = SystemPermissions.VIEW)]
    public async Task<ICommandResponse<RowActionResult>> CheckForUpdates(CancellationToken cancellationToken)
    {
        var result = await updateChecker.GetOrCheckAsync(force: true, cancellationToken);
        snapshot = result;

        string message = result.HasFailures
            ? $"Checked NuGet: {result.UpdateCount} update(s) available; some packages could not be checked (see the event log)."
            : $"Checked NuGet: {result.UpdateCount} update(s) available.";

        return ResponseFrom(new RowActionResult(reload: true)).AddSuccessMessage(message);
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public async Task<ICommandResponse<RowActionResult>> ApplyWithClaudeCode(int id, CancellationToken cancellationToken)
    {
        var row = await GetRowAsync(id, cancellationToken);
        return await LaunchAsync(AgentCli.ClaudeCode, row is null ? Array.Empty<AddonUpdateInfo>() : new[] { row }, cancellationToken);
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public async Task<ICommandResponse<RowActionResult>> OpenInVsCode(int id, CancellationToken cancellationToken)
    {
        var row = await GetRowAsync(id, cancellationToken);
        return await LaunchAsync(AgentCli.VsCode, row is null ? Array.Empty<AddonUpdateInfo>() : new[] { row }, cancellationToken);
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public async Task<ICommandResponse<RowActionResult>> UpdateAllWithClaudeCode(CancellationToken cancellationToken)
    {
        var result = await GetSnapshotAsync(cancellationToken);
        var updates = result.Addons.Where(a => a.Status == AddonUpdateStatus.UpdateAvailable).ToList();
        return await LaunchAsync(AgentCli.ClaudeCode, updates, cancellationToken);
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public async Task<ICommandResponse<MassActionResult>> ApplySelectedWithClaudeCode(IEnumerable<int> identifiers, CancellationToken cancellationToken)
    {
        var result = await GetSnapshotAsync(cancellationToken);
        var selected = identifiers.Where(i => i >= 0 && i < result.Addons.Count).Select(i => result.Addons[i]).ToList();

        var outcome = await LaunchGuardedAsync(AgentCli.ClaudeCode, selected, cancellationToken);
        var response = ResponseFrom(new MassActionResult(false, false));
        return outcome.Started ? response.AddSuccessMessage(outcome.Message) : response.AddErrorMessage(outcome.Message);
    }

    private async Task<ICommandResponse<RowActionResult>> LaunchAsync(AgentCli cli, IReadOnlyList<AddonUpdateInfo> packages, CancellationToken cancellationToken)
    {
        var outcome = await LaunchGuardedAsync(cli, packages, cancellationToken);
        var response = ResponseFrom(new RowActionResult(false));
        return outcome.Started ? response.AddSuccessMessage(outcome.Message) : response.AddErrorMessage(outcome.Message);
    }

    // Server-side re-check of the gate: hidden buttons are not a security boundary.
    private async Task<AgentLaunchOutcome> LaunchGuardedAsync(AgentCli cli, IReadOnlyList<AddonUpdateInfo> packages, CancellationToken cancellationToken)
    {
        var gate = await launchGate.EvaluateAsync(cancellationToken);
        if (!gate.Allowed)
        {
            return new AgentLaunchOutcome(false, "Launching an agent is not allowed here (environment, role, or no agent CLI found).", null);
        }

        if (packages.Count == 0)
        {
            return new AgentLaunchOutcome(false, "Nothing to update.", null);
        }

        string userName = (launchGate as KenticoAgentLaunchGate)?.CurrentUserName ?? "unknown";
        return await agentLauncher.LaunchAsync(cli, packages, userName, cancellationToken);
    }

    private async Task<AddonUpdateCheckResult> GetSnapshotAsync(CancellationToken cancellationToken) =>
        snapshot ??= await updateChecker.GetOrCheckAsync(force: false, cancellationToken);

    private async Task<AddonUpdateInfo?> GetRowAsync(int id, CancellationToken cancellationToken)
    {
        var result = await GetSnapshotAsync(cancellationToken);
        return id >= 0 && id < result.Addons.Count ? result.Addons[id] : null;
    }

    internal static string StatusLabel(AddonUpdateStatus status) => status switch
    {
        AddonUpdateStatus.NotChecked => "Not checked",
        AddonUpdateStatus.UpToDate => "Up to date",
        AddonUpdateStatus.UpdateAvailable => "Needs update",
        AddonUpdateStatus.PrereleaseOnly => "Newer prerelease only",
        AddonUpdateStatus.NotOnNuGet => "Not on NuGet",
        AddonUpdateStatus.CheckFailed => "Check failed",
        AddonUpdateStatus.RecentlyUpdated => "Updated recently",
        _ => status.ToString()
    };

    internal static Color StatusColor(AddonUpdateStatus status) => status switch
    {
        AddonUpdateStatus.RecentlyUpdated => Color.BackgroundTagNeonGreen,
        AddonUpdateStatus.UpdateAvailable => Color.BackgroundTagKenticoOrange,
        AddonUpdateStatus.CheckFailed => Color.BackgroundTagRose,
        AddonUpdateStatus.PrereleaseOnly => Color.BackgroundTagYellow,
        AddonUpdateStatus.NotOnNuGet => Color.BackgroundTagWarmGrey,
        AddonUpdateStatus.NotChecked => Color.BackgroundTagGrey,
        AddonUpdateStatus.UpToDate => Color.BackgroundTagGrey,
        _ => Color.BackgroundTagGrey
    };

    private static string StatusTooltip(AddonUpdateInfo row)
    {
        string updated = row.UpdatedAtUtc is null ? string.Empty : $" Installed version first seen {row.UpdatedAtUtc:yyyy-MM-dd HH:mm} UTC.";

        return row.Status switch
        {
            AddonUpdateStatus.RecentlyUpdated => $"Updated to {row.InstalledVersion}.{updated}",
            AddonUpdateStatus.UpdateAvailable => $"Installed {row.InstalledVersion}, latest {row.LatestVersion}.{updated}",
            AddonUpdateStatus.PrereleaseOnly => $"Installed {row.InstalledVersion}; only a newer prerelease ({row.LatestVersion}) is listed.{updated}",
            AddonUpdateStatus.CheckFailed => row.Error ?? "The NuGet check failed.",
            AddonUpdateStatus.NotOnNuGet => "The package id is not on the configured NuGet feed." + updated,
            AddonUpdateStatus.NotChecked => "No check has run yet." + updated,
            AddonUpdateStatus.UpToDate => $"Installed {row.InstalledVersion} is the newest listed version.{updated}",
            _ => $"Installed {row.InstalledVersion} is the newest listed version.{updated}"
        };
    }

    private static TagTableCellComponentProps BuildStatusTag(string? statusName, IDataContainer rowData)
    {
        var status = Enum.TryParse<AddonUpdateStatus>(statusName, out var parsed) ? parsed : AddonUpdateStatus.NotChecked;

        return new TagTableCellComponentProps
        {
            Label = StatusLabel(status),
            Color = StatusColor(status),
            TooltipText = rowData[StatusTooltipColumn]?.ToString() ?? string.Empty
        };
    }

    private static List<CalloutConfiguration> BuildCallouts(AddonUpdateCheckResult result, AgentLaunchDecision decision)
    {
        var callouts = new List<CalloutConfiguration>();

        if (!result.Checked)
        {
            callouts.Add(new CalloutConfiguration
            {
                Headline = "Not checked yet",
                Content = "Automatic checks are off. Use 'Check for updates' to query NuGet.",
                Type = CalloutType.QuickTip,
                Placement = CalloutPlacement.OnPaper
            });
        }
        else if (result.UpdateCount > 0)
        {
            var names = result.Addons.Where(a => a.Status == AddonUpdateStatus.UpdateAvailable).Select(a => $"{a.PackageId} {a.InstalledVersion} -> {a.LatestVersion}");
            callouts.Add(new CalloutConfiguration
            {
                Headline = $"{result.UpdateCount} update(s) available",
                Content = string.Join("; ", names) + $". Checked {result.CheckedAtUtc:yyyy-MM-dd HH:mm} UTC.",
                Type = CalloutType.FriendlyWarning,
                Placement = CalloutPlacement.OnPaper
            });
        }

        if (result.HasFailures)
        {
            callouts.Add(new CalloutConfiguration
            {
                Headline = "Some packages could not be checked",
                Content = "See the event log (source AddonManager, code UPDATECHECK) for details.",
                Type = CalloutType.FriendlyWarning,
                Placement = CalloutPlacement.OnPaper
            });
        }

        if (decision.Allowed)
        {
            var tools = new List<string>();
            if (decision.Detection.Has(AgentCli.ClaudeCode))
            { tools.Add("Claude Code"); }
            if (decision.Detection.Has(AgentCli.VsCode))
            { tools.Add("VS Code"); }
            if (decision.Detection.Has(AgentCli.CopilotCli))
            { tools.Add("GitHub Copilot CLI (detected, launch not supported)"); }

            callouts.Add(new CalloutConfiguration
            {
                Headline = "Agent launch enabled",
                Content = $"Found on this machine: {string.Join(", ", tools)}. Launches open an interactive session; you approve every edit there.",
                Type = CalloutType.QuickTip,
                Placement = CalloutPlacement.OnPaper
            });
        }

        return callouts;
    }
}
