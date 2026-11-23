namespace XperienceCommunity.AddonManager.Agent;

/// <summary>Command-line tools the Add-on manager knows how to hand work to.</summary>
public enum AgentCli
{
    /// <summary>The Claude Code CLI (<c>claude</c>).</summary>
    ClaudeCode,

    /// <summary>GitHub Copilot CLI (<c>copilot</c>). Detected only; not launched in v1.</summary>
    CopilotCli,

    /// <summary>Visual Studio Code (<c>code</c>).</summary>
    VsCode
}

/// <summary>Which CLIs were found on PATH, and where.</summary>
public sealed record AgentCliDetection(IReadOnlyDictionary<AgentCli, string> Paths)
{
    public static readonly AgentCliDetection None = new(new Dictionary<AgentCli, string>());

    public bool Has(AgentCli cli) => Paths.ContainsKey(cli);

    /// <summary>True when at least one launchable tool (Claude Code or VS Code) is present.</summary>
    public bool AnyLaunchable => Has(AgentCli.ClaudeCode) || Has(AgentCli.VsCode);

    public string? PathOf(AgentCli cli) => Paths.TryGetValue(cli, out string? path) ? path : null;
}

/// <summary>Detects agent CLIs on the machine running the application.</summary>
public interface IAgentCliDetector
{
    public AgentCliDetection Detect();
}

/// <summary>Starts a process. Abstracted so the launcher can be tested without spawning anything.</summary>
public interface IProcessStarter
{
    public void Start(System.Diagnostics.ProcessStartInfo startInfo);
}

/// <summary>Default <see cref="IProcessStarter"/>: <see cref="System.Diagnostics.Process.Start(System.Diagnostics.ProcessStartInfo)"/>.</summary>
public sealed class ProcessStarter : IProcessStarter
{
    public void Start(System.Diagnostics.ProcessStartInfo startInfo)
    {
        using var process = System.Diagnostics.Process.Start(startInfo);
    }
}
