using System.Diagnostics;

using CMS.Core;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using XperienceCommunity.AddonManager.Updates;

using IOPath = System.IO.Path;

namespace XperienceCommunity.AddonManager.Agent;

/// <summary>Result of a launch attempt.</summary>
public sealed record AgentLaunchOutcome(bool Started, string Message, string? InstructionsFilePath);

/// <summary>Hands an update set to an agent CLI or VS Code.</summary>
public interface IAgentLauncher
{
    public Task<AgentLaunchOutcome> LaunchAsync(AgentCli cli, IReadOnlyList<AddonUpdateInfo> packages, string userName, CancellationToken cancellationToken);
}

/// <summary>
/// Writes the rendered instructions to a file and starts the tool pointing at it. Nothing runs unattended: Claude Code
/// opens in its own console window, VS Code opens the repository with the instructions file. The rendered prompt never
/// travels on a command line; only the path of the instructions file does.
/// </summary>
public sealed class ProcessAgentLauncher : IAgentLauncher
{
    internal const string EventSource = "AddonManager";
    internal const string EventCodeLaunch = "AGENTLAUNCH";
    internal const string EventCodeLaunchFailed = "AGENTLAUNCHFAILED";

    private readonly IProcessStarter processStarter;
    private readonly IAgentCliDetector cliDetector;
    private readonly IOptions<AddonManagerOptions> options;
    private readonly IHostEnvironment hostEnvironment;
    private readonly IEventLogService eventLogService;
    private readonly TimeProvider timeProvider;

    public ProcessAgentLauncher(
        IProcessStarter processStarter,
        IAgentCliDetector cliDetector,
        IOptions<AddonManagerOptions> options,
        IHostEnvironment hostEnvironment,
        IEventLogService eventLogService,
        TimeProvider timeProvider)
    {
        this.processStarter = processStarter;
        this.cliDetector = cliDetector;
        this.options = options;
        this.hostEnvironment = hostEnvironment;
        this.eventLogService = eventLogService;
        this.timeProvider = timeProvider;
    }

    public async Task<AgentLaunchOutcome> LaunchAsync(AgentCli cli, IReadOnlyList<AddonUpdateInfo> packages, string userName, CancellationToken cancellationToken)
    {
        if (packages.Count == 0)
        {
            return new AgentLaunchOutcome(false, "No packages selected.", null);
        }

        if (cli == AgentCli.CopilotCli)
        {
            return new AgentLaunchOutcome(false, "Launching the GitHub Copilot CLI is not supported in this version.", null);
        }

        string? toolPath = cliDetector.Detect().PathOf(cli);
        if (toolPath is null)
        {
            return new AgentLaunchOutcome(false, $"{DisplayName(cli)} was not found on PATH.", null);
        }

        if (!OperatingSystem.IsWindows())
        {
            return new AgentLaunchOutcome(false, "Launching a console window is only supported on Windows in this version.", null);
        }

        var settings = options.Value;
        string repositoryRoot = IOPath.GetFullPath(settings.RepositoryRoot ?? hostEnvironment.ContentRootPath);
        string instructionsDirectory = IOPath.GetFullPath(IOPath.IsPathRooted(settings.InstructionsDirectory)
            ? settings.InstructionsDirectory
            : IOPath.Combine(repositoryRoot, settings.InstructionsDirectory));

        var now = timeProvider.GetUtcNow();
        string branchName = AgentPromptTemplate.SuggestBranchName(packages, now);
        string instructions = AgentPromptTemplate.Render(settings.PromptTemplate, packages, repositoryRoot, branchName);
        string fileName = $"{now:yyyyMMdd-HHmmss}-{(packages.Count == 1 ? AgentPromptTemplate.Slug(packages[0].PackageId) : "all")}.md";
        string filePath = IOPath.Combine(instructionsDirectory, fileName);

        Directory.CreateDirectory(instructionsDirectory);
        await File.WriteAllTextAsync(filePath, instructions, cancellationToken);

        var startInfo = cli == AgentCli.ClaudeCode
            ? BuildClaudeCodeStart(toolPath, repositoryRoot, filePath)
            : BuildVsCodeStart(toolPath, repositoryRoot, filePath);

        string packageIds = string.Join(", ", packages.Select(p => $"{p.PackageId} {p.InstalledVersion} -> {p.LatestVersion ?? "latest"}"));

        try
        {
            processStarter.Start(startInfo);
        }
        catch (Exception ex)
        {
            eventLogService.LogException(EventSource, EventCodeLaunchFailed, ex,
                additionalMessage: $"{userName} tried to launch {DisplayName(cli)} for {packageIds}; instructions: {filePath}");
            return new AgentLaunchOutcome(false, $"Could not start {DisplayName(cli)}: {ex.Message}", filePath);
        }

        eventLogService.LogInformation(EventSource, EventCodeLaunch,
            $"{userName} launched {DisplayName(cli)} for {packageIds}. Instructions: {filePath}");

        return new AgentLaunchOutcome(true,
            $"{DisplayName(cli)} started for {packages.Count} package(s). Instructions: {filePath}", filePath);
    }

    private static string DisplayName(AgentCli cli) => cli switch
    {
        AgentCli.ClaudeCode => "Claude Code",
        AgentCli.VsCode => "VS Code",
        AgentCli.CopilotCli => "GitHub Copilot CLI",
        _ => cli.ToString()
    };

    // cmd /c start "<title>" /D "<repo>" "<claude>" "<pointer prompt>": a new interactive console in the repository.
    private static ProcessStartInfo BuildClaudeCodeStart(string claudePath, string repositoryRoot, string instructionsFile)
    {
        var startInfo = NewCmdStart(repositoryRoot);
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("start");
        startInfo.ArgumentList.Add("Add-on manager: Claude Code");
        startInfo.ArgumentList.Add("/D");
        startInfo.ArgumentList.Add(repositoryRoot);
        startInfo.ArgumentList.Add(claudePath);
        startInfo.ArgumentList.Add($"Read the file {instructionsFile} and follow the instructions in it exactly.");
        return startInfo;
    }

    // cmd /c start "" /D "<repo>" "<code>" "<repo>" "<instructions>": VS Code on the repository with the file open.
    private static ProcessStartInfo BuildVsCodeStart(string codePath, string repositoryRoot, string instructionsFile)
    {
        var startInfo = NewCmdStart(repositoryRoot);
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("start");
        startInfo.ArgumentList.Add(string.Empty);
        startInfo.ArgumentList.Add("/D");
        startInfo.ArgumentList.Add(repositoryRoot);
        startInfo.ArgumentList.Add(codePath);
        startInfo.ArgumentList.Add(repositoryRoot);
        startInfo.ArgumentList.Add(instructionsFile);
        return startInfo;
    }

    // Full path to the system cmd.exe, so a cmd.exe earlier on the PATH cannot be started instead.
    private static ProcessStartInfo NewCmdStart(string workingDirectory) => new(Environment.SystemDirectory + @"\cmd.exe")
    {
        WorkingDirectory = workingDirectory,
        UseShellExecute = false,
        CreateNoWindow = true
    };
}
