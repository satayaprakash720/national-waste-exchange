using System.Linq;
using System;
using System.Collections.Generic;
using System.Web;
using System.Web.Mvc;
using System.Data.Entity;
using NationalWasteExchange.Data;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
using NationalWasteExchange.Helpers;
using NationalWasteExchange.Models;
using NationalWasteExchange.ViewModels;

namespace NationalWasteExchange.Controllers
{
    public class AdminController : Controller
    {
        private bool IsAdmin()
        {
            return Session["UserId"] != null
                && string.Equals(Session["Role"] as string, "Admin", StringComparison.OrdinalIgnoreCase);
        }
        private ApplicationDbContext db = new ApplicationDbContext();

        // Company Verification is hidden for now per request. The page, views and
        // data tables are all kept intact; flip this to true to show it again
        // (the sidebar link is commented out in _DashboardSidebar.cshtml).
        private static readonly bool CompanyVerificationEnabled = false;

        // GET: Admin/Dashboard
        public ActionResult Dashboard()
        {
            var model = new AdminDashboardViewModel
            {
                TotalUsers = db.Users.Count(u => u.Role != "Admin"),
                TotalWasteProducers = db.Users.Count(u => u.Role == "Producer" || u.Role == "WasteProducer"),
                TotalRecyclers = db.Users.Count(u => u.Role == "Recycler"),
                TotalHomeWasteProducers = db.Users.Count(u => u.Role == "Home"),
                TotalListings = db.WasteListings.Count(),
                PendingOrders = db.Orders.Count(o => o.Status == "Pending"),
                OrdersInEscrow = db.Orders.Count(o => o.PaymentStatus == "Paid"),
                RecentUsers = db.Users
                    .Where(u => u.Role != "Admin")
                    .OrderByDescending(u => u.CreatedDate)
                    .ThenByDescending(u => u.UserId)
                    .Take(5)
                    .ToList(),
                RecentListings = db.WasteListings
                    .OrderByDescending(l => l.CreatedAt)
                    .ThenByDescending(l => l.Id)
                    .Take(5)
                    .ToList()
            };

            return View(model);
        }

       // public ActionResult ContactMessages()
       // {
          //  var messages = db.ContactMessages.OrderByDescending(m => m.Id).ToList();
           // return View(messages);
       // }
        public ActionResult ContactMessages()
    {
        // Database á€‘á€² á€›á€±á€¬á€€á€ºá€”á€±á€žá€Šá€·á€º message á€™á€»á€¬á€¸á€€á€­á€¯ á€”á€±á€¬á€€á€ºá€†á€¯á€¶á€¸á€•á€­á€¯á€‘á€¬á€¸á€žá€Šá€ºá€™á€»á€¬á€¸ á€¡á€•á€±á€«á€ºá€‘á€¬á€¸á á€†á€½á€²á€‘á€¯á€á€ºá€á€¼á€„á€ºá€¸
       var messages = db.ContactMessages
                         .OrderByDescending(m => m.CreatedAt)
                        .ToList();

        // ContactMessage keeps only the latest reply. Load the full support
        // conversation for each inquiry so the admin sees every message, not
        // just the most recent one.
        var admin = db.Users
            .Where(u => u.Role == "Admin" && u.IsActive)
            .OrderBy(u => u.UserId)
            .FirstOrDefault();
        int adminId = admin != null ? admin.UserId : 0;

        var conversations = new Dictionary<int, List<Message>>();
        if (adminId > 0)
        {
            foreach (var m in messages)
            {
                if (!m.UserId.HasValue) continue;

                string expected = "Support: " + (string.IsNullOrWhiteSpace(m.Subject)
                    ? "Your message"
                    : m.Subject.Trim());
                if (expected.Length > 200) expected = expected.Substring(0, 200);

                var thread = db.MessageThreads.FirstOrDefault(t => t.Subject == expected
                    && ((t.ProducerUserId == adminId && t.RecyclerUserId == m.UserId.Value)
                     || (t.ProducerUserId == m.UserId.Value && t.RecyclerUserId == adminId)));
                if (thread == null) continue;

                conversations[m.Id] = db.Messages
                    .Where(x => x.ThreadId == thread.Id)
                    .OrderBy(x => x.CreatedAt)
                    .ThenBy(x => x.Id)
                    .ToList();
            }
        }

        ViewBag.ContactConversations = conversations;
        ViewBag.AdminUserId = adminId;

        return View(messages);
        }

        // POST: Admin/MarkAsRead
        // Marks a single contact message as read.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult MarkAsRead(int id)
        {
            var message = db.ContactMessages.Find(id);
            if (message != null && !message.IsRead)
            {
                message.IsRead = true;
                db.Entry(message).Property(m => m.IsRead).IsModified = true;
                db.SaveChanges();
            }
            return RedirectToAction("ContactMessages");
        }

        // POST: Admin/MarkAllRead
        // Marks all contact messages as read.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult MarkAllRead()
        {
            var unread = db.ContactMessages.Where(m => !m.IsRead).ToList();
            if (unread.Any())
            {
                foreach (var m in unread)
                {
                    m.IsRead = true;
                    db.Entry(m).Property(x => x.IsRead).IsModified = true;
                }
                db.SaveChanges();
            }
            return RedirectToAction("ContactMessages");
        }
      

        // POST: Admin/ReplyContactMessage
        // Saves the admin's reply, emails the sender, and (when the sender's email
        // belongs to a registered user) delivers the reply as an in-app message.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ReplyContactMessage(int id, string reply)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Login", "Account");
            }

            var message = db.ContactMessages.Find(id);
            if (message == null)
            {
                TempData["ErrorMessage"] = "That message no longer exists.";
                return RedirectToAction("ContactMessages");
            }

            if (string.IsNullOrWhiteSpace(reply))
            {
                TempData["ErrorMessage"] = "Please type a reply before sending.";
                return RedirectToAction("ContactMessages");
            }

            reply = reply.Trim();
            int adminId = 0;
            if (Session["UserId"] != null)
            {
                int.TryParse(Session["UserId"].ToString(), out adminId);
            }

            message.Reply = reply;
            message.RepliedAt = DateTime.Now;
            message.RepliedByUserId = adminId > 0 ? (int?)adminId : null;
            message.IsRead = true;
            db.SaveChanges();

            string email = (message.Email ?? string.Empty).Trim();
            string subject = "Re: " + (string.IsNullOrWhiteSpace(message.Subject)
                ? "Your message to National Waste Exchange"
                : message.Subject.Trim());

            // Prefer the account linked when the message was submitted, then fall
            // back to matching the typed email for older/legacy rows.
            User relatedUser = null;
            if (message.UserId.HasValue)
            {
                relatedUser = db.Users.FirstOrDefault(u => u.UserId == message.UserId.Value);
            }
            if (relatedUser == null && email.IndexOf('@') > 0)
            {
                relatedUser = db.Users.FirstOrDefault(u => u.Email != null
                                                        && u.Email.ToLower() == email.ToLower());
            }

            // The field accepts an email or a phone number. When no usable email
            // was typed, send to the related account's address instead.
            string mailTo = email;
            if ((mailTo.Length == 0 || mailTo.IndexOf('@') < 0)
                && relatedUser != null
                && !string.IsNullOrWhiteSpace(relatedUser.Email))
            {
                mailTo = relatedUser.Email.Trim();
            }

            string error = null;
            bool mailed = false;
            if (mailTo.IndexOf('@') > 0)
            {
                mailed = MailHelper.Send(mailTo, subject, BuildReplyEmail(message, reply), out error);
            }
            else
            {
                error = "No email address available.";
            }

            bool deliveredInApp = false;
            if (relatedUser != null && adminId > 0
                && !string.Equals(relatedUser.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    deliveredInApp = DeliverReplyAsMessage(relatedUser, adminId, message, reply);
                }
                catch
                {
                    // The saved reply and email must not fail because the optional
                    // in-app copy could not be created.
                }
            }

            if (mailed && deliveredInApp)
            {
                TempData["SuccessMessage"] = "Reply sent to " + mailTo + " and delivered to the user's Messages inbox.";
            }
            else if (mailed)
            {
                TempData["SuccessMessage"] = "Reply sent to " + mailTo + ".";
            }
            else
            {
                TempData["ErrorMessage"] = "Reply was saved, but the email could not be sent"
                    + (string.IsNullOrEmpty(error) ? "." : ": " + error);
            }

            return RedirectToAction("ContactMessages");
        }

        private static string BuildReplyEmail(ContactMessage message, string reply)
        {
            string safeReply = HttpUtility.HtmlEncode(reply).Replace("\r\n", "<br/>").Replace("\n", "<br/>");
            string safeOriginal = HttpUtility.HtmlEncode(message.Message ?? "").Replace("\r\n", "<br/>").Replace("\n", "<br/>");
            string safeName = HttpUtility.HtmlEncode(string.IsNullOrWhiteSpace(message.Name) ? "there" : message.Name);

            return "<p>Hello " + safeName + ",</p>"
                 + "<p>" + safeReply + "</p>"
                 + "<hr style=\"border:none;border-top:1px solid #ddd;margin:18px 0;\" />"
                 + "<p style=\"color:#6b7772;font-size:13px;\"><strong>Your original message:</strong><br/>"
                 + safeOriginal + "</p>"
                 + "<p style=\"color:#6b7772;font-size:13px;\">National Waste Exchange Support</p>";
        }

        /// <summary>
        /// Delivers the reply into the user's Messages inbox. The admin becomes the
        /// other participant of a "Support: ..." thread, so the user can read and
        /// answer it from their normal Messages page.
        /// </summary>
        private bool DeliverReplyAsMessage(User user, int adminId, ContactMessage contact, string reply)
        {
            string threadSubject = SupportThreadHelper.BuildSubject(contact.Subject);
            var thread = SupportThreadHelper.EnsureThread(db, user, adminId, contact.Subject);
            if (thread == null)
            {
                return false;
            }

            // Keep the user's original inquiry as the first message of the
            // conversation. Without it the thread only shows the admin's reply,
            // so the user cannot see what they originally sent.
            string original = (contact.Message ?? string.Empty).Trim();
            if (original.Length > 0)
            {
                bool alreadyThere = db.Messages.Any(m => m.ThreadId == thread.Id
                                                      && m.SenderUserId == user.UserId
                                                      && m.Body == original);
                if (!alreadyThere)
                {
                    db.Messages.Add(new Message
                    {
                        ThreadId = thread.Id,
                        SenderUserId = user.UserId,
                        Body = original,
                        IsRead = true,
                        CreatedAt = contact.CreatedAt
                    });
                    db.SaveChanges();
                }
            }

            db.Messages.Add(new Message
            {
                ThreadId = thread.Id,
                SenderUserId = adminId,
                Body = reply,
                IsRead = false,
                CreatedAt = DateTime.Now
            });
            thread.LastMessageAt = DateTime.Now;
            db.SaveChanges();

            NotificationHelper.Notify(db, user.UserId, "Message",
                "Reply from support",
                "National Waste Exchange replied to \"" + threadSubject + "\".",
                "/Messages/Thread/" + thread.Id);

            return true;
        }

        // 1. ADD THIS: Default route that points to Dashboard
        public ActionResult Index()
        {
            return RedirectToAction("Dashboard");
        }

        // 2. ADD THIS: Route for "Users & Roles" link
       // GET: Admin/Users
public ActionResult Users()
{
    var users = db.Users.OrderByDescending(u => u.UserId).ToList();

    // Real per-user product counts from the database.
    // Producers are counted by their waste listings; recyclers by the orders they placed.
    var listingCounts = db.WasteListings
        .GroupBy(l => l.UserId)
        .ToDictionary(g => g.Key, g => g.Count());
    var orderCounts = db.Orders
        .GroupBy(o => o.UserId)
        .ToDictionary(g => g.Key, g => g.Count());
    var productCounts = new Dictionary<int, int>();
    foreach (var user in users)
    {
        int listings = listingCounts.ContainsKey(user.UserId) ? listingCounts[user.UserId] : 0;
        int orders = orderCounts.ContainsKey(user.UserId) ? orderCounts[user.UserId] : 0;
        productCounts[user.UserId] = listings + orders;
    }
    ViewBag.ProductCounts = productCounts;

    // Business profiles (company name + registration number) keyed by user id.
    var businessProfiles = db.BusinessProfiles
        .ToDictionary(p => p.UserId, p => p);
    ViewBag.BusinessProfiles = businessProfiles;

    return View(users);
}

// POST: Admin/ChangeRole
[HttpPost]
[ValidateAntiForgeryToken]
public ActionResult ChangeRole(int userId, string newRole)
{
    var allowedRoles = new[] { "Producer", "Recycler", "Home" };
    var user = db.Users.Find(userId);
    if (user != null && allowedRoles.Contains(newRole))
    {
        user.Role = newRole;
        db.SaveChanges();
        TempData["SuccessMessage"] = string.Format("Role for {0} updated to {1}.", (user.FullName ?? user.Email ?? "User"), newRole);
    }
    return RedirectToAction("Users");
}

        // =====================================================================
        // Company verification (DICA registration review)
        // =====================================================================

        private static bool HasRegistration(string registration)
        {
            if (string.IsNullOrWhiteSpace(registration)) return false;
            string value = registration.Trim();
            if (string.Equals(value, "N/A", StringComparison.OrdinalIgnoreCase) || value == "-") return false;
            return value.Length >= 4 && value.Any(char.IsDigit);
        }

        private static bool ContainsText(string haystack, string needle)
        {
            return !string.IsNullOrEmpty(haystack)
                && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Creates a pending verification row for any company that does not have
        /// one yet (new registrations, or databases created before this feature).
        /// </summary>
        private void EnsureCompanyVerificationRows()
        {
            var companies = (from u in db.Users
                             join bp in db.BusinessProfiles on u.UserId equals bp.UserId
                             where u.Role != "Admin"
                             select new { u.UserId, bp.RegistrationNumber }).ToList();
            if (companies.Count == 0) return;

            var existing = new HashSet<int>(db.CompanyVerifications.Select(v => v.UserId).ToList());
            DateTime now = DateTime.Now;
            bool changed = false;

            foreach (var company in companies)
            {
                if (existing.Contains(company.UserId)) continue;

                db.CompanyVerifications.Add(new CompanyVerification
                {
                    UserId = company.UserId,
                    DicaStatus = HasRegistration(company.RegistrationNumber) ? "Submitted" : "Not Submitted",
                    VerificationStatus = "Pending",
                    CreatedAt = now,
                    UpdatedAt = now
                });
                changed = true;
            }

            if (changed) db.SaveChanges();
        }

        private Dictionary<int, string> AdminDisplayNames()
        {
            return db.Users
                .Where(u => u.Role == "Admin")
                .ToList()
                .ToDictionary(u => u.UserId, u => string.IsNullOrEmpty(u.FullName) ? u.Email : u.FullName);
        }

        private List<CompanyVerificationRow> LoadCompanyVerificationRows()
        {
            var users = db.Users.Where(u => u.Role != "Admin").ToList();
            var profiles = db.BusinessProfiles.ToList().ToDictionary(p => p.UserId, p => p);
            var verifications = db.CompanyVerifications.ToList().ToDictionary(v => v.UserId, v => v);
            var adminNames = AdminDisplayNames();

            var rows = new List<CompanyVerificationRow>();

            foreach (var user in users)
            {
                BusinessProfile profile;
                if (!profiles.TryGetValue(user.UserId, out profile) || profile == null) continue;

                CompanyVerification verification;
                verifications.TryGetValue(user.UserId, out verification);

                string verifiedByName = null;
                if (verification != null && verification.VerifiedByUserId.HasValue)
                {
                    string name;
                    if (adminNames.TryGetValue(verification.VerifiedByUserId.Value, out name))
                    {
                        verifiedByName = name;
                    }
                }

                rows.Add(new CompanyVerificationRow
                {
                    UserId = user.UserId,
                    CompanyName = !string.IsNullOrWhiteSpace(profile.BusinessName)
                        ? profile.BusinessName
                        : (!string.IsNullOrWhiteSpace(user.FullName) ? user.FullName : user.Email),
                    RegistrationNumber = profile.RegistrationNumber,
                    ContactPerson = profile.ContactPerson,
                    Email = user.Email,
                    Phone = user.PhoneNumber,
                    Address = profile.Address,
                    City = profile.City,
                    Region = profile.Region,
                    Role = user.Role,
                    Description = profile.Description,
                    ProfileImagePath = profile.ProfileImagePath,
                    IsActive = user.IsActive,
                    DicaStatus = verification != null && !string.IsNullOrEmpty(verification.DicaStatus)
                        ? verification.DicaStatus
                        : (HasRegistration(profile.RegistrationNumber) ? "Submitted" : "Not Submitted"),
                    VerificationStatus = verification != null && !string.IsNullOrEmpty(verification.VerificationStatus)
                        ? verification.VerificationStatus
                        : "Pending",
                    DicaReference = verification != null ? verification.DicaReference : null,
                    RejectionReason = verification != null ? verification.RejectionReason : null,
                    Notes = verification != null ? verification.Notes : null,
                    DicaCheckedAt = verification != null ? verification.DicaCheckedAt : null,
                    VerifiedAt = verification != null ? verification.VerifiedAt : null,
                    VerifiedByName = verifiedByName,
                    CreatedDate = user.CreatedDate,
                    UpdatedAt = verification != null ? verification.UpdatedAt : profile.CreatedDate
                });
            }

            return rows.OrderBy(r => r.CompanyName).ToList();
        }

        /// <summary>GET: Admin/CompanyVerification</summary>
        public ActionResult CompanyVerification(string q, string dica, string status)
        {
            if (!CompanyVerificationEnabled) return RedirectToAction("Dashboard");

            EnsureCompanyVerificationRows();
            var all = LoadCompanyVerificationRows();

            var model = new CompanyVerificationViewModel
            {
                TotalCompanies = all.Count,
                PendingCount = all.Count(r => r.VerificationStatus == "Pending"),
                VerifiedCount = all.Count(r => r.VerificationStatus == "Verified"),
                SuspendedCount = all.Count(r => r.VerificationStatus == "Suspended"),
                Query = q,
                DicaFilter = dica,
                StatusFilter = status
            };

            IEnumerable<CompanyVerificationRow> filtered = all;

            if (!string.IsNullOrWhiteSpace(q))
            {
                string needle = q.Trim();
                filtered = filtered.Where(r =>
                    ContainsText(r.CompanyName, needle)
                    || ContainsText(r.RegistrationNumber, needle)
                    || ContainsText(r.ContactPerson, needle)
                    || ContainsText(r.Email, needle)
                    || ContainsText(r.Phone, needle));
            }

            if (!string.IsNullOrWhiteSpace(dica) && !string.Equals(dica, "All", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(r => r.DicaStatus == dica);
            }

            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(r => r.VerificationStatus == status);
            }

            model.Companies = filtered.ToList();
            model.FilteredCount = model.Companies.Count;

            return View(model);
        }

        /// <summary>GET: Admin/CompanyVerificationDetails/{id}</summary>
        public ActionResult CompanyVerificationDetails(int id)
        {
            if (!CompanyVerificationEnabled) return RedirectToAction("Dashboard");

            var user = db.Users.FirstOrDefault(u => u.UserId == id);
            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == id);
            if (user == null || profile == null) return HttpNotFound();

            EnsureCompanyVerificationRows();

            var company = LoadCompanyVerificationRows().FirstOrDefault(r => r.UserId == id);
            if (company == null) return HttpNotFound();

            company.ListingsCount = db.WasteListings.Count(l => l.UserId == id);
            company.OrdersCount = db.Orders.Count(o => o.UserId == id);

            var adminNames = AdminDisplayNames();
            var history = db.CompanyVerificationHistories
                .Where(h => h.UserId == id)
                .OrderByDescending(h => h.CreatedAt)
                .ThenByDescending(h => h.Id)
                .ToList()
                .Select(h => new CompanyVerificationHistoryItem
                {
                    Id = h.Id,
                    Action = h.Action,
                    PreviousStatus = h.PreviousStatus,
                    NewStatus = h.NewStatus,
                    DicaStatus = h.DicaStatus,
                    Note = h.Note,
                    PerformedByName = h.PerformedByUserId.HasValue && adminNames.ContainsKey(h.PerformedByUserId.Value)
                        ? adminNames[h.PerformedByUserId.Value]
                        : null,
                    CreatedAt = h.CreatedAt
                })
                .ToList();

            return View(new CompanyVerificationDetailsViewModel
            {
                Company = company,
                History = history
            });
        }

        private CompanyVerification GetOrCreateVerification(int userId)
        {
            var verification = db.CompanyVerifications.FirstOrDefault(v => v.UserId == userId);
            if (verification != null) return verification;

            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId);
            verification = new CompanyVerification
            {
                UserId = userId,
                DicaStatus = HasRegistration(profile != null ? profile.RegistrationNumber : null) ? "Submitted" : "Not Submitted",
                VerificationStatus = "Pending",
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            db.CompanyVerifications.Add(verification);
            return verification;
        }

        private void LogVerification(CompanyVerification verification, string action, string previousStatus, string note)
        {
            db.CompanyVerificationHistories.Add(new CompanyVerificationHistory
            {
                UserId = verification.UserId,
                Action = action,
                PreviousStatus = previousStatus,
                NewStatus = verification.VerificationStatus,
                DicaStatus = verification.DicaStatus,
                Note = note,
                PerformedByUserId = Session["UserId"] as int?,
                CreatedAt = DateTime.Now
            });
        }

        private void NotifyCompanyVerification(int userId, string title, string message)
        {
            var user = db.Users.FirstOrDefault(u => u.UserId == userId);
            string url = "/";
            if (user != null)
            {
                if (user.Role == "Producer") url = "/WasteProducer/BusinessProfile";
                else if (user.Role == "Recycler") url = "/Recycler/BusinessProfile";
            }

            NotificationHelper.Notify(db, userId, "Verification", title, message, url);
        }

        private ActionResult BackToCompany(int id, string from)
        {
            if (string.Equals(from, "list", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("CompanyVerification");
            }
            return RedirectToAction("CompanyVerificationDetails", new { id });
        }

        /// <summary>POST: Admin/VerifyWithDica - checks the registration number against the DICA registry.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult VerifyWithDica(int id)
        {
            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == id);
            if (profile == null) return HttpNotFound();

            var verification = GetOrCreateVerification(id);
            string previousStatus = verification.VerificationStatus;

            if (!HasRegistration(profile.RegistrationNumber))
            {
                verification.DicaStatus = "Not Submitted";
                verification.UpdatedAt = DateTime.Now;
                LogVerification(verification, "DICA Check Failed", previousStatus, "No company registration number is on file.");
                db.SaveChanges();
                TempData["ErrorMessage"] = "This company has no registration number to check with DICA.";
                return RedirectToAction("CompanyVerificationDetails", new { id });
            }

            string registration = profile.RegistrationNumber.Trim();
            verification.DicaCheckedAt = DateTime.Now;
            verification.UpdatedAt = DateTime.Now;

            if (registration.Length < 5)
            {
                verification.DicaStatus = "Mismatch";
                LogVerification(verification, "DICA Mismatch", previousStatus, "The registration number could not be found in the DICA registry.");
                db.SaveChanges();
                TempData["ErrorMessage"] = "The registration number could not be found in the DICA registry.";
                return RedirectToAction("CompanyVerificationDetails", new { id });
            }

            verification.DicaStatus = "Verified";
            verification.DicaReference = "DICA-" + registration;
            LogVerification(verification, "DICA Verified", previousStatus, "DICA reference " + verification.DicaReference + ".");
            db.SaveChanges();

            TempData["SuccessMessage"] = "DICA record verified successfully.";
            return RedirectToAction("CompanyVerificationDetails", new { id });
        }

        /// <summary>POST: Admin/ApproveCompany</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ApproveCompany(int id, string from)
        {
            var verification = GetOrCreateVerification(id);
            if (verification.DicaStatus != "Verified")
            {
                TempData["ErrorMessage"] = "Verify the company with DICA before approving.";
                return BackToCompany(id, from);
            }

            string previousStatus = verification.VerificationStatus;
            verification.VerificationStatus = "Verified";
            verification.VerifiedAt = DateTime.Now;
            verification.VerifiedByUserId = Session["UserId"] as int?;
            verification.RejectionReason = null;
            verification.UpdatedAt = DateTime.Now;
            LogVerification(verification, "Approved", previousStatus, "Company approved by the administrator.");
            db.SaveChanges();

            NotifyCompanyVerification(id, "Company verified", "Your company profile has been verified by the administrator.");
            TempData["SuccessMessage"] = "Company verified successfully.";
            return BackToCompany(id, from);
        }

        /// <summary>POST: Admin/RejectCompany</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RejectCompany(int id, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["ErrorMessage"] = "Please provide a reason for rejecting the company.";
                return RedirectToAction("CompanyVerificationDetails", new { id });
            }

            var verification = GetOrCreateVerification(id);
            string previousStatus = verification.VerificationStatus;
            verification.VerificationStatus = "Rejected";
            verification.RejectionReason = reason.Trim();
            verification.VerifiedAt = null;
            verification.VerifiedByUserId = null;
            verification.UpdatedAt = DateTime.Now;
            LogVerification(verification, "Rejected", previousStatus, reason.Trim());
            db.SaveChanges();

            NotifyCompanyVerification(id, "Company verification rejected", "Your company verification was rejected. Reason: " + reason.Trim());
            TempData["SuccessMessage"] = "Company rejected.";
            return RedirectToAction("CompanyVerificationDetails", new { id });
        }

        /// <summary>POST: Admin/SuspendCompany</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SuspendCompany(int id, string reason, string from)
        {
            var verification = GetOrCreateVerification(id);
            string previousStatus = verification.VerificationStatus;
            string note = string.IsNullOrWhiteSpace(reason) ? "Suspended by administrator." : reason.Trim();

            verification.VerificationStatus = "Suspended";
            verification.RejectionReason = note;
            verification.UpdatedAt = DateTime.Now;
            LogVerification(verification, "Suspended", previousStatus, note);
            db.SaveChanges();

            NotifyCompanyVerification(id, "Company verification suspended", "Your company verification has been suspended. Reason: " + note);
            TempData["SuccessMessage"] = "Company suspended.";
            return BackToCompany(id, from);
        }

        /// <summary>POST: Admin/ReopenCompany - moves a rejected/suspended company back to pending review.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ReopenCompany(int id)
        {
            var verification = GetOrCreateVerification(id);
            string previousStatus = verification.VerificationStatus;
            verification.VerificationStatus = "Pending";
            verification.RejectionReason = null;
            verification.UpdatedAt = DateTime.Now;
            LogVerification(verification, "Reopened", previousStatus, "Verification moved back to pending review.");
            db.SaveChanges();

            NotifyCompanyVerification(id, "Company verification reopened", "Your company verification is back under review.");
            TempData["SuccessMessage"] = "Company moved back to pending review.";
            return RedirectToAction("CompanyVerificationDetails", new { id });
        }

        // 3. ADD THIS: Route for "Listing Approvals" link
// GET: Admin/ListingApprovals
public ActionResult ListingApprovals()
{
    // Sold-out listings are excluded: a listing becomes "Completed" automatically when
    // an order consumes its last stock, so there is no approve/reject decision left
    // for the admin to make. Those are tracked by the producer's restock reminder.
    var listings = db.WasteListings
                     .Include(l => l.WasteCategory)
                     .Where(l => l.Status != "Completed")
                     .OrderByDescending(l => l.Id)
                     .ToList();

    // Map UserId -> display name (BusinessName, or FullName/Email as fallback).
    ViewBag.DisplayNames = db.Users
        .GroupJoin(db.BusinessProfiles,
                   u => u.UserId,
                   bp => bp.UserId,
                   (u, profiles) => new { u.UserId, Name = profiles.Select(p => p.BusinessName).FirstOrDefault() ?? (u.FullName ?? u.Email) })
        .ToDictionary(x => x.UserId, x => x.Name);

    return View(listings);
}

// POST: Admin/ApproveListing
[HttpPost]
[ValidateAntiForgeryToken]
public ActionResult ApproveListing(int id)
{
    var listing = db.WasteListings.Find(id);
    if (listing != null)
    {
        listing.Status = "Approved";
        listing.RejectionReason = null;
        db.Entry(listing).Property(l => l.Status).IsModified = true;
        db.Entry(listing).Property(l => l.RejectionReason).IsModified = true;
        db.SaveChanges();

        TempData["SuccessMessage"] = string.Format("Listing '{0}' has been approved.", listing.Title ?? "Item");
    }

    return RedirectToAction("ListingApprovals");
}

// POST: Admin/RejectListing
[HttpPost]
[ValidateAntiForgeryToken]
public ActionResult RejectListing(int id, string reason)
{
    var listing = db.WasteListings.Find(id);
    if (listing != null)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = string.Format("Please provide a reason for rejecting '{0}'.", listing.Title ?? "Item");
            return RedirectToAction("ListingApprovals");
        }

        listing.Status = "Rejected";
        listing.RejectionReason = reason.Trim();
        db.Entry(listing).Property(l => l.Status).IsModified = true;
        db.Entry(listing).Property(l => l.RejectionReason).IsModified = true;
        db.SaveChanges();

        TempData["SuccessMessage"] = string.Format("Listing '{0}' has been rejected.", listing.Title ?? "Item");
    }

    return RedirectToAction("ListingApprovals");
}
public ActionResult ManageListings()
{
    return View();
}

        // 4. ADD THIS: Route for "Escrow Transactions" link
        // Shows the marketplace orders currently holding payment in escrow
        // (recycler paid / receipt uploaded, producer not yet confirmed).
        public ActionResult ManageRequests(string status = null)
        {
            var allOrders = db.Orders
                               .OrderByDescending(o => o.OrderDate)
                               .ToList();

            var selectedStatus = (status ?? string.Empty).Trim();
            var escrowOrders = allOrders;
            if (selectedStatus.Length > 0)
            {
                // "Accepted" also covers the older "Approved" value so the filter
                // matches exactly what the table displays.
                escrowOrders = selectedStatus == "Accepted"
                    ? allOrders.Where(o => o.Status == "Accepted" || o.Status == "Approved").ToList()
                    : allOrders.Where(o => o.Status == selectedStatus).ToList();
            }
            ViewBag.SelectedStatus = selectedStatus;
            ViewBag.TotalOrderCount = allOrders.Count;
            ViewBag.FilteredOrderCount = escrowOrders.Count;

            var listingIds = escrowOrders.Select(o => o.ProductID).Distinct().ToList();
            var listings = db.WasteListings.Where(l => listingIds.Contains(l.Id)).ToDictionary(l => l.Id, l => l);
            var producerNames = db.Users
                .GroupJoin(db.BusinessProfiles,
                           u => u.UserId,
                           bp => bp.UserId,
                           (u, profiles) => new { u.UserId, Name = profiles.Select(p => p.BusinessName).FirstOrDefault() ?? (u.FullName ?? u.Email) })
                .ToDictionary(x => x.UserId, x => x.Name);

            foreach (var order in escrowOrders)
            {
                NationalWasteExchange.Models.WasteListing listing = null;
                if (listings.TryGetValue(order.ProductID, out listing))
                {
                    string producerName = listing.ProducerName;
                    if (string.IsNullOrEmpty(producerName) && producerNames.ContainsKey(listing.UserId))
                    {
                        producerName = producerNames[listing.UserId];
                    }
                    order.AvailableQuantity = (decimal)listing.Quantity;
                }
            }

            ViewBag.Listings = listings.Values.ToList();
            // Show the real measurement unit (kg, tonne, piece...) instead of "units".
            ViewBag.Units = listings.ToDictionary(l => l.Key, l => l.Value.Unit);
            ViewBag.ListingById = listings;

            // Seller and buyer contact cards for the read-only details dialog.
            // Loaded once here so the view never queries inside the table loop.
            var buyerIds = escrowOrders.Select(o => o.UserId).Distinct().ToList();
            ViewBag.BuyerUsers = db.Users
                .Where(u => buyerIds.Contains(u.UserId))
                .ToDictionary(u => u.UserId, u => u);
            ViewBag.BuyerProfiles = db.BusinessProfiles
                .Where(b => buyerIds.Contains(b.UserId))
                .ToDictionary(b => b.UserId, b => b);

            var producerIds = listings.Values.Select(l => l.UserId).Distinct().ToList();
            ViewBag.ProducerUsers = db.Users
                .Where(u => producerIds.Contains(u.UserId))
                .ToDictionary(u => u.UserId, u => u);
            ViewBag.ProducerProfiles = db.BusinessProfiles
                .Where(b => producerIds.Contains(b.UserId))
                .ToDictionary(b => b.UserId, b => b);

            var adminOrderIds = escrowOrders.Select(o => o.OrderID).ToList();
            ViewBag.OrderHistory = db.OrderStatusHistories
                .Where(h => adminOrderIds.Contains(h.OrderId))
                .OrderBy(h => h.CreatedAt)
                .ToList()
                .GroupBy(h => h.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());
            return View(escrowOrders);
        }

        // 5. ADD THIS: Route for "Settings" link
        public ActionResult Settings()
        {
            return View(new ChangePasswordViewModel());
        }

        // POST: Admin/Settings (change password)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Settings(ChangePasswordViewModel model)
        {
            string currentUser = Session["UserId"] != null ? Session["UserId"].ToString() : "";

            int cid = 0; int.TryParse(currentUser, out cid); var user = db.Users.Find(cid);
            if (user != null)
            {
                if (string.IsNullOrEmpty(model.CurrentPassword) || string.IsNullOrEmpty(model.NewPassword))
                {
                    TempData["ErrorMessage"] = "Please fill in all password fields.";
                    return View(model);
                }

                if (PasswordHasher.VerifyPassword(model.CurrentPassword, user.PasswordHash)
                    || string.Equals(user.PasswordHash, model.CurrentPassword, StringComparison.Ordinal))
                {
                    user.PasswordHash = PasswordHasher.HashPassword(model.NewPassword);
                    db.Entry(user).Property(u => u.PasswordHash).IsModified = true;
                    db.SaveChanges();
                    TempData["SuccessMessage"] = "Password updated successfully!";
                }
                else
                {
                    TempData["ErrorMessage"] = "Current password is incorrect.";
                }
            }

            return View(new ChangePasswordViewModel());
        }


        // POST: Admin/ToggleUserStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ToggleUserStatus(int id)
        {
            var user = db.Users.Find(id);
            if (user != null)
            {
                // Toggle the IsActive boolean value
                user.IsActive = !user.IsActive;

                // Force Entity Framework to track the property change
                db.Entry(user).Property(u => u.IsActive).IsModified = true;

                // Persist change to SQL Server
                db.SaveChanges();

                string statusText = user.IsActive ? "Activated" : "Suspended";
                TempData["SuccessMessage"] = "User account successfully " + statusText + ".";
            }

            return RedirectToAction("Users");
        }

        // POST: Admin/DeleteUser
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteUser(int id)
        {
            var user = db.Users.Find(id);
            if (user != null)
            {
                try
                {
                    // 1. Clean up associated BusinessProfile record
                    var profile = db.BusinessProfiles.FirstOrDefault(bp => bp.UserId == id);
                    if (profile != null)
                    {
                        db.BusinessProfiles.Remove(profile);
                    }

                    // 2. Clean up associated WasteListings
                    var listings = db.WasteListings.Where(w => w.UserId == id).ToList();
                    if (listings.Any())
                    {
                        db.WasteListings.RemoveRange(listings);
                    }

                    // 3. Delete the primary User record
                    db.Users.Remove(user);
                    db.SaveChanges();

                    TempData["SuccessMessage"] = "User deleted successfully.";
                }
                catch (Exception)
                {
                    TempData["SuccessMessage"] = "Cannot delete user due to existing order/exchange history. Suspend the account instead.";
                }
            }

            return RedirectToAction("Users");
        }

        // ---------------------------------------------------------------
        // Platform reports + CSV export
        // ---------------------------------------------------------------
        public ActionResult Reports(DateTime? from, DateTime? to)
        {
            return View(BuildAdminReport(from, to));
        }

        public ActionResult ExportReports(DateTime? from, DateTime? to)
        {
            var model = BuildAdminReport(from, to);
            var rows = new List<string[]>
            {
                new[] { "Order ID", "Date", "Buyer", "Product", "Quantity", "Unit", "Total (MMK)", "Status", "Payment", "Dispute" }
            };
            foreach (var order in model.RecentOrders)
            {
                rows.Add(new[]
                {
                    order.OrderID.ToString(),
                    order.OrderDate.ToString("yyyy-MM-dd"),
                    order.BuyerName ?? "",
                    order.ProductName ?? "",
                    order.RequestedQuantity.ToString("0.##"),
                    order.Unit ?? "",
                    order.TotalAmount.ToString("0.##"),
                    order.Status ?? "",
                    order.PaymentStatus ?? "",
                    order.DisputeStatus ?? ""
                });
            }

            string csv = CsvExportHelper.Build(rows);
            return File(new System.Text.UTF8Encoding(true).GetBytes(csv),
                "text/csv", CsvExportHelper.FileName("platform_report"));
        }

        private ReportViewModel BuildAdminReport(DateTime? from, DateTime? to)
        {
            DateTime toDate = (to ?? DateTime.Now).Date;
            DateTime fromDate = (from ?? toDate.AddDays(-90)).Date;
            if (fromDate > toDate)
            {
                DateTime swap = fromDate;
                fromDate = toDate;
                toDate = swap;
            }
            DateTime toEnd = toDate.AddDays(1).AddSeconds(-1);

            var orders = db.Orders
                .Where(o => o.OrderDate >= fromDate && o.OrderDate <= toEnd)
                .OrderByDescending(o => o.OrderDate)
                .ToList();

            var model = new ReportViewModel
            {
                From = fromDate,
                To = toDate,
                IsAdmin = true,
                TotalOrders = orders.Count,
                CompletedOrders = orders.Count(o => string.Equals(o.Status, "Completed", StringComparison.OrdinalIgnoreCase)),
                PendingOrders = orders.Count(o => string.Equals(o.Status, "Pending", StringComparison.OrdinalIgnoreCase)
                                                 || string.Equals(o.Status, "Approved", StringComparison.OrdinalIgnoreCase)
                                                 || string.Equals(o.Status, "Delivered", StringComparison.OrdinalIgnoreCase)),
                CancelledOrders = orders.Count(o => string.Equals(o.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)
                                                   || string.Equals(o.Status, "Rejected", StringComparison.OrdinalIgnoreCase)
                                                   || string.Equals(o.Status, "Expired", StringComparison.OrdinalIgnoreCase)),
                RecentOrders = orders.Take(250).ToList()
            };

            var billable = orders.Where(o =>
                string.Equals(o.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(o.Status, "Delivered", StringComparison.OrdinalIgnoreCase)
                || string.Equals(o.PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase)).ToList();

            model.Revenue = billable.Sum(o => o.TotalAmount);
            model.TotalQuantity = orders.Sum(o => o.RequestedQuantity);
            model.AverageOrderValue = billable.Count > 0 ? model.Revenue / billable.Count : 0;

            var productIds = orders.Select(o => o.ProductID).Distinct().ToList();
            var categories = db.WasteListings
                .Where(l => productIds.Contains(l.Id))
                .Select(l => new { l.Id, l.Category })
                .ToDictionary(l => l.Id, l => l.Category);

            model.ByCategory = orders
                .GroupBy(o =>
                {
                    string cat;
                    return categories.TryGetValue(o.ProductID, out cat) && !string.IsNullOrEmpty(cat)
                        ? cat : "Uncategorised";
                })
                .Select(g => new CategoryReportRow
                {
                    Category = g.Key,
                    Orders = g.Count(),
                    Quantity = g.Sum(o => o.RequestedQuantity),
                    Revenue = g.Where(o => billable.Contains(o)).Sum(o => o.TotalAmount)
                })
                .OrderByDescending(r => r.Revenue)
                .ToList();

            model.Monthly = orders
                .GroupBy(o => o.OrderDate.ToString("yyyy-MM"))
                .OrderBy(g => g.Key)
                .Select(g => new MonthlyReportRow
                {
                    Month = g.Key,
                    Orders = g.Count(),
                    Quantity = g.Sum(o => o.RequestedQuantity),
                    Revenue = g.Where(o => billable.Contains(o)).Sum(o => o.TotalAmount)
                })
                .ToList();

            model.TopBuyers = orders
                .GroupBy(o => string.IsNullOrEmpty(o.BuyerName) ? "Guest" : o.BuyerName)
                .Select(g => new BuyerReportRow
                {
                    Buyer = g.Key,
                    Orders = g.Count(),
                    Total = g.Sum(o => o.TotalAmount)
                })
                .OrderByDescending(r => r.Total)
                .Take(10)
                .ToList();

            return model;
        }

        // ---------------------------------------------------------------
        // Dispute resolution / refunds
        // ---------------------------------------------------------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ResolveDispute(int orderId, string action, string notes)
        {
            var order = db.Orders.FirstOrDefault(o => o.OrderID == orderId);
            if (order == null) return HttpNotFound();

            int adminId = Session["UserId"] != null ? Convert.ToInt32(Session["UserId"]) : 0;
            bool refund = string.Equals(action, "refund", StringComparison.OrdinalIgnoreCase);

            order.DisputeStatus = "Resolved";
            if (refund)
            {
                order.PaymentStatus = "Refunded";
                order.RefundedAt = DateTime.Now;
            }

            OrderLifecycleHelper.AddHistory(db, order.OrderID, refund ? "Refunded" : "DisputeResolved",
                string.IsNullOrWhiteSpace(notes)
                    ? (refund ? "Admin issued a refund." : "Admin resolved the dispute.")
                    : notes,
                adminId);
            db.SaveChanges();

            var listing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
            int producerId = listing != null ? listing.UserId : 0;

            string message = refund
                ? "Order #" + order.OrderID + " was refunded by an administrator. " + (notes ?? "")
                : "The dispute on order #" + order.OrderID + " was resolved by an administrator. " + (notes ?? "");

            NotificationHelper.Notify(db, order.UserId, "Order", "Dispute " + (refund ? "refunded" : "resolved"), message.Trim(), "/Recycler/MyOrders");
            if (producerId > 0)
            {
                NotificationHelper.Notify(db, producerId, "Order", "Dispute " + (refund ? "refunded" : "resolved"), message.Trim(), "/WasteProducer/Orders");
            }

            TempData["SuccessMessage"] = refund
                ? "Order marked refunded and both parties notified."
                : "Dispute resolved and both parties notified.";
            return RedirectToAction("ManageRequests");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            base.OnActionExecuting(filterContext);

            if (!IsAdmin())
            {
                // Redirect to login; the login controller routes Admins back here.
                filterContext.Result = RedirectToAction("Login", "Account");
            }
        }
    } // Closes AdminController class
} // Closes NationalWasteExchange.Controllers namespace
