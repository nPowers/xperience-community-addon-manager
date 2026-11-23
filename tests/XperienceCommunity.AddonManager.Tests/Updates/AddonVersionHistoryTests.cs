using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Updates;

public class AddonVersionHistoryTests
{
    private static readonly DateTimeOffset t1 = new(2026, 9, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset t2 = t1.AddDays(3);

    internal sealed class InMemoryStore : IAddonVersionHistoryStore
    {
        public string? Json { get; set; }
        public int Saves { get; private set; }
        public string? Load() => Json;
        public void Save(string json) { Json = json; Saves++; }
    }

    private static InstalledAddon Installed(string id, string version) => new(id, version, AddonSource.NuGet);

    [Fact]
    public void First_observation_is_a_baseline_with_no_update_dates()
    {
        var store = new InMemoryStore();
        var history = new AddonVersionHistory(store);

        var result = history.Observe(new[] { Installed("Acme.Widgets", "1.0.0"), Installed("Acme.Gadgets", "3.0.0") }, t1);

        Assert.Null(result["Acme.Widgets"]);
        Assert.Null(result["Acme.Gadgets"]);
        Assert.Equal(1, store.Saves);
        Assert.Contains("1.0.0", store.Json);
    }

    [Fact]
    public void A_version_change_stamps_the_observation_time()
    {
        var store = new InMemoryStore();
        var history = new AddonVersionHistory(store);
        history.Observe(new[] { Installed("Acme.Widgets", "1.0.0") }, t1);

        var result = history.Observe(new[] { Installed("Acme.Widgets", "2.0.0") }, t2);

        Assert.Equal(t2, result["Acme.Widgets"]);
        Assert.Equal(2, store.Saves);
    }

    [Fact]
    public void An_unchanged_version_keeps_the_earlier_time_and_does_not_save()
    {
        var store = new InMemoryStore();
        var history = new AddonVersionHistory(store);
        history.Observe(new[] { Installed("Acme.Widgets", "1.0.0") }, t1);
        history.Observe(new[] { Installed("Acme.Widgets", "2.0.0") }, t2);
        int savesBefore = store.Saves;

        var result = history.Observe(new[] { Installed("Acme.Widgets", "2.0.0") }, t2.AddDays(5));

        Assert.Equal(t2, result["Acme.Widgets"]);
        Assert.Equal(savesBefore, store.Saves);
    }

    [Fact]
    public void Packages_no_longer_installed_are_dropped_and_newly_installed_ones_are_baselined()
    {
        var store = new InMemoryStore();
        var history = new AddonVersionHistory(store);
        history.Observe(new[] { Installed("Acme.Old", "1.0.0") }, t1);

        var result = history.Observe(new[] { Installed("Acme.New", "1.0.0") }, t2);

        Assert.Null(result["Acme.New"]);
        Assert.DoesNotContain("Acme.Old", store.Json);
        Assert.False(result.ContainsKey("Acme.Old"));
    }

    [Fact]
    public void State_survives_a_round_trip_through_the_store()
    {
        var store = new InMemoryStore();
        new AddonVersionHistory(store).Observe(new[] { Installed("Acme.Widgets", "1.0.0") }, t1);
        new AddonVersionHistory(store).Observe(new[] { Installed("Acme.Widgets", "2.0.0") }, t2);

        var result = new AddonVersionHistory(store).Observe(new[] { Installed("Acme.Widgets", "2.0.0") }, t2.AddDays(1));

        Assert.Equal(t2, result["Acme.Widgets"]);
    }

    [Fact]
    public void Corrupt_stored_json_is_treated_as_an_empty_baseline()
    {
        var store = new InMemoryStore { Json = "{ not json" };
        var history = new AddonVersionHistory(store);

        var result = history.Observe(new[] { Installed("Acme.Widgets", "1.0.0") }, t1);

        Assert.Null(result["Acme.Widgets"]);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public void Package_id_matching_is_case_insensitive()
    {
        var store = new InMemoryStore();
        var history = new AddonVersionHistory(store);
        history.Observe(new[] { Installed("Acme.Widgets", "1.0.0") }, t1);

        var result = history.Observe(new[] { Installed("acme.widgets", "2.0.0") }, t2);

        Assert.Equal(t2, result["acme.widgets"]);
    }
}
