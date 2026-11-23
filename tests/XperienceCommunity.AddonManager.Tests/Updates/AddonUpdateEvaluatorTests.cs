using NuGet.Versioning;

using XperienceCommunity.AddonManager.Installed;
using XperienceCommunity.AddonManager.Updates;

namespace XperienceCommunity.AddonManager.Tests.Updates;

public class AddonUpdateEvaluatorTests
{
    private static readonly DateTimeOffset now = new(2026, 9, 2, 12, 0, 0, TimeSpan.Zero);

    private static InstalledAddon Installed(string version, AddonSource source = AddonSource.NuGet) =>
        new("Acme.Widgets", version, source);

    private static NuGetPackageInfo Package(params (string version, bool listed)[] versions) =>
        new("Acme.Widgets", versions.Select(v => new NuGetVersionEntry(NuGetVersion.Parse(v.version), v.listed, "https://example.invalid/acme", null)).ToList());

    [Fact]
    public void Newest_listed_stable_equal_to_installed_is_up_to_date()
    {
        var row = AddonUpdateEvaluator.Evaluate(Installed("2.1.0"), Package(("2.0.0", true), ("2.1.0", true)), now);

        Assert.Equal(AddonUpdateStatus.UpToDate, row.Status);
        Assert.Equal("2.1.0", row.LatestVersion);
        Assert.Equal(now, row.CheckedAtUtc);
    }

    [Fact]
    public void Newer_listed_stable_is_an_available_update()
    {
        var row = AddonUpdateEvaluator.Evaluate(Installed("1.2.0"), Package(("1.2.0", true), ("2.0.0", true), ("2.1.0", true)), now);

        Assert.Equal(AddonUpdateStatus.UpdateAvailable, row.Status);
        Assert.Equal("2.1.0", row.LatestVersion);
    }

    [Fact]
    public void Unlisted_versions_are_ignored()
    {
        var row = AddonUpdateEvaluator.Evaluate(Installed("2.1.0"), Package(("2.1.0", true), ("2.2.0", false)), now);

        Assert.Equal(AddonUpdateStatus.UpToDate, row.Status);
    }

    [Fact]
    public void Newer_prerelease_over_a_stable_install_is_prerelease_only()
    {
        var row = AddonUpdateEvaluator.Evaluate(Installed("2.1.0"), Package(("2.1.0", true), ("3.0.0-beta.1", true)), now);

        Assert.Equal(AddonUpdateStatus.PrereleaseOnly, row.Status);
        Assert.Equal("3.0.0-beta.1", row.LatestVersion);
    }

    [Fact]
    public void Prerelease_install_takes_newer_prereleases_as_updates()
    {
        var row = AddonUpdateEvaluator.Evaluate(Installed("1.0.0-prerelease-1"), Package(("1.0.0-prerelease-1", true), ("1.0.0-prerelease-2", true)), now);

        Assert.Equal(AddonUpdateStatus.UpdateAvailable, row.Status);
        Assert.Equal("1.0.0-prerelease-2", row.LatestVersion);
    }

    [Fact]
    public void Missing_package_is_not_on_nuget_and_keeps_the_installed_version()
    {
        var row = AddonUpdateEvaluator.Evaluate(Installed("1.1.0", AddonSource.Vendored), null, now);

        Assert.Equal(AddonUpdateStatus.NotOnNuGet, row.Status);
        Assert.Null(row.LatestVersion);
        Assert.Equal(AddonSource.Vendored, row.Source);
        Assert.Equal("https://www.nuget.org/packages/Acme.Widgets", row.ReadMoreUrl);
    }

    [Fact]
    public void Read_more_prefers_the_latest_entry_project_url_and_falls_back_to_the_nuget_page()
    {
        var withUrl = AddonUpdateEvaluator.Evaluate(Installed("1.0.0"), Package(("1.0.0", true), ("2.0.0", true)), now);
        Assert.Equal("https://example.invalid/acme", withUrl.ProjectUrl);
        Assert.Equal("https://example.invalid/acme", withUrl.ReadMoreUrl);

        var noUrl = AddonUpdateEvaluator.Evaluate(
            Installed("1.0.0"),
            new NuGetPackageInfo("Acme.Widgets", new[] { new NuGetVersionEntry(NuGetVersion.Parse("2.0.0"), true, null, null) }),
            now);
        Assert.Null(noUrl.ProjectUrl);
        Assert.Equal("https://www.nuget.org/packages/Acme.Widgets/2.0.0", noUrl.ReadMoreUrl);
    }

    [Fact]
    public void Unparseable_installed_version_is_a_failed_check()
    {
        var row = AddonUpdateEvaluator.Evaluate(Installed("not-a-version"), Package(("1.0.0", true)), now);

        Assert.Equal(AddonUpdateStatus.CheckFailed, row.Status);
        Assert.Contains("not-a-version", row.Error);
    }

    [Fact]
    public void Failed_and_not_checked_rows_carry_the_installed_facts()
    {
        var failed = AddonUpdateEvaluator.Failed(Installed("1.0.0"), "boom", now);
        Assert.Equal(AddonUpdateStatus.CheckFailed, failed.Status);
        Assert.Equal("boom", failed.Error);
        Assert.Equal("1.0.0", failed.InstalledVersion);

        var notChecked = AddonUpdateEvaluator.NotChecked(Installed("1.0.0"));
        Assert.Equal(AddonUpdateStatus.NotChecked, notChecked.Status);
        Assert.Null(notChecked.CheckedAtUtc);
        Assert.Equal("https://www.nuget.org/packages/Acme.Widgets", notChecked.ReadMoreUrl);
    }
}
