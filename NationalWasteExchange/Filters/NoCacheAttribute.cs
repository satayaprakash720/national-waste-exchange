using System;
using System.Web;
using System.Web.Mvc;

namespace NationalWasteExchange.Filters
{
    /// <summary>
    /// Marks every MVC response as non-cacheable.
    /// Authenticated pages (dashboards, listings, order screens) must not be
    /// stored by the browser or a proxy, otherwise signing out and signing in
    /// as a different user on the same browser can replay the previous user's
    /// page, including through the Back button.
    /// </summary>
    public sealed class NoCacheAttribute : ActionFilterAttribute
    {
        public override void OnResultExecuting(ResultExecutingContext filterContext)
        {
            if (filterContext != null && filterContext.HttpContext != null)
            {
                HttpResponseBase response = filterContext.HttpContext.Response;
                response.Cache.SetCacheability(HttpCacheability.NoCache);
                response.Cache.SetNoStore();
                response.Cache.SetRevalidation(HttpCacheRevalidation.None);
                response.Cache.SetExpires(DateTime.UtcNow.AddDays(-1));
            }

            base.OnResultExecuting(filterContext);
        }
    }
}
