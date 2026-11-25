namespace PortableKiosk.Web;

public static class LegacyLinks
{
    public static void MapLegacyLinks(this WebApplication app)
    {
        Map("/Default.aspx", "/");
        Map("/UI/Account/AdminLogin.aspx", "/Account/Login");
        Map("/UI/Account/SignOut.aspx", "/Account/Login");
        Map("/UI/POS/Index.aspx", "/Pos/Index");
        Map("/UI/Kitchen/Board.aspx", "/Kitchen/Board");
        Map("/UI/OrderStatus.aspx", "/Status/Index");
        Map("/UI/Admin/AnalyticsDetails.ashx", "/Admin/AnalyticsDetails");
        foreach (string action in new[] { "Menu", "Cart", "OrderType", "Payment", "OnlinePayment", "Fulfillment", "TableNumber", "Complete" })
        {
            Map($"/UI/User/{action}.aspx", $"/Kiosk/{action}");
            Map($"/UI/User/{action}", $"/Kiosk/{action}");
        }
        foreach (string action in new[] { "Analytics", "CatalogConfig", "Orders", "Products", "Settings", "StaffAccounts", "WebsiteQr" })
            Map($"/UI/Admin/{action}.aspx", $"/Admin/{action}");

        void Map(string legacy, string route) =>
            app.MapGet(legacy, (HttpRequest request) =>
                Results.LocalRedirect(request.PathBase + route + request.QueryString));
    }
}
