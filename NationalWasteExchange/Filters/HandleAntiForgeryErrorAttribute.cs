using System;
using System.Web;
using System.Web.Mvc;

namespace NationalWasteExchange.Filters
{
    /// <summary>
    /// Converts an expired or mismatched anti-forgery token into a normal
    /// re-login instead of an unhandled exception (HTTP 500).
    ///
    /// This is the common "second user on the same browser" case: a login or
    /// dashboard form was rendered for one account, the browser signed in as
    /// somebody else, and the old hidden token no longer matches.
    /// </summary>
    public sealed class HandleAntiForgeryErrorAttribute : FilterAttribute, IExceptionFilter
    {
        public void OnException(ExceptionContext filterContext)
        {
            if (filterContext == null || filterContext.Exception == null || filterContext.ExceptionHandled)
            {
                return;
            }

            if (!IsAntiForgeryException(filterContext.Exception))
            {
                return;
            }

            filterContext.ExceptionHandled = true;

            HttpContextBase http = filterContext.HttpContext;

            // Drop the stale token cookie; the next rendered form gets a fresh one.
            var staleToken = new HttpCookie("__RequestVerificationToken", string.Empty);
            staleToken.Expires = DateTime.UtcNow.AddYears(-1);
            staleToken.Path = "/";
            http.Response.Cookies.Add(staleToken);

            string controller = Convert.ToString(filterContext.RouteData.Values["controller"]);
            string action = Convert.ToString(filterContext.RouteData.Values["action"]);
            bool isAccountForm = string.Equals(controller, "Account", StringComparison.OrdinalIgnoreCase)
                && (string.Equals(action, "Login", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(action, "Register", StringComparison.OrdinalIgnoreCase));

            // An expired form token must never end a signed-in session. Visitors
            // who are still authenticated simply go back to the page they were on
            // and get a fresh token; only anonymous visitors (or a stale login /
            // register form) are sent to the sign-in page. No "session ended"
            // notice is shown, because their session has not ended.
            bool isAuthenticated = http.Request != null && http.Request.IsAuthenticated;

            string target = (isAccountForm || !isAuthenticated)
                ? "~/Account/Login"
                : GetLocalReferrer(http.Request);

            filterContext.Result = new RedirectResult(target, false);
        }

        private static string GetLocalReferrer(HttpRequestBase request)
        {
            Uri referrer = request != null ? request.UrlReferrer : null;
            Uri current = request != null ? request.Url : null;

            if (referrer != null && current != null
                && string.Equals(referrer.Host, current.Host, StringComparison.OrdinalIgnoreCase)
                && referrer.Port == current.Port)
            {
                return referrer.PathAndQuery;
            }

            return "~/";
        }

        private static bool IsAntiForgeryException(Exception exception)
        {
            for (Exception current = exception; current != null; current = current.InnerException)
            {
                if (current is HttpAntiForgeryException)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
