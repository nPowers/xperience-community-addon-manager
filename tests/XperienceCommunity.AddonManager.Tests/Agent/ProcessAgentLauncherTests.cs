using System.Diagnostics;

using CMS.Core;

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using XperienceCommunity.AddonManager.Agent;
using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Agent;

public sealed class ProcessAgentLauncherTests : IDisposable
{
    private static readonly DateTimeOffset now = new(2026, 9, 2, 12, 0, 0, TimeSpan.Zero);
    private readonly string root = Path.Combine(Path.GetTempPath(), "addonmanager-launch-" + Guid.NewGuid().ToString("N"));

    public ProcessAgentLauncherTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, recursive: true);

    private sealed class FakeStarter : IProcessStarter
    {
        public List<ProcessStartInfo> Started { get; } = [];
        public Exception? Throw { get; set; }

        public void Start(ProcessStartInfo startInfo)
        {
            if (Throw is not null)
            {
                throw Throw;
            }

            Started.Add(startInfo);
        }
    }

    private sealed class FakeDetector(AgentCliDetection detection) : IAgentCliDetector
    {
        public AgentCliDetection Detect() => detection;
    }

    private sealed class FakeEventLog : IEventLogService
    {
        public List<EventLogData> Events { get; } = [];
        public void LogEvent(EventLogData eventLogData) => Events.Add(eventLogData);
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeHostEnvironment(string contentRoot) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static AddonUpdateInfo Row(string id, string installed, string latest) =>
        new(id, installed, AddonSource.NuGet, AddonUpdateStatus.UpdateAvailable, latest, null, $"https://www.nuget.org/packages/{id}/{latest}", null, now);

    private (ProcessAgentLauncher launcher, FakeStarter starter, FakeEventLog log, string repo, string claudePath, string codePath) Build(bool withClaude = true, bool withCode = true, string? repositoryRoot = null)
    {
        string repo = repositoryRoot ?? Path.Combine(root, "repo");
        Directory.CreateDirectory(repo);
        string claudePath = Path.Combine(root, "claude.cmd");
        string codePath = Path.Combine(root, "code.cmd");
        var paths = new Dictionary<AgentCli, string>();
        if (withClaude)
        { paths[AgentCli.ClaudeCode] = claudePath; }
        if (withCode)
        { paths[AgentCli.VsCode] = codePath; }

        var options = new AddonManagerOptions { RepositoryRoot = repositoryRoot, InstructionsDirectory = "App_Data/AddonManager" };
        var starter = new FakeStarter();
        var log = new FakeEventLog();
        var launcher = new ProcessAgentLauncher(starter, new FakeDetector(new AgentCliDetection(paths)), Options.Create(options),
            new FakeHostEnvironment(repo), log, new FakeTimeProvider());
        return (launcher, starter, log, repo, claudePath, codePath);
    }

    [WindowsFact]
    public async Task Claude_launch_writes_the_instructions_file_and_opens_a_console_in_the_repository()
    {
        var (launcher, starter, log, repo, claudePath, _) = Build();
        var packages = new[] { Row("Acme.Widgets", "1.0.0", "2.0.0") };

        var outcome = await launcher.LaunchAsync(AgentCli.ClaudeCode, packages, "administrator", CancellationToken.None);

        Assert.True(outcome.Started, outcome.Message);
        Assert.NotNull(outcome.InstructionsFilePath);
        Assert.StartsWith(Path.Combine(repo, "App_Data", "AddonManager"), outcome.InstructionsFilePath);
        string instructions = await File.ReadAllTextAsync(outcome.InstructionsFilePath);
        Assert.Contains("Acme.Widgets: 1.0.0 -> 2.0.0", instructions);
        Assert.Contains(repo, instructions);

        var start = Assert.Single(starter.Started);
        Assert.Equal(Environment.SystemDirectory + @"\cmd.exe", start.FileName);
        Assert.Equal(repo, start.WorkingDirectory);
        Assert.Contains("start", start.ArgumentList);
        Assert.Contains(claudePath, start.ArgumentList);
        // The rendered prompt never travels on the command line; only a pointer to the file does.
        Assert.DoesNotContain(start.ArgumentList, a => a.Contains("Acme.Widgets"));
        Assert.Contains(start.ArgumentList, a => a.Contains(outcome.InstructionsFilePath));

        var evt = Assert.Single(log.Events);
        Assert.Equal("AGENTLAUNCH", evt.EventCode);
        Assert.Contains("administrator", evt.EventDescription);
        Assert.Contains("Acme.Widgets", evt.EventDescription);
    }

    [WindowsFact]
    public async Task VsCode_launch_opens_the_repository_and_the_instructions_file()
    {
        var (launcher, starter, _, repo, _, codePath) = Build();

        var outcome = await launcher.LaunchAsync(AgentCli.VsCode, new[] { Row("Acme.Widgets", "1.0.0", "2.0.0") }, "administrator", CancellationToken.None);

        Assert.True(outcome.Started, outcome.Message);
        var start = Assert.Single(starter.Started);
        Assert.Contains(codePath, start.ArgumentList);
        Assert.Contains(repo, start.ArgumentList);
        Assert.Contains(outcome.InstructionsFilePath!, start.ArgumentList);
    }

    [WindowsFact]
    public async Task Explicit_repository_root_overrides_the_content_root()
    {
        string customRepo = Path.Combine(root, "elsewhere");
        var (launcher, starter, _, _, _, _) = Build(repositoryRoot: customRepo);

        var outcome = await launcher.LaunchAsync(AgentCli.ClaudeCode, new[] { Row("Acme.Widgets", "1.0.0", "2.0.0") }, "administrator", CancellationToken.None);

        Assert.True(outcome.Started, outcome.Message);
        Assert.Equal(customRepo, Assert.Single(starter.Started).WorkingDirectory);
        Assert.StartsWith(Path.Combine(customRepo, "App_Data", "AddonManager"), outcome.InstructionsFilePath);
    }

    [Fact]
    public async Task Missing_cli_fails_without_starting_anything()
    {
        var (launcher, starter, log, _, _, _) = Build(withClaude: false);

        var outcome = await launcher.LaunchAsync(AgentCli.ClaudeCode, new[] { Row("Acme.Widgets", "1.0.0", "2.0.0") }, "administrator", CancellationToken.None);

        Assert.False(outcome.Started);
        Assert.Contains("not found", outcome.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(starter.Started);
        Assert.Empty(log.Events);
    }

    [Fact]
    public async Task Empty_package_set_fails_without_starting_anything()
    {
        var (launcher, starter, _, _, _, _) = Build();

        var outcome = await launcher.LaunchAsync(AgentCli.ClaudeCode, Array.Empty<AddonUpdateInfo>(), "administrator", CancellationToken.None);

        Assert.False(outcome.Started);
        Assert.Empty(starter.Started);
    }

    [NonWindowsFact]
    public async Task Launch_is_refused_off_windows_without_starting_anything()
    {
        var (launcher, starter, _, _, _, _) = Build();

        var outcome = await launcher.LaunchAsync(AgentCli.ClaudeCode, new[] { Row("Acme.Widgets", "1.0.0", "2.0.0") }, "administrator", CancellationToken.None);

        Assert.False(outcome.Started);
        Assert.Contains("only supported on Windows", outcome.Message);
        Assert.Empty(starter.Started);
    }

    [WindowsFact]
    public async Task Process_start_failure_is_reported_and_logged()
    {
        var (launcher, starter, log, _, _, _) = Build();
        starter.Throw = new InvalidOperationException("cannot start");

        var outcome = await launcher.LaunchAsync(AgentCli.ClaudeCode, new[] { Row("Acme.Widgets", "1.0.0", "2.0.0") }, "administrator", CancellationToken.None);

        Assert.False(outcome.Started);
        Assert.Contains("cannot start", outcome.Message);
        Assert.Equal("AGENTLAUNCHFAILED", Assert.Single(log.Events).EventCode);
    }
}
