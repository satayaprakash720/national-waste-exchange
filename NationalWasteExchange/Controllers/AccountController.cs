using System;
using System.Linq;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;
using System.Data.Entity;
using NationalWasteExchange.Data;
using NationalWasteExchange.Helpers;
using NationalWasteExchange.Models;
using NationalWasteExchange.ViewModels;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;

namespace NationalWasteExchange.Controllers
{
    public class AccountController : Controller
    {
        private ApplicationDbContext db = new ApplicationDbContext();

        // GET: Account/Register
        [HttpGet]
        public ActionResult Register()
        {
            // Opening registration while signed in means "use a new account".
            if (Request.IsAuthenticated || Session["UserId"] != null)
            {
                ResetAuthenticationState(false, false);
            }
            return View();
        }

        // POST: Account/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Register(RegisterViewModel model)
        {
            string role = (model.Role ?? "").Trim();
            if (role != "Producer" && role != "Recycler" && role != "Home")
            {
                ModelState.AddModelError("Role", "Please choose a valid account role.");
            }

            bool isCompany = role == "Producer" || role == "Recycler";
            if (isCompany)
            {
                if (string.IsNullOrWhiteSpace(model.BusinessName))
                    ModelState.AddModelError("BusinessName", "Business Name is required. Enter your registered company name.");
                if (string.IsNullOrWhiteSpace(model.RegistrationNumber))
                    ModelState.AddModelError("RegistrationNumber", "Registration Number is required. Enter the number shown on your company registration.");
            }

            // All accounts need a location (households pin their home address).
            if (string.IsNullOrWhiteSpace(model.Address))
                ModelState.AddModelError("Address", "Address is required. Type your street address, or fill it automatically by clicking the map.");
            if (string.IsNullOrWhiteSpace(model.City))
                ModelState.AddModelError("City", "City is required. Type your city or town, or let the map fill it automatically.");
            if (string.IsNullOrWhiteSpace(model.Region))
                ModelState.AddModelError("Region", "Region is required. Type your state / region, or let the map fill it automatically.");
            if (model.Latitude == 0 || model.Longitude == 0)
            {
                ModelState.AddModelError("Latitude", "Please pin your location on the map. Latitude and Longitude are required.");
            }
            if (!string.IsNullOrWhiteSpace(model.PhoneNumber))
            {
                string digits = new string(model.PhoneNumber.Where(char.IsDigit).ToArray());
                if (digits.Length < 7 || digits.Length > 15)
                {
                    ModelState.AddModelError("PhoneNumber", "Phone number must contain 7 to 15 digits.");
                }
            }
            if (ModelState.IsValid)
            {
                string emailLower = model.Email.ToLower();
                if (db.Users.Any(u => u.Email.ToLower() == emailLower))
                {
                    ModelState.AddModelError("Email", "An account with this email already exists.");
                    return View(model);
                }
                var user = new User
                {
                    PasswordHash = PasswordHasher.HashPassword(model.Password),
                    Email = model.Email,
                    PhoneNumber = model.PhoneNumber,
                    FullName = model.FullName,
                    Role = role,
                    IsActive = true,
                    CreatedDate = DateTime.Now
                };
                db.Users.Add(user);
                db.SaveChanges();

                BusinessProfile profile;
                if (isCompany)
                {
                    profile = new BusinessProfile
                    {
                        UserId = user.UserId,
                        BusinessName = model.BusinessName,
                        RegistrationNumber = model.RegistrationNumber,
                        Address = model.Address,
                        City = model.City,
                        Region = model.Region,
                        Latitude = model.Latitude,
                        Longitude = model.Longitude,
                        CreatedDate = DateTime.Now
                    };
                }
                else
                {
                    // Household waste producer: no company details, but a real pickup location.
                    profile = new BusinessProfile
                    {
                        UserId = user.UserId,
                        BusinessName = "Home Waste - " + (!string.IsNullOrEmpty(model.FullName) ? model.FullName : model.Email),
                        RegistrationNumber = null,
                        Address = model.Address,
                        City = model.City,
                        Region = model.Region,
                        Latitude = model.Latitude,
                        Longitude = model.Longitude,
                        CreatedDate = DateTime.Now
                    };
                }
                db.BusinessProfiles.Add(profile);
                db.SaveChanges();

                // Start a brand-new session for the new account. The user/role
                // values are rebuilt from this auth ticket on the next request.
                ResetAuthenticationState(true, true);
                FormsAuthentication.SetAuthCookie(user.Email, false);
                return RedirectToAction("Index", "Home");
            }
            return View(model);
        }

        // GET: Account/Login
        [HttpGet]
        public ActionResult Login(string returnUrl)
        {
            // Visiting the sign-in page means "use this browser as some account".
            // Retire any existing ticket and per-user session values first, so the
            // form token, the request identity and the next login all line up even
            // when a different person used the browser moments ago.
            if (Request.IsAuthenticated || Session["UserId"] != null)
            {
                ResetAuthenticationState(false, false);
            }

            // Remember where the visitor was heading (e.g. the map) so a successful
            // login can send them back there instead of the default dashboard.
            if (!string.IsNullOrEmpty(returnUrl))
            {
                Session["LoginReturnUrl"] = returnUrl;
            }
            return View();
        }

        // POST: Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(LoginViewModel model)
        {
            string emailLower = model.Email != null ? model.Email.Trim().ToLower() : "";
            if (LoginThrottle.IsLocked(emailLower))
            {
                ModelState.AddModelError("", "Too many failed attempts. Please try again in a few minutes.");
                return View(model);
            }
            if (ModelState.IsValid)
            {
                var user = db.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == emailLower);
                bool isValidPassword = user != null && PasswordHasher.VerifyPassword(model.Password, user.PasswordHash);
                if (user != null && isValidPassword)
                {
                    if (!user.IsActive)
                    {
                        ModelState.AddModelError("", "Your account has been deactivated.");
                        return View(model);
                    }
                    LoginThrottle.Clear(emailLower);
                    // Clearing the session wipes the return URL, so read it first.
                    var returnUrl = Session["LoginReturnUrl"] as string;

                    // Rotate everything: the old session ID, auth ticket and
                    // anti-forgery cookie are all discarded, so this login cannot
                    // inherit state from whoever used the browser before. The new
                    // session's UserId/Role are rebuilt from the ticket below.
                    ResetAuthenticationState(true, true);
                    FormsAuthentication.SetAuthCookie(user.Email, false);

                    // Producers must complete their payment setup before they
                    // can add products. Send them straight to the settings page
                    // with an explanation the first time they sign in.
                    bool isProducer = user.Role != "Admin" && user.Role != "Recycler";
                    if (isProducer && !PaymentSetupHelper.HasValidPaymentSetup(db, user.UserId))
                    {
                        TempData["ErrorMessage"] = PaymentSetupHelper.RequiredMessage;
                        return RedirectToAction("PaymentSettings", "WasteProducer");
                    }

                    // Only honour local return URLs that belong to this account's
                    // area. Without this check a recycler who was bounced to the
                    // login page from a producer page would land back on the
                    // producer dashboard after signing in.
                    if (IsReturnUrlAllowedForRole(returnUrl, user.Role))
                    {
                        return Redirect(returnUrl);
                    }

                    if (user.Role == "Admin") return RedirectToAction("Dashboard", "Admin");
                    if (user.Role == "Recycler") return RedirectToAction("Index", "Recycler");
                    return RedirectToAction("Dashboard", "WasteProducer");
                }
                LoginThrottle.RecordFailure(emailLower);
                ModelState.AddModelError("", "Invalid email or password.");
            }
            return View(model);
        }

        // ---------------------------------------------------------------
        // Password reset removed
        // ---------------------------------------------------------------
        // The self-service "Forgot password" feature was removed at the owner's
        // request. Old reset links now land safely on the sign-in page instead
        // of showing an error.
        [HttpGet]
        public ActionResult ForgotPassword()
        {
            TempData["ErrorMessage"] = "Password reset is not available. Please contact the administrator for help signing in.";
            return RedirectToAction("Login");
        }

        [HttpPost]
        public ActionResult ForgotPassword(string email)
        {
            TempData["ErrorMessage"] = "Password reset is not available. Please contact the administrator for help signing in.";
            return RedirectToAction("Login");
        }

        [HttpGet]
        public ActionResult ResetPassword(string token)
        {
            TempData["ErrorMessage"] = "Password reset is not available. Please contact the administrator for help signing in.";
            return RedirectToAction("Login");
        }

        [HttpPost]
        public ActionResult ResetPassword(ResetPasswordViewModel model)
        {
            TempData["ErrorMessage"] = "Password reset is not available. Please contact the administrator for help signing in.";
            return RedirectToAction("Login");
        }


        [HttpGet]
        public ActionResult Settings()
        {
            return RedirectToAction("Settings", "WasteProducer");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateProfile(SettingsViewModel model)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");
            try
            {
                var user = db.Users.Find(userId.Value);
                if (user != null)
                {
                    string emailLower = model.Email != null ? model.Email.Trim().ToLower() : "";
                    if (!string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase) &&
                        db.Users.Any(u => u.UserId != userId.Value && u.Email != null && u.Email.ToLower() == emailLower))
                    {
                        TempData["ErrorMessage"] = "This email address is already used by another account.";
                        return RedirectToAction("Settings", "WasteProducer");
                    }
                    user.Email = model.Email;
                    user.PhoneNumber = model.PhoneNumber;
                }
                var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);
                if (profile != null)
                {
                    profile.ContactPerson = user != null ? (user.FullName ?? user.Email) : model.Email;
                    db.Entry(profile).State = EntityState.Modified;
                }
                else
                {
                    profile = new BusinessProfile { UserId = userId.Value, ContactPerson = user != null ? (user.FullName ?? user.Email) : model.Email, Address = "N/A", City = "N/A", Region = "N/A" };
                    db.BusinessProfiles.Add(profile);
                }
                db.SaveChanges();
                if (Request.IsAuthenticated)
                {
                    FormsAuthentication.SetAuthCookie(user != null ? user.Email : model.Email, false);
                }
                TempData["SuccessMessage"] = "Profile updated successfully!";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Failed to update profile: " + ex.Message;
            }
            return RedirectToAction("Settings", "WasteProducer");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChangePassword(SettingsViewModel model)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");
            if (string.IsNullOrEmpty(model.CurrentPassword) || string.IsNullOrEmpty(model.NewPassword))
            {
                TempData["ErrorMessage"] = "Please fill in all password fields.";
                return RedirectToAction("Settings", "WasteProducer");
            }
            var user = db.Users.Find(userId.Value);
            if (user != null && PasswordHasher.VerifyPassword(model.CurrentPassword, user.PasswordHash))
            {
                user.PasswordHash = PasswordHasher.HashPassword(model.NewPassword);
                db.Entry(user).State = EntityState.Modified;
                db.SaveChanges();
                TempData["SuccessMessage"] = "Password updated successfully!";
            }
            else
            {
                TempData["ErrorMessage"] = "Current password is incorrect.";
            }
            return RedirectToAction("Settings", "WasteProducer");
        }

        public ActionResult Logout()
        {
            // Retire the ticket, the server-side session and every per-user cookie.
            ResetAuthenticationState(true, true);

            // Also stop the browser from replaying this account's pages from cache
            // (including via the Back button) after the visitor has logged out.
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.Cache.SetRevalidation(HttpCacheRevalidation.None);
            Response.Cache.SetExpires(DateTime.UtcNow.AddDays(-1));

            return RedirectToAction("Index", "Home");
        }

        /// <summary>
        /// A saved return URL may only send the user back to an area that belongs
        /// to their role. Public pages (home, account pages) are always allowed;
        /// the shared Settings page is allowed for every signed-in role because
        /// the view chooses its layout from Session["Role"].
        /// </summary>
        private static bool IsReturnUrlAllowedForRole(string returnUrl, string role)
        {
            // Never honour absolute/off-site URLs or protocol-relative URLs.
            if (string.IsNullOrWhiteSpace(returnUrl)
                || !returnUrl.StartsWith("/")
                || returnUrl.StartsWith("//"))
            {
                return false;
            }

            string path = returnUrl.Split('?')[0];
            if (string.IsNullOrEmpty(role))
            {
                role = string.Empty;
            }

            if (path.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
            }

            if (path.StartsWith("/Recycler", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase);
            }

            if (path.StartsWith("/WasteProducer", StringComparison.OrdinalIgnoreCase))
            {
                // Account settings are shared by all signed-in roles.
                if (path.StartsWith("/WasteProducer/Settings", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                return string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(role, "WasteProducer", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase);
            }

            // Home, marketplace, account entry pages and anything else public.
            return true;
        }

        /// <summary>
        /// Drops the forms ticket and per-user session state. When
        /// <paramref name="clearSessionCookie"/> is true the browser is also told
        /// to forget the session ID, so the next request starts from nothing.
        /// </summary>
        private void ResetAuthenticationState(bool abandonSession, bool clearSessionCookie)
        {
            FormsAuthentication.SignOut();

            if (abandonSession)
            {
                Session.Clear();
                Session.Abandon();
            }
            else
            {
                Session.Clear();
            }

            // The anti-forgery cookie is per-browser, not per-account: remove it
            // so no stale form can submit an old token after the switch.
            ExpireCookie("__RequestVerificationToken");

            if (clearSessionCookie)
            {
                ExpireCookie("ASP.NET_SessionId");
            }

            // Make the rest of this request anonymous even though it still
            // carries the old cookie. This keeps anti-forgery validation and any
            // layout markup consistent with the account that is signing in.
            HttpContext.User = new GenericPrincipal(new GenericIdentity(string.Empty), new string[0]);
        }

        private void ExpireCookie(string name)
        {
            var cookie = new HttpCookie(name, string.Empty);
            cookie.Expires = DateTime.UtcNow.AddYears(-1);
            cookie.Path = "/";
            cookie.HttpOnly = true;
            cookie.Secure = Request.IsSecureConnection;
            Response.Cookies.Add(cookie);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
