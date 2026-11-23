using Kentico.Xperience.Admin.Base;

using XperienceCommunity.AddonManager.Admin;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Admin;

public sealed class AddonListingPageStatusTests
{
    public static TheoryData<AddonUpdateStatus> AllStatuses
    {
        get
        {
            var data = new TheoryData<AddonUpdateStatus>();
            foreach (var status in Enum.GetValues<AddonUpdateStatus>())
            {
                data.Add(status);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void Every_status_renders_a_label_and_a_tag_colour_without_throwing(AddonUpdateStatus status)
    {
        string label = AddonListingPage.StatusLabel(status);
        var color = AddonListingPage.StatusColor(status);

        Assert.False(string.IsNullOrWhiteSpace(label));
        Assert.True(Enum.IsDefined(color));
    }

    [Theory]
    [InlineData(AddonUpdateStatus.UpToDate, Color.BackgroundTagGrey)]
    [InlineData(AddonUpdateStatus.NotChecked, Color.BackgroundTagGrey)]
    [InlineData(AddonUpdateStatus.UpdateAvailable, Color.BackgroundTagKenticoOrange)]
    [InlineData(AddonUpdateStatus.RecentlyUpdated, Color.BackgroundTagNeonGreen)]
    [InlineData(AddonUpdateStatus.CheckFailed, Color.BackgroundTagRose)]
    public void Known_statuses_map_to_the_expected_tag_colour(AddonUpdateStatus status, Color expected) =>
        Assert.Equal(expected, AddonListingPage.StatusColor(status));
}
