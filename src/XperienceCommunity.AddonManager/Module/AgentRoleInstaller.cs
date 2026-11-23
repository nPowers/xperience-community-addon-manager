using CMS.Core;
using CMS.DataEngine;
using CMS.Membership;

namespace XperienceCommunity.AddonManager.Module;

/// <summary>
/// Ensures the agent role exists and the configured bootstrap users are members. Idempotent; runs at startup.
/// </summary>
internal sealed class AgentRoleInstaller
{
    internal const string EventSource = "AddonManager";
    internal const string EventCodeRole = "ROLEINSTALL";

    private readonly IInfoProvider<RoleInfo> roleProvider;
    private readonly IInfoProvider<UserInfo> userProvider;
    private readonly IInfoProvider<UserRoleInfo> userRoleProvider;
    private readonly IEventLogService eventLogService;

    public AgentRoleInstaller(
        IInfoProvider<RoleInfo> roleProvider,
        IInfoProvider<UserInfo> userProvider,
        IInfoProvider<UserRoleInfo> userRoleProvider,
        IEventLogService eventLogService)
    {
        this.roleProvider = roleProvider;
        this.userProvider = userProvider;
        this.userRoleProvider = userRoleProvider;
        this.eventLogService = eventLogService;
    }

    public void Ensure(AddonManagerOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.AgentRoleName))
        {
            return;
        }

        var role = roleProvider.Get().WhereEquals(nameof(RoleInfo.RoleName), options.AgentRoleName).FirstOrDefault();
        if (role is null)
        {
            role = new RoleInfo
            {
                RoleName = options.AgentRoleName,
                RoleDisplayName = string.IsNullOrWhiteSpace(options.AgentRoleDisplayName) ? options.AgentRoleName : options.AgentRoleDisplayName,
                RoleDescription = "Members may hand add-on updates to an AI coding agent from the Add-on manager application (XperienceCommunity.AddonManager)."
            };
            roleProvider.Set(role);
            eventLogService.LogInformation(EventSource, EventCodeRole, $"Created role '{options.AgentRoleName}'.");
        }

        foreach (string userName in options.AgentRoleBootstrapMembers.Where(name => !string.IsNullOrWhiteSpace(name)))
        {
            var user = userProvider.Get().WhereEquals(nameof(UserInfo.UserName), userName).FirstOrDefault();
            if (user is null)
            {
                eventLogService.LogWarning(EventSource, EventCodeRole, $"Bootstrap member '{userName}' for role '{options.AgentRoleName}' does not exist; skipped.");
                continue;
            }

            bool isMember = userRoleProvider.Get()
                .WhereEquals(nameof(UserRoleInfo.UserID), user.UserID)
                .WhereEquals(nameof(UserRoleInfo.RoleID), role.RoleID)
                .Any();

            if (!isMember)
            {
                userRoleProvider.Set(new UserRoleInfo { UserID = user.UserID, RoleID = role.RoleID });
                eventLogService.LogInformation(EventSource, EventCodeRole, $"Added user '{userName}' to role '{options.AgentRoleName}'.");
            }
        }
    }
}
