using XperienceCommunity.AddonManager.Agent;

namespace XperienceCommunity.AddonManager.Tests.Agent;

public sealed class PathAgentCliDetectorTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "addonmanager-tests-" + Guid.NewGuid().ToString("N"));

    public PathAgentCliDetectorTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, recursive: true);

    private string Dir(string name)
    {
        string dir = Path.Combine(root, name);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string Touch(string dir, string fileName)
    {
        string path = Path.Combine(dir, fileName);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    [Fact]
    public void Finds_claude_cmd_and_code_cmd_on_windows_style_paths()
    {
        string npm = Dir("npm");
        string claude = Touch(npm, "claude.cmd");
        string vscode = Dir("vscode");
        string code = Touch(vscode, "code.cmd");

        var detection = PathAgentCliDetector.Detect(new[] { npm, vscode }, new[] { ".COM", ".EXE", ".CMD" });

        Assert.Equal(claude, detection.PathOf(AgentCli.ClaudeCode));
        Assert.Equal(code, detection.PathOf(AgentCli.VsCode));
        Assert.False(detection.Has(AgentCli.CopilotCli));
        Assert.True(detection.AnyLaunchable);
    }

    [Fact]
    public void Finds_extensionless_executables_when_no_extensions_are_given()
    {
        string bin = Dir("bin");
        string copilot = Touch(bin, "copilot");

        var detection = PathAgentCliDetector.Detect(new[] { bin }, Array.Empty<string>());

        Assert.Equal(copilot, detection.PathOf(AgentCli.CopilotCli));
        Assert.False(detection.AnyLaunchable);
    }

    [Fact]
    public void First_directory_on_path_wins_and_missing_directories_are_ignored()
    {
        string first = Dir("first");
        string second = Dir("second");
        string winner = Touch(first, "claude.exe");
        Touch(second, "claude.cmd");

        var detection = PathAgentCliDetector.Detect(new[] { Path.Combine(root, "missing"), first, second }, new[] { ".EXE", ".CMD" });

        Assert.Equal(winner, detection.PathOf(AgentCli.ClaudeCode));
    }

    [Fact]
    public void Nothing_found_yields_no_launchable_tools()
    {
        var detection = PathAgentCliDetector.Detect(new[] { Dir("empty") }, new[] { ".EXE" });

        Assert.Empty(detection.Paths);
        Assert.False(detection.AnyLaunchable);
    }
}
