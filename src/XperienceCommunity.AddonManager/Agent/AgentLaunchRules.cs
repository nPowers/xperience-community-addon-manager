namespace XperienceCommunity.AddonManager.Agent;

/// <summary>Why the launch buttons are, or are not, shown.</summary>
public sealed record AgentLaunchDecision(bool Allowed, bool EnvironmentAllowed, bool UserInRole, AgentCliDetection Detection);

/// <summary>Pure gating rule: environment allowed AND user in the agent role AND a launchable CLI found.</summary>
public static class AgentLaunchRules
{
    public static AgentLaunchDecision Evaluate(string environmentName, IEnumerable<string> allowedEnvironments, bool userInRole, AgentCliDetection detection)
    {
        bool environmentAllowed = allowedEnvironments.Any(allowed => string.Equals(allowed, environmentName, StringComparison.OrdinalIgnoreCase));
        bool allowed = environmentAllowed && userInRole && detection.AnyLaunchable;

        return new AgentLaunchDecision(allowed, environmentAllowed, userInRole, detection);
    }
}

/// <summary>Evaluates the launch gate for the current request (environment, signed-in admin's role, detected CLIs).</summary>
public interface IAgentLaunchGate
{
    public Task<AgentLaunchDecision> EvaluateAsync(CancellationToken cancellationToken);
}
