using IOPath = System.IO.Path;

namespace XperienceCommunity.AddonManager.Agent;

/// <summary>
/// Finds <c>claude</c>, <c>copilot</c> and <c>code</c> on PATH (honouring PATHEXT on Windows). The result is cached
/// for the lifetime of the process.
/// </summary>
public sealed class PathAgentCliDetector : IAgentCliDetector
{
    private static readonly IReadOnlyDictionary<AgentCli, string> commandNames = new Dictionary<AgentCli, string>
    {
        [AgentCli.ClaudeCode] = "claude",
        [AgentCli.CopilotCli] = "copilot",
        [AgentCli.VsCode] = "code"
    };

    private readonly Lazy<AgentCliDetection> detection;

    public PathAgentCliDetector() => detection = new Lazy<AgentCliDetection>(() => Detect(
                                              (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(IOPath.PathSeparator, StringSplitOptions.RemoveEmptyEntries),
                                              OperatingSystem.IsWindows()
                                                  ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries)
                                                  : Array.Empty<string>()));

    public AgentCliDetection Detect() => detection.Value;

    /// <summary>Pure detection over explicit directories and executable extensions (empty = extensionless files).</summary>
    public static AgentCliDetection Detect(IEnumerable<string> pathDirectories, IEnumerable<string> executableExtensions)
    {
        var extensions = executableExtensions.ToList();
        var found = new Dictionary<AgentCli, string>();

        foreach (string directory in pathDirectories)
        {
            if (found.Count == commandNames.Count)
            {
                break;
            }

            if (!Directory.Exists(directory))
            {
                continue;
            }

            // Match file names case-insensitively but report the path as it exists on disk.
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.EnumerateFiles(directory))
            {
                files.TryAdd(IOPath.GetFileName(file), file);
            }

            foreach (var (cli, command) in commandNames)
            {
                if (found.ContainsKey(cli))
                {
                    continue;
                }

                var candidates = extensions.Count == 0
                    ? new[] { command }
                    : extensions.Select(extension => command + extension);

                foreach (string candidate in candidates)
                {
                    if (files.TryGetValue(candidate, out string? path))
                    {
                        found[cli] = path;
                        break;
                    }
                }
            }
        }

        return new AgentCliDetection(found);
    }
}
