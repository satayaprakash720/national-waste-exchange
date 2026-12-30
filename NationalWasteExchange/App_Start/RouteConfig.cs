using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace NationalWasteExchange
{
    public class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            // Generate the public home page as /Home/Index instead of the bare "/".
            // Browsers may still hold a cached 301 for "/" from the earlier
            // HTTPS-forcing deployment, which would send visitors to a broken
            // https:// address. An explicit path avoids that stale cache entry.
            routes.MapRoute(
                name: "HomeExplicit",
                url: "Home/Index",
                defaults: new { controller = "Home", action = "Index" }
            );

            routes.MapRoute(
                name: "Default",
                url: "{controller}/{action}/{id}",
                defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional }
            );
        }
    }
}