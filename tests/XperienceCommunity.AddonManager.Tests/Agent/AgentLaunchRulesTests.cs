using XperienceCommunity.AddonManager.Agent;

namespace XperienceCommunity.AddonManager.Tests.Agent;

public class AgentLaunchRulesTests
{
    private static readonly AgentCliDetection claudeOnly = new(new Dictionary<AgentCli, string> { [AgentCli.ClaudeCode] = @"C:\tools\claude.cmd" });
    private static readonly AgentCliDetection copilotOnly = new(new Dictionary<AgentCli, string> { [AgentCli.CopilotCli] = @"C:\tools\copilot.exe" });

    [Theory]
    [InlineData("Development", true, true)]
    [InlineData("development", true, true)]
    [InlineData("Production", true, false)]
    [InlineData("Development", false, false)]
    public void Allowed_only_when_environment_matches_case_insensitively_and_user_is_in_role(string environment, bool inRole, bool expected)
    {
        var decision = AgentLaunchRules.Evaluate(environment, new[] { "Development" }, inRole, claudeOnly);

        Assert.Equal(expected, decision.Allowed);
        Assert.Equal(inRole, decision.UserInRole);
    }

    [Fact]
    public void A_detected_copilot_without_claude_or_vscode_is_not_launchable()
    {
        var decision = AgentLaunchRules.Evaluate("Development", new[] { "Development" }, userInRole: true, copilotOnly);

        Assert.False(decision.Allowed);
        Assert.True(decision.EnvironmentAllowed);
        Assert.Same(copilotOnly, decision.Detection);
    }

    [Fact]
    public void Nothing_detected_is_never_allowed()
    {
        var decision = AgentLaunchRules.Evaluate("Development", new[] { "Development" }, userInRole: true, AgentCliDetection.None);

        Assert.False(decision.Allowed);
    }

    [Fact]
    public void Additional_environments_can_be_allowed()
    {
        var decision = AgentLaunchRules.Evaluate("DevServer", new[] { "Development", "DevServer" }, userInRole: true, claudeOnly);

        Assert.True(decision.Allowed);
    }
}
