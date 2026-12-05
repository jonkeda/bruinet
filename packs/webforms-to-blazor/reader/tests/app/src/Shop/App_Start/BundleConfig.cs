using System.Web.Optimization;
using System.Web.UI;

namespace Shop
{
    public class BundleConfig
    {
        public static void RegisterBundles(BundleCollection bundles)
        {
            bundles.Add(new ScriptBundle("~/bundles/app").Include("~/Scripts/app.js", "~/Scripts/lib-*"));
            bundles.Add(new StyleBundle("~/Content/css").Include("~/Content/site.css"));
            ScriptManager.ScriptResourceMapping.AddDefinition("shop", new ScriptResourceDefinition { Path = "~/Scripts/app.js" });
        }
    }
}
