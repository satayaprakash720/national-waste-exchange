using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;
using System.Web.Routing;
using System.Web.Security;
using System.Web.SessionState;
using NationalWasteExchange.Data;
using NationalWasteExchange.Filters;
using NationalWasteExchange.Helpers;
using NationalWasteExchange.Migrations;

namespace NationalWasteExchange
{
    public class MvcApplication : System.Web.HttpApplication
    {
        // HTTPS port used in development (matches the IIS Express dev HTTPS binding).
        private const int HttpsPort = 44399;

        protected void Application_Start()
        {
            // Point |DataDirectory| at a folder outside the web root so the
            // ASP.NET pre-compiler never copies the in-use .mdf/.ldf during a
            // build (which locked the file and broke compilation).
            // On shared hosting the parent folder is often read-only. In that
            // case fall back to App_Data instead of failing application start.
            string dataDirectory;
            try
            {
                dataDirectory = Path.GetFullPath(Path.Combine(Server.MapPath("~"), "..", "NationalWasteExchangeDbData"));
                if (!Directory.Exists(dataDirectory))
                {
                    Directory.CreateDirectory(dataDirectory);
                }
            }
            catch (Exception)
            {
                dataDirectory = Server.MapPath("~/App_Data");
            }
            AppDomain.CurrentDomain.SetData("DataDirectory", dataDirectory);

            // Stop binding anti-forgery tokens to the logged-in user's identity.
            // Without this, a visitor who is already authenticated (e.g. holding a
            // stale auth cookie from a previous login) cannot submit the login form -
            // the token issued for the anonymous user fails validation against the
            // now-authenticated request, and login appears broken. See App_Data/Errors.
            AntiForgeryConfig.SuppressIdentityHeuristicChecks = true;

            // Authenticated pages must never be replayed from the browser cache:
            // after a logout + sign-in on the same browser the next user must see
            // their own data, not the previous account's cached dashboard.
            GlobalFilters.Filters.Add(new NoCacheAttribute());

            // A form left open while another account signs in produces an expired
            // anti-forgery token. Treat that as a routine re-login, never HTTP 500.
            GlobalFilters.Filters.Add(new HandleAntiForgeryErrorAttribute());

            // The database is kept up to date by the explicit migrations (for the
            // original schema) plus SchemaUpgrader (for the platform features).
            // Disable the automatic initializer/model-compatibility check: because
            // the model now includes entities/columns added by SchemaUpgrader, EF
            // would otherwise throw "the model backing the context has changed"
            // (or AutomaticMigrationsDisabledException) on every request.
            // SchemaUpgrader calls Database.CreateIfNotExists() itself, so a brand
            // new database is still created from the model.
            Database.SetInitializer<ApplicationDbContext>(null);

            // Add the newer platform tables/columns (notifications, messaging,
            // favorites, verification, order timeline) to existing databases.
            using (var upgradeDb = new ApplicationDbContext())
            {
                SchemaUpgrader.Upgrade(upgradeDb);
            }

            AreaRegistration.RegisterAllAreas();
            RouteConfig.RegisterRoutes(RouteTable.Routes);
        }

        // Force HTTPS only when the ForceHttps app setting is true. It stays off
        // by default so the site works on hosts where the certificate is not
        // installed yet (for example MonsterASP Free while Let's Encrypt is pending).
        protected void Application_BeginRequest(object sender, EventArgs e)
        {
            var app = sender as HttpApplication;
            if (app == null || app.Request == null)
            {
                return;
            }

            bool forceHttps = string.Equals(
                ConfigurationManager.AppSettings["ForceHttps"],
                "true",
                StringComparison.OrdinalIgnoreCase);

            // A reverse proxy may terminate TLS and forward plain HTTP to IIS.
            // Trust its X-Forwarded-Proto header so ForceHttps cannot create a loop.
            string forwardedProto = app.Request.Headers["X-Forwarded-Proto"];
            bool isHttps = app.Request.IsSecureConnection
                || (!string.IsNullOrEmpty(forwardedProto)
                    && forwardedProto.Split(',')[0].Trim()
                        .Equals("https", StringComparison.OrdinalIgnoreCase));

            if (forceHttps && !isHttps)
            {
                // Redirect to HTTPS, preserving the hostname and the HTTPS port
                // (standard 443 on a real host; the dev SSL port locally). The
                // original HTTP port is never reused (http://host:80 would produce a
                // broken https://host:80/... redirect), so non-local requests land on 443.
                var builder = new UriBuilder(app.Request.Url)
                {
                    Scheme = Uri.UriSchemeHttps,
                    Port = app.Request.IsLocal ? HttpsPort : 443
                };
                var url = builder.Uri.AbsoluteUri;

                // 301 + Location header, then finish the request inline. CompleteRequest()
                // avoids Response.End()'s ThreadAbortException firing Application_Error on
                // every plain-HTTP request, and cleanly stops the rest of this handler.
                app.Response.StatusCode = 301;
                app.Response.RedirectLocation = url;
                ((HttpApplication)app).CompleteRequest();
                return;
            }

            // Language switcher: honour "?lang=" then persist/apply the cookie so the
            // choice survives navigation and page refreshes.
            Localization.ApplyFromRequest(app.Request, app.Response);
        }

        // Signing in always replaces whoever is using this browser. Drop the old
        // ticket before anti-forgery validation and the login action run, so a
        // login form that was rendered for a previous user still completes and
        // the new account never inherits the old request identity.
        protected void Application_PostAuthenticateRequest(object sender, EventArgs e)
        {
            var app = sender as HttpApplication;
            if (app == null || app.Context == null || app.Context.Request == null)
            {
                return;
            }

            if (!app.Context.Request.IsAuthenticated)
            {
                return;
            }

            if (!IsAccountEntryPost(app.Context.Request))
            {
                return;
            }

            FormsAuthentication.SignOut();
            app.Context.User = new GenericPrincipal(new GenericIdentity(string.Empty), new string[0]);
        }

        private static bool IsAccountEntryPost(HttpRequest request)
        {
            if (request == null || !string.Equals(request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string path = (request.AppRelativeCurrentExecutionFilePath ?? string.Empty).TrimEnd('/');
            if (string.Equals(path, "~/Account/Login", StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, "~/Account/Register", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Routing runs after this event, so fall back to the raw URL.
            string absolutePath = (request.Path ?? string.Empty).TrimEnd('/');
            return string.Equals(absolutePath, "/Account/Login", StringComparison.OrdinalIgnoreCase)
                || string.Equals(absolutePath, "/Account/Register", StringComparison.OrdinalIgnoreCase);
        }

        // The authentication ticket and the session can be lost independently
        // (app-pool recycle, session timeout, browser restart). Whenever a request
        // is authenticated but its session has no user, rebuild the session from
        // the account named by the ticket. This keeps every dashboard showing the
        // correct user's data instead of redirecting or erroring.
        protected void Application_PostAcquireRequestState(object sender, EventArgs e)
        {
            var app = sender as HttpApplication;
            if (app == null || app.Context == null || app.Context.Request == null)
            {
                return;
            }

            if (!app.Context.Request.IsAuthenticated)
            {
                return;
            }

            HttpSessionState session;
            try
            {
                session = app.Context.Session;
            }
            catch
            {
                // Session state is not available for every handler (for example
                // static files); nothing to repair in that case.
                return;
            }

            if (session == null || session["UserId"] != null)
            {
                return;
            }

            string email = app.Context.User != null && app.Context.User.Identity != null
                ? app.Context.User.Identity.Name
                : null;
            if (string.IsNullOrWhiteSpace(email))
            {
                return;
            }

            try
            {
                string emailLower = email.Trim().ToLower();
                using (var db = new ApplicationDbContext())
                {
                    var user = db.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == emailLower);
                    if (user == null || !user.IsActive)
                    {
                        // The ticket points at an account that no longer exists or
                        // was deactivated: retire it and start clean.
                        FormsAuthentication.SignOut();
                        session.Clear();
                        return;
                    }

                    session["UserId"] = user.UserId;
                    session["Role"] = user.Role;
                }
            }
            catch
            {
                // Session repair must never break the request. Controllers still
                // have their normal "no session user" fallbacks.
            }
        }

        // Log unhandled exceptions to ~/App_Data/Errors without disrupting the
        // friendly error page configured through customErrors.
        protected void Application_Error(object sender, EventArgs e)
        {
            Exception exception = Server.GetLastError();
            if (exception == null)
            {
                return;
            }

            // Safety net: an expired anti-forgery token (a form left open while
            // another account signed in) must never surface as HTTP 500. The MVC
            // exception filter normally handles it; this covers every other path.
            if (exception is HttpAntiForgeryException)
            {
                try
                {
                    Server.ClearError();
                    Response.Clear();

                    var stale = new HttpCookie("__RequestVerificationToken", string.Empty);
                    stale.Expires = DateTime.UtcNow.AddYears(-1);
                    stale.Path = "/";
                    Response.Cookies.Add(stale);

                    // Signed-in visitors keep their session and go back to the page
                    // they came from; anonymous visitors go to a clean sign-in page.
                    string target = Request != null && Request.IsAuthenticated
                        ? "~/"
                        : "~/Account/Login";
                    if (Request != null && Request.Url != null && Request.UrlReferrer != null
                        && string.Equals(Request.UrlReferrer.Host, Request.Url.Host, StringComparison.OrdinalIgnoreCase))
                    {
                        target = Request.UrlReferrer.PathAndQuery;
                    }

                    Response.TrySkipIisCustomErrors = true;
                    Response.StatusCode = 302;
                    Response.RedirectLocation = VirtualPathUtility.ToAbsolute(target);
                    ((HttpApplication)sender).CompleteRequest();
                    return;
                }
                catch
                {
                    // Fall through to the normal logging and friendly error page.
                }
            }

            try
            {
                var httpEx = exception as HttpException;

                // Expected "noise" that must not pollute the log folder:
                //  - Response.End() / thread aborts (incl. client disconnects)
                //  - client errors handled by the customErrors page (404 "controller not
                //    found" probes like /.well-known/*, missing routes, etc.)
                if (exception is ThreadAbortException)
                {
                    return;
                }
                if (httpEx != null)
                {
                    int code = httpEx.GetHttpCode();
                    if (code >= 400 && code < 500)
                    {
                        return;
                    }
                }

                string logDir = Server.MapPath("~/App_Data/Errors");
                if (!Directory.Exists(logDir))
                {
                    Directory.CreateDirectory(logDir);
                }

                string file = Path.Combine(logDir, "error_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".log");

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("Url: " + (Request != null ? Request.RawUrl : "(none)"));
                sb.AppendLine("User: " + (User != null && User.Identity != null && User.Identity.IsAuthenticated ? User.Identity.Name : "anonymous"));
                sb.AppendLine("Exception:");
                sb.AppendLine(exception.ToString());
                File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
                // Logging must never turn into a secondary failure.
            }
        }

        // Apply a base line of security headers to every response.
        protected void Application_PreSendRequestHeaders(object sender, EventArgs e)
        {
            var app = sender as HttpApplication;
            if (app == null || app.Response == null || app.Response.Headers == null)
            {
                return;
            }

            System.Collections.Specialized.NameValueCollection headers = app.Response.Headers;
            TryAddHeader(headers, "X-Content-Type-Options", "nosniff");
            TryAddHeader(headers, "X-Frame-Options", "SAMEORIGIN");
            TryAddHeader(headers, "Referrer-Policy", "strict-origin-when-cross-origin");
            TryAddHeader(headers, "X-Permitted-Cross-Domain-Policies", "none");
        }

        private static void TryAddHeader(System.Collections.Specialized.NameValueCollection headers, string name, string value)
        {
            if (headers[name] == null)
            {
                headers[name] = value;
            }
        }
    }
}