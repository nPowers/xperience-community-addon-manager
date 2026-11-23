using CMS.DataEngine;
using CMS.Membership;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace XperienceCommunity.AddonManager.Agent;

/// <summary>
/// <see cref="IAgentLaunchGate"/> backed by Kentico membership: the signed-in admin user (from the request identity)
/// must be a member of <see cref="AddonManagerOptions.AgentRoleName"/>.
/// </summary>
public sealed class KenticoAgentLaunchGate : IAgentLaunchGate
{
    private readonly IHostEnvironment hostEnvironment;
    private readonly IOptions<AddonManagerOptions> options;
    private readonly IAgentCliDetector cliDetector;
    private readonly IHttpContextAccessor httpContextAccessor;
    private readonly IInfoProvider<UserInfo> userProvider;
    private readonly IInfoProvider<RoleInfo> roleProvider;
    private readonly IInfoProvider<UserRoleInfo> userRoleProvider;

    public KenticoAgentLaunchGate(
        IHostEnvironment hostEnvironment,
        IOptions<AddonManagerOptions> options,
        IAgentCliDetector cliDetector,
        IHttpContextAccessor httpContextAccessor,
        IInfoProvider<UserInfo> userProvider,
        IInfoProvider<RoleInfo> roleProvider,
        IInfoProvider<UserRoleInfo> userRoleProvider)
    {
        this.hostEnvironment = hostEnvironment;
        this.options = options;
        this.cliDetector = cliDetector;
        this.httpContextAccessor = httpContextAccessor;
        this.userProvider = userProvider;
        this.roleProvider = roleProvider;
        this.userRoleProvider = userRoleProvider;
    }

    /// <summary>User name of the signed-in admin, or null.</summary>
    public string? CurrentUserName => httpContextAccessor.HttpContext?.User?.Identity?.Name;

    public async Task<AgentLaunchDecision> EvaluateAsync(CancellationToken cancellationToken)
    {
        bool inRole = await IsCurrentUserInRoleAsync(options.Value.AgentRoleName, cancellationToken);

        return AgentLaunchRules.Evaluate(
            hostEnvironment.EnvironmentName,
            options.Value.AllowedAgentLaunchEnvironments,
            inRole,
            cliDetector.Detect());
    }

    private async Task<bool> IsCurrentUserInRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        string? userName = CurrentUserName;
        if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(roleName))
        {
            return false;
        }

        var user = (await userProvider.Get().WhereEquals(nameof(UserInfo.UserName), userName).GetEnumerableTypedResultAsync(cancellationToken: cancellationToken)).FirstOrDefault();
        if (user is null)
        {
            return false;
        }

        var role = (await roleProvider.Get().WhereEquals(nameof(RoleInfo.RoleName), roleName).GetEnumerableTypedResultAsync(cancellationToken: cancellationToken)).FirstOrDefault();
        if (role is null)
        {
            return false;
        }

        var binding = await userRoleProvider.Get()
            .WhereEquals(nameof(UserRoleInfo.UserID), user.UserID)
            .WhereEquals(nameof(UserRoleInfo.RoleID), role.RoleID)
            .GetEnumerableTypedResultAsync(cancellationToken: cancellationToken);

        return binding.Any();
    }
}
