using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Admin.Base.UIPages;

using XperienceCommunity.AddonManager.Admin;

[assembly: UIApplication(
    identifier: AddonManagerApplication.Identifier,
    type: typeof(AddonManagerApplication),
    slug: "addon-manager",
    name: "Add-on manager",
    category: BaseApplicationCategories.DEVELOPMENT,
    icon: Icons.SoftwarePackage,
    templateName: TemplateNames.SECTION_LAYOUT)]

[assembly: UIPage(
    parentType: typeof(AddonManagerApplication),
    slug: "list",
    uiPageType: typeof(AddonListingPage),
    name: "Installed add-ons",
    templateName: TemplateNames.LISTING,
    order: UIPageOrder.NoOrder)]

namespace XperienceCommunity.AddonManager.Admin;

/// <summary>
/// Root page of the Add-on manager application (Development category).
/// </summary>
[UIPermission(SystemPermissions.VIEW)]
[UIPermission(SystemPermissions.UPDATE, "Launch agent")]
public class AddonManagerApplication : ApplicationPage
{
    public const string Identifier = "XperienceCommunity.AddonManager";
}
