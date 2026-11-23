using System.Text.Json;
using System.Text.Json.Serialization;

using XperienceCommunity.AddonManager.Installed;

namespace XperienceCommunity.AddonManager.Updates;

/// <summary>Persists the version-history JSON for the current environment.</summary>
public interface IAddonVersionHistoryStore
{
    /// <summary>Returns the stored JSON, or null when nothing has been stored yet.</summary>
    public string? Load();

    public void Save(string json);
}

/// <summary>Tracks which installed version was last seen per package and when it changed.</summary>
public interface IAddonVersionHistory
{
    /// <summary>
    /// Records the installed versions and returns, per package id, when its current version was first observed
    /// (null for packages first seen in the baseline observation).
    /// </summary>
    public IReadOnlyDictionary<string, DateTimeOffset?> Observe(IReadOnlyList<InstalledAddon> installed, DateTimeOffset now);
}

/// <summary>One package's entry in the version history.</summary>
public sealed record AddonVersionHistoryEntry(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("updatedAtUtc")] DateTimeOffset? UpdatedAtUtc);

/// <summary>Default <see cref="IAddonVersionHistory"/>: JSON state behind an <see cref="IAddonVersionHistoryStore"/>.</summary>
public sealed class AddonVersionHistory : IAddonVersionHistory
{
    private static readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = false };

    private readonly IAddonVersionHistoryStore store;
    private readonly Lock sync = new();

    public AddonVersionHistory(IAddonVersionHistoryStore store) => this.store = store;

    public IReadOnlyDictionary<string, DateTimeOffset?> Observe(IReadOnlyList<InstalledAddon> installed, DateTimeOffset now)
    {
        lock (sync)
        {
            var previous = Parse(store.Load());
            var (state, changed) = Apply(previous, installed, now);

            if (changed)
            {
                store.Save(Serialize(state));
            }

            return state.ToDictionary(pair => pair.Key, pair => pair.Value.UpdatedAtUtc, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Pure state transition: a package seen for the first time is recorded as a baseline (no update time); a package
    /// whose version differs from the recorded one gets <paramref name="now"/> as its update time; an unchanged
    /// package keeps its entry; packages no longer installed are dropped.
    /// </summary>
    public static (IReadOnlyDictionary<string, AddonVersionHistoryEntry> State, bool Changed) Apply(
        IReadOnlyDictionary<string, AddonVersionHistoryEntry> previous,
        IReadOnlyList<InstalledAddon> installed,
        DateTimeOffset now)
    {
        var state = new Dictionary<string, AddonVersionHistoryEntry>(StringComparer.OrdinalIgnoreCase);
        bool changed = false;

        foreach (var addon in installed)
        {
            if (!previous.TryGetValue(addon.PackageId, out var entry))
            {
                state[addon.PackageId] = new AddonVersionHistoryEntry(addon.InstalledVersion, UpdatedAtUtc: null);
                changed = true;
            }
            else if (!string.Equals(entry.Version, addon.InstalledVersion, StringComparison.OrdinalIgnoreCase))
            {
                state[addon.PackageId] = new AddonVersionHistoryEntry(addon.InstalledVersion, now);
                changed = true;
            }
            else
            {
                state[addon.PackageId] = entry;
            }
        }

        if (previous.Keys.Any(id => !state.ContainsKey(id)))
        {
            changed = true;
        }

        return (state, changed);
    }

    /// <summary>Parses stored JSON; invalid or empty input yields an empty state.</summary>
    public static IReadOnlyDictionary<string, AddonVersionHistoryEntry> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, AddonVersionHistoryEntry>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, AddonVersionHistoryEntry>>(json, jsonOptions);
            return parsed is null
                ? new Dictionary<string, AddonVersionHistoryEntry>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, AddonVersionHistoryEntry>(parsed, StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return new Dictionary<string, AddonVersionHistoryEntry>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static string Serialize(IReadOnlyDictionary<string, AddonVersionHistoryEntry> state) =>
        JsonSerializer.Serialize(state.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(p => p.Key, p => p.Value), jsonOptions);
}
