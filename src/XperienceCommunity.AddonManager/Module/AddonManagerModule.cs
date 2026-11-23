using CMS;
using CMS.Base;
using CMS.Core;
using CMS.DataEngine;
using CMS.Membership;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using XperienceCommunity.AddonManager.Module;

[assembly: RegisterModule(typeof(AddonManagerModule))]

namespace XperienceCommunity.AddonManager.Module;

/// <summary>
/// Startup hook: ensures the agent role (and its bootstrap members) once the application is initialized.
/// No database classes are installed; the role is an ordinary CI-tracked object.
/// </summary>
internal sealed class AddonManagerModule : CMS.DataEngine.Module
{
    private IServiceProvider? services;

    public AddonManagerModule()
        : base(nameof(AddonManagerModule))
    {
    }

    protected override void OnInit(ModuleInitParameters parameters)
    {
        base.OnInit(parameters);

        services = parameters.Services;
        ApplicationEvents.Initialized.Execute += (_, _) => EnsureAgentRole();
    }

    private void EnsureAgentRole()
    {
        if (services is null)
        {
            return;
        }

        var options = services.GetService<IOptions<AddonManagerOptions>>()?.Value;
        if (options is null || !options.EnsureAgentRole)
        {
            return;
        }

        var eventLogService = services.GetRequiredService<IEventLogService>();
        try
        {
            new AgentRoleInstaller(
                services.GetRequiredService<IInfoProvider<RoleInfo>>(),
                services.GetRequiredService<IInfoProvider<UserInfo>>(),
                services.GetRequiredService<IInfoProvider<UserRoleInfo>>(),
                eventLogService).Ensure(options);
        }
        catch (Exception ex)
        {
            // Never block startup over the convenience role; the launch buttons simply stay hidden.
            eventLogService.LogException(AgentRoleInstaller.EventSource, AgentRoleInstaller.EventCodeRole, ex);
        }
    }
}
