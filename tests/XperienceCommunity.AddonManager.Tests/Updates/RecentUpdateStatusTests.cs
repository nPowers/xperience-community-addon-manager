using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Updates;

public class RecentUpdateStatusTests
{
    private static readonly DateTimeOffset now = new(2026, 9, 12, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan window = TimeSpan.FromDays(10);

    private static AddonUpdateInfo Row(AddonUpdateStatus status) =>
        new("Acme.Widgets", "2.0.0", AddonSource.NuGet, status, "2.0.0", null, "https://www.nuget.org/packages/Acme.Widgets/2.0.0", null, now);

    [Fact]
    public void Up_to_date_within_the_window_becomes_recently_updated_and_keeps_the_date()
    {
        var updatedAt = now.AddDays(-3);

        var row = AddonUpdateEvaluator.WithRecentUpdate(Row(AddonUpdateStatus.UpToDate), updatedAt, now, window);

        Assert.Equal(AddonUpdateStatus.RecentlyUpdated, row.Status);
        Assert.Equal(updatedAt, row.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(AddonUpdateStatus.PrereleaseOnly)]
    [InlineData(AddonUpdateStatus.NotOnNuGet)]
    public void Other_non_actionable_statuses_within_the_window_also_show_recently_updated(AddonUpdateStatus status)
    {
        var row = AddonUpdateEvaluator.WithRecentUpdate(Row(status), now.AddDays(-1), now, window);

        Assert.Equal(AddonUpdateStatus.RecentlyUpdated, row.Status);
    }

    [Theory]
    [InlineData(AddonUpdateStatus.UpdateAvailable)]
    [InlineData(AddonUpdateStatus.CheckFailed)]
    [InlineData(AddonUpdateStatus.NotChecked)]
    public void Actionable_or_unknown_statuses_are_never_hidden_by_the_recent_tag(AddonUpdateStatus status)
    {
        var row = AddonUpdateEvaluator.WithRecentUpdate(Row(status), now.AddDays(-1), now, window);

        Assert.Equal(status, row.Status);
        Assert.Equal(now.AddDays(-1), row.UpdatedAtUtc);
    }

    [Fact]
    public void Outside_the_window_the_underlying_status_stays()
    {
        var row = AddonUpdateEvaluator.WithRecentUpdate(Row(AddonUpdateStatus.UpToDate), now.AddDays(-11), now, window);

        Assert.Equal(AddonUpdateStatus.UpToDate, row.Status);
        Assert.Equal(now.AddDays(-11), row.UpdatedAtUtc);
    }

    [Fact]
    public void Exactly_at_the_window_edge_still_counts_as_recent()
    {
        var row = AddonUpdateEvaluator.WithRecentUpdate(Row(AddonUpdateStatus.UpToDate), now - window, now, window);

        Assert.Equal(AddonUpdateStatus.RecentlyUpdated, row.Status);
    }

    [Fact]
    public void No_observation_date_leaves_the_row_untouched()
    {
        var original = Row(AddonUpdateStatus.UpToDate);

        var row = AddonUpdateEvaluator.WithRecentUpdate(original, null, now, window);

        Assert.Equal(original, row);
        Assert.Null(row.UpdatedAtUtc);
    }
}
