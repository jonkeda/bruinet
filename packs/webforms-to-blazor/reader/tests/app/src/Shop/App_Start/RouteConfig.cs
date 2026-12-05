using System.Web.Routing;

namespace Shop
{
    public static class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.MapPageRoute("OrderListRoute", "Orders", "~/Orders/List.aspx");
            routes.MapPageRoute("EditOrderRoute", "Orders/Edit/{id}", "~/Orders/Edit.aspx");
            routes.MapRoute("Api", "api/{controller}");
        }
    }
}
