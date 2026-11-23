using CMS.DataEngine;

using Microsoft.Extensions.Options;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>
/// Stores the version history in a hidden Kentico settings key. Settings keys are excluded from Continuous Integration,
/// so the history is per environment and survives deployments without adding any schema.
/// </summary>
public sealed class SettingsKeyVersionHistoryStore : IAddonVersionHistoryStore
{
    private readonly IInfoProvider<SettingsKeyInfo> settingsKeyProvider;
    private readonly IOptions<AddonManagerOptions> options;

    public SettingsKeyVersionHistoryStore(IInfoProvider<SettingsKeyInfo> settingsKeyProvider, IOptions<AddonManagerOptions> options)
    {
        this.settingsKeyProvider = settingsKeyProvider;
        this.options = options;
    }

    public string? Load() => settingsKeyProvider.Get(options.Value.VersionHistorySettingsKeyName)?.KeyValue;

    public void Save(string json)
    {
        string keyName = options.Value.VersionHistorySettingsKeyName;
        var key = settingsKeyProvider.Get(keyName) ?? new SettingsKeyInfo
        {
            KeyName = keyName,
            KeyDisplayName = "Add-on manager version history",
            KeyDescription = "Last seen version per community add-on and when it changed (XperienceCommunity.AddonManager). Managed automatically.",
            KeyType = "longtext",
            KeyIsHidden = true
        };

        key.KeyValue = json;
        settingsKeyProvider.Set(key);
    }
}
