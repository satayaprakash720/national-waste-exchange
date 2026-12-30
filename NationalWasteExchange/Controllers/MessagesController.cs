using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using NationalWasteExchange.Data;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
using NationalWasteExchange.Helpers;
using NationalWasteExchange.Models;
using NationalWasteExchange.ViewModels;

namespace NationalWasteExchange.Controllers
{
    [Authorize]
    public class MessagesController : Controller
    {
        private readonly ApplicationDbContext db = new ApplicationDbContext();

        private int? CurrentUserId
        {
            get
            {
                if (Session["UserId"] == null) return null;
                int id;
                return int.TryParse(Session["UserId"].ToString(), out id) ? (int?)id : null;
            }
        }

        private bool IsAdmin
        {
            get
            {
                return string.Equals(Session["Role"] as string, "Admin", StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>
        /// The kind of conversation shown in the inbox. Support threads come from
        /// the contact form, order threads are anchored to an order, listing
        /// threads to a listing, and everything else is a direct message.
        /// </summary>
        private static string ConversationTypeOf(MessageThread thread)
        {
            if (thread == null) return "Direct";
            if (thread.OrderId.HasValue) return "Order";
            if (!string.IsNullOrWhiteSpace(thread.Subject)
                && (thread.Subject.StartsWith("Support:", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(thread.Subject.Trim(), "Support", StringComparison.OrdinalIgnoreCase)))
            {
                return "Support";
            }
            if (thread.ListingId.HasValue) return "Listing";
            return "Direct";
        }

        private string DisplayName(int userId, Dictionary<int, User> users, Dictionary<int, BusinessProfile> profiles)
        {
            BusinessProfile profile;
            if (profiles.TryGetValue(userId, out profile) && !string.IsNullOrWhiteSpace(profile.BusinessName))
            {
                return profile.BusinessName;
            }
            User user;
            if (users.TryGetValue(userId, out user))
            {
                if (!string.IsNullOrWhiteSpace(user.FullName)) return user.FullName;
                return user.Email;
            }
            return "User " + userId;
        }

        /// <summary>
        /// Every contact-form inquiry belongs in the member's Messages inbox. New
        /// submissions create the conversation immediately; this method also
        /// activates older inquiries and replies that were saved before the
        /// conversation existed.
        /// </summary>
        private void EnsureContactConversations(int userId, User me)
        {
            if (me == null || string.Equals(me.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            int adminId = SupportThreadHelper.FindAdminId(db);
            if (adminId <= 0) return;

            string email = (me.Email ?? string.Empty).Trim();
            var contacts = db.ContactMessages
                .Where(c => c.UserId == userId
                         || (!c.UserId.HasValue
                             && email.Length > 0
                             && c.Email != null
                             && c.Email.ToLower() == email.ToLower()))
                .OrderBy(c => c.CreatedAt)
                .ToList();

            bool changed = false;
            foreach (var contact in contacts)
            {
                var thread = SupportThreadHelper.EnsureThread(db, me, adminId, contact.Subject);
                if (thread == null) continue;

                string original = (contact.Message ?? string.Empty).Trim();
                if (original.Length > 2000) original = original.Substring(0, 2000);
                if (original.Length > 0)
                {
                    bool exists = db.Messages.Any(m => m.ThreadId == thread.Id
                                                    && m.SenderUserId == me.UserId
                                                    && m.Body == original);
                    if (!exists)
                    {
                        DateTime sentAt = contact.CreatedAt == default(DateTime) ? DateTime.Now : contact.CreatedAt;
                        db.Messages.Add(new Message
                        {
                            ThreadId = thread.Id,
                            SenderUserId = me.UserId,
                            Body = original,
                            IsRead = true,
                            CreatedAt = sentAt
                        });
                        if (sentAt > thread.LastMessageAt) thread.LastMessageAt = sentAt;
                        changed = true;
                    }
                }

                string reply = (contact.Reply ?? string.Empty).Trim();
                if (reply.Length > 2000) reply = reply.Substring(0, 2000);
                if (reply.Length > 0)
                {
                    int replySenderId = contact.RepliedByUserId.HasValue && contact.RepliedByUserId.Value > 0
                        ? contact.RepliedByUserId.Value
                        : adminId;

                    bool exists = db.Messages.Any(m => m.ThreadId == thread.Id
                                                    && m.Body == reply);
                    if (!exists)
                    {
                        DateTime repliedAt = contact.RepliedAt ?? DateTime.Now;
                        db.Messages.Add(new Message
                        {
                            ThreadId = thread.Id,
                            SenderUserId = replySenderId,
                            Body = reply,
                            IsRead = false,
                            CreatedAt = repliedAt
                        });
                        if (repliedAt > thread.LastMessageAt) thread.LastMessageAt = repliedAt;
                        changed = true;
                    }
                }
            }

            if (changed) db.SaveChanges();
        }

        // GET: Messages
        public ActionResult Index()
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var me = db.Users.FirstOrDefault(u => u.UserId == userId.Value);
            bool isAdmin = me != null && string.Equals(me.Role, "Admin", StringComparison.OrdinalIgnoreCase);

            // Activate every contact-form inquiry as a support conversation. This
            // also repairs conversations answered before the thread existed (for
            // example, a reply sent to an older contact message).
            if (!isAdmin)
            {
                EnsureContactConversations(userId.Value, me);
            }

            // Members see every conversation they take part in: direct chats with
            // producers / recyclers and support chats with the administrator.
            // Administrators see the shared inbox of all conversations.
            var threadQuery = db.MessageThreads.AsQueryable();
            if (!isAdmin)
            {
                threadQuery = threadQuery.Where(t =>
                    t.ProducerUserId == userId.Value || t.RecyclerUserId == userId.Value);
            }

            var threads = threadQuery
                .OrderByDescending(t => t.LastMessageAt)
                .Take(100)
                .ToList();

            var threadIds = threads.Select(t => t.Id).ToList();
            var lastMessages = db.Messages
                .Where(m => threadIds.Contains(m.ThreadId))
                .OrderByDescending(m => m.CreatedAt)
                .ToList()
                .GroupBy(m => m.ThreadId)
                .ToDictionary(g => g.Key, g => g.First());

            var unreadCounts = db.Messages
                .Where(m => threadIds.Contains(m.ThreadId) && !m.IsRead && m.SenderUserId != userId.Value)
                .GroupBy(m => m.ThreadId)
                .Select(g => new { ThreadId = g.Key, Count = g.Count() })
                .ToDictionary(g => g.ThreadId, g => g.Count);

            var userIds = threads.Select(t => t.ProducerUserId).Concat(threads.Select(t => t.RecyclerUserId)).Distinct().ToList();
            var users = db.Users.Where(u => userIds.Contains(u.UserId)).ToDictionary(u => u.UserId, u => u);
            var profiles = db.BusinessProfiles.Where(p => userIds.Contains(p.UserId)).ToDictionary(p => p.UserId, p => p);

            var listingIds = threads.Where(t => t.ListingId.HasValue).Select(t => t.ListingId.Value).Distinct().ToList();
            var listingTitles = db.WasteListings
                .Where(l => listingIds.Contains(l.Id))
                .ToDictionary(l => l.Id, l => l.Title);

            var model = threads.Select(t =>
            {
                string otherName;
                if (t.ProducerUserId == userId.Value)
                {
                    otherName = DisplayName(t.RecyclerUserId, users, profiles);
                }
                else if (t.RecyclerUserId == userId.Value)
                {
                    otherName = DisplayName(t.ProducerUserId, users, profiles);
                }
                else
                {
                    // Shared admin inbox. A support thread shows the member; a
                    // producer <-> recycler thread shows both members.
                    User producer;
                    users.TryGetValue(t.ProducerUserId, out producer);
                    User recycler;
                    users.TryGetValue(t.RecyclerUserId, out recycler);
                    bool producerIsAdmin = producer != null
                        && string.Equals(producer.Role, "Admin", StringComparison.OrdinalIgnoreCase);
                    bool recyclerIsAdmin = recycler != null
                        && string.Equals(recycler.Role, "Admin", StringComparison.OrdinalIgnoreCase);

                    if (!producerIsAdmin && !recyclerIsAdmin)
                    {
                        otherName = DisplayName(t.ProducerUserId, users, profiles)
                                  + " ↔ "
                                  + DisplayName(t.RecyclerUserId, users, profiles);
                    }
                    else
                    {
                        int otherId = producerIsAdmin ? t.RecyclerUserId : t.ProducerUserId;
                        otherName = DisplayName(otherId, users, profiles);
                    }
                }
                Message last;
                string preview = "";
                if (lastMessages.TryGetValue(t.Id, out last) && last != null)
                {
                    preview = last.Body;
                }
                string listingTitle = null;
                if (t.ListingId.HasValue) listingTitles.TryGetValue(t.ListingId.Value, out listingTitle);

                return new MessageThreadItem
                {
                    ThreadId = t.Id,
                    Subject = t.Subject,
                    OtherUserName = otherName,
                    ListingTitle = listingTitle,
                    LastMessagePreview = preview,
                    LastMessageAt = t.LastMessageAt,
                    UnreadCount = unreadCounts.ContainsKey(t.Id) ? unreadCounts[t.Id] : 0,
                    ConversationType = ConversationTypeOf(t)
                };
            }).ToList();

            ViewBag.UnreadMessages = model.Sum(m => m.UnreadCount);
            ViewBag.IsAdmin = isAdmin;
            return View(model);
        }

        // GET: Messages/New
        // Lists producers, recyclers and administrators the signed-in user can
        // start a real conversation with.
        [HttpGet]
        public ActionResult New()
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var me = db.Users.FirstOrDefault(u => u.UserId == userId.Value);
            if (me == null) return RedirectToAction("Login", "Account");

            var users = db.Users
                .Where(u => u.IsActive && u.UserId != userId.Value)
                .OrderBy(u => u.Role)
                .ThenBy(u => u.FullName)
                .Take(300)
                .ToList();

            var ids = users.Select(u => u.UserId).ToList();
            var profiles = db.BusinessProfiles
                .Where(p => ids.Contains(p.UserId))
                .ToList()
                .GroupBy(p => p.UserId)
                .ToDictionary(g => g.Key, g => g.First());

            var model = users.Select(u =>
            {
                BusinessProfile profile;
                profiles.TryGetValue(u.UserId, out profile);
                string name = profile != null && !string.IsNullOrWhiteSpace(profile.BusinessName)
                    ? profile.BusinessName
                    : (!string.IsNullOrWhiteSpace(u.FullName) ? u.FullName : u.Email);
                return new MessageRecipientItem
                {
                    UserId = u.UserId,
                    Name = name,
                    Role = u.Role
                };
            }).ToList();

            ViewBag.IsAdmin = IsAdmin;
            return View(model);
        }

        // GET: Messages/Support
        // Sends the member to the contact form. The support conversation is
        // created when they submit that form, so no empty thread is opened.
        [HttpGet]
        public ActionResult Support()
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var me = db.Users.FirstOrDefault(u => u.UserId == userId.Value);
            if (me == null) return RedirectToAction("Login", "Account");

            if (string.Equals(me.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Index");
            }

            // Support starts from the contact form. The message the member sends
            // there opens the support conversation automatically, so we never create
            // an empty thread.
            return RedirectToAction("Contact", "Home");
        }

        // GET: Messages/Inbox
        // One-click shortcut used by the producer/recycler "Messages" menu. It
        // opens the member's newest conversation (preferring unread messages), so
        // the member does not have to land on the inbox and click the thread again.
        [HttpGet]
        public ActionResult Inbox()
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var me = db.Users.FirstOrDefault(u => u.UserId == userId.Value);
            if (me == null) return RedirectToAction("Login", "Account");

            if (string.Equals(me.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Index");
            }

            EnsureContactConversations(userId.Value, me);

            var myThreads = db.MessageThreads
                .Where(t => t.ProducerUserId == userId.Value || t.RecyclerUserId == userId.Value)
                .OrderByDescending(t => t.LastMessageAt)
                .ToList();

            if (myThreads.Count > 0)
            {
                // Prefer a conversation with unread messages (that is what the
                // member is most likely looking for); otherwise the newest one.
                var candidateIds = myThreads.Select(t => t.Id).ToList();
                var unreadThreadIds = db.Messages
                    .Where(m => candidateIds.Contains(m.ThreadId)
                             && !m.IsRead
                             && m.SenderUserId != userId.Value)
                    .Select(m => m.ThreadId)
                    .Distinct()
                    .ToList();

                var target = myThreads
                    .OrderByDescending(t => unreadThreadIds.Contains(t.Id))
                    .ThenByDescending(t => t.LastMessageAt)
                    .First();

                return RedirectToAction("Thread", new { id = target.Id });
            }

            return RedirectToAction("Index");
        }

        // GET: Messages/Thread/5
        public ActionResult Thread(int id)
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var thread = db.MessageThreads.FirstOrDefault(t => t.Id == id);
            if (thread == null) return HttpNotFound();

            bool isParticipant = thread.ProducerUserId == userId.Value || thread.RecyclerUserId == userId.Value;
            bool isAdmin = string.Equals(Session["Role"] as string, "Admin", StringComparison.OrdinalIgnoreCase);
            if (!isParticipant && !isAdmin)
            {
                return new HttpUnauthorizedResult();
            }

            var messages = db.Messages
                .Where(m => m.ThreadId == id)
                .OrderBy(m => m.CreatedAt)
                .ThenBy(m => m.Id)
                .ToList();

            // Mark the other party's messages as read. Only a thread participant
            // may clear the unread flag: an administrator who is only observing a
            // producer <-> recycler conversation must not hide it from them.
            // Background live-update checks (X-Live-Check) only compare markup,
            // so they must not clear unread messages before the visitor sees them.
            bool isLiveCheck = string.Equals(
                Request.Headers["X-Live-Check"], "1", StringComparison.OrdinalIgnoreCase);
            bool changed = false;
            if (isParticipant)
            {
                foreach (var message in messages.Where(m => !m.IsRead && m.SenderUserId != userId.Value))
                {
                    if (isLiveCheck) { continue; }
                    message.IsRead = true;
                    changed = true;
                }
            }
            if (changed) db.SaveChanges();

            Func<int, string> memberName = memberId =>
            {
                var memberProfile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == memberId);
                if (memberProfile != null && !string.IsNullOrWhiteSpace(memberProfile.BusinessName))
                {
                    return memberProfile.BusinessName;
                }
                var member = db.Users.FirstOrDefault(u => u.UserId == memberId);
                if (member == null) return "User";
                return !string.IsNullOrWhiteSpace(member.FullName) ? member.FullName : member.Email;
            };

            int otherId = 0;
            string otherName;
            if (thread.ProducerUserId == userId.Value)
            {
                otherId = thread.RecyclerUserId;
                otherName = memberName(otherId);
            }
            else if (thread.RecyclerUserId == userId.Value)
            {
                otherId = thread.ProducerUserId;
                otherName = memberName(otherId);
            }
            else
            {
                // An administrator who is not personally part of the thread sees
                // the member's name. For a producer <-> recycler conversation the
                // header shows both participants.
                var producer = db.Users.FirstOrDefault(u => u.UserId == thread.ProducerUserId);
                var recycler = db.Users.FirstOrDefault(u => u.UserId == thread.RecyclerUserId);
                bool producerIsAdmin = producer != null
                    && string.Equals(producer.Role, "Admin", StringComparison.OrdinalIgnoreCase);
                bool recyclerIsAdmin = recycler != null
                    && string.Equals(recycler.Role, "Admin", StringComparison.OrdinalIgnoreCase);

                if (!producerIsAdmin && !recyclerIsAdmin)
                {
                    otherName = memberName(thread.ProducerUserId)
                              + " ↔ "
                              + memberName(thread.RecyclerUserId);
                }
                else
                {
                    otherId = producerIsAdmin ? thread.RecyclerUserId : thread.ProducerUserId;
                    otherName = memberName(otherId);
                }
            }

            ViewBag.Thread = thread;
            ViewBag.OtherUserId = otherId;
            ViewBag.OtherUserName = otherName;
            ViewBag.CurrentUserId = userId.Value;
            ViewBag.IsAdmin = isAdmin;
            ViewBag.ConversationType = ConversationTypeOf(thread);
            ViewBag.ListingTitle = thread.ListingId.HasValue
                ? db.WasteListings.Where(l => l.Id == thread.ListingId.Value).Select(l => l.Title).FirstOrDefault()
                : null;

            return View(messages);
        }

        // GET: Messages/Start?listingId=5   or   ?orderId=3   or   ?recipientId=8
        [HttpGet]
        public ActionResult Start(int? listingId, int? orderId, int? recipientId)
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var me = db.Users.FirstOrDefault(u => u.UserId == userId.Value);
            if (me == null) return RedirectToAction("Login", "Account");

            int otherUserId = 0;
            int? threadListingId = null;
            int? threadOrderId = null;
            string subject = "Direct message";

            if (recipientId.HasValue)
            {
                otherUserId = recipientId.Value;
            }
            else if (listingId.HasValue)
            {
                var listing = db.WasteListings.FirstOrDefault(l => l.Id == listingId.Value);
                if (listing == null) return HttpNotFound();
                otherUserId = listing.UserId;
                threadListingId = listing.Id;
                subject = "About: " + listing.Title;
            }
            else if (orderId.HasValue)
            {
                var order = db.Orders.FirstOrDefault(o => o.OrderID == orderId.Value);
                if (order == null) return HttpNotFound();

                var listing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
                int sellerId = listing != null ? listing.UserId : 0;
                int buyerId = order.UserId;

                if (buyerId == userId.Value)
                {
                    otherUserId = sellerId;
                }
                else if (sellerId == userId.Value)
                {
                    otherUserId = buyerId;
                }
                else
                {
                    TempData["ErrorMessage"] = "You are not part of that order.";
                    return RedirectToAction("Index");
                }

                threadListingId = listing != null ? (int?)listing.Id : null;
                threadOrderId = order.OrderID;
                subject = "Order #" + order.OrderID;
            }

            if (otherUserId <= 0 || otherUserId == userId.Value)
            {
                return RedirectToAction("New");
            }

            var other = db.Users.FirstOrDefault(u => u.UserId == otherUserId && u.IsActive);
            if (other == null)
            {
                TempData["ErrorMessage"] = "That user is not available.";
                return RedirectToAction("New");
            }

            // Reuse the newest conversation between these two people so a member
            // does not end up with several threads for the same person.
            var thread = db.MessageThreads
                .Where(t => (t.ProducerUserId == userId.Value && t.RecyclerUserId == otherUserId)
                         || (t.ProducerUserId == otherUserId && t.RecyclerUserId == userId.Value))
                .OrderByDescending(t => t.LastMessageAt)
                .FirstOrDefault();

            if (thread == null)
            {
                thread = new MessageThread
                {
                    ProducerUserId = userId.Value,
                    RecyclerUserId = otherUserId,
                    ListingId = threadListingId,
                    OrderId = threadOrderId,
                    Subject = subject,
                    CreatedAt = DateTime.Now,
                    LastMessageAt = DateTime.Now
                };
                db.MessageThreads.Add(thread);
                db.SaveChanges();
            }
            else
            {
                bool changed = false;
                if (threadListingId.HasValue && !thread.ListingId.HasValue)
                {
                    thread.ListingId = threadListingId;
                    changed = true;
                }
                if (threadOrderId.HasValue && !thread.OrderId.HasValue)
                {
                    thread.OrderId = threadOrderId;
                    changed = true;
                }
                if (!string.IsNullOrWhiteSpace(subject)
                    && string.Equals(thread.Subject, "Direct message", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(subject, "Direct message", StringComparison.OrdinalIgnoreCase))
                {
                    thread.Subject = subject;
                    changed = true;
                }
                if (changed) db.SaveChanges();
            }

            return RedirectToAction("Thread", new { id = thread.Id });
        }

        // POST: Messages/Send
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Send(int threadId, string body)
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var thread = db.MessageThreads.FirstOrDefault(t => t.Id == threadId);
            if (thread == null) return HttpNotFound();

            bool isParticipant = thread.ProducerUserId == userId.Value || thread.RecyclerUserId == userId.Value;
            bool isAdmin = IsAdmin;

            // Members may only post in their own conversations. Administrators
            // may also reply in a producer <-> recycler conversation to help.
            if (!isParticipant && !isAdmin) return new HttpUnauthorizedResult();

            if (string.IsNullOrWhiteSpace(body))
            {
                TempData["ErrorMessage"] = "Type a message before sending.";
                return RedirectToAction("Thread", new { id = threadId });
            }

            var message = new Message
            {
                ThreadId = threadId,
                SenderUserId = userId.Value,
                Body = body.Trim(),
                IsRead = false,
                CreatedAt = DateTime.Now
            };
            db.Messages.Add(message);
            thread.LastMessageAt = DateTime.Now;
            db.SaveChanges();

            var recipients = new List<int>();
            if (isParticipant)
            {
                int otherId = thread.ProducerUserId == userId.Value
                    ? thread.RecyclerUserId
                    : thread.ProducerUserId;
                if (otherId > 0) recipients.Add(otherId);
            }
            else
            {
                // An administrator replying in a member-to-member conversation
                // notifies both members.
                if (thread.ProducerUserId > 0) recipients.Add(thread.ProducerUserId);
                if (thread.RecyclerUserId > 0) recipients.Add(thread.RecyclerUserId);
            }

            foreach (var recipientId in recipients.Distinct())
            {
                if (recipientId == userId.Value) continue;
                NotificationHelper.Notify(db, recipientId, "Message",
                    "New message",
                    "You received a new message about \"" + (thread.Subject ?? "a listing") + "\".",
                    "/Messages/Thread/" + thread.Id);
            }

            return RedirectToAction("Thread", new { id = threadId });
        }

        // POST: Messages/DeleteThread/5
        // Administrators can remove an old test conversation. Deleting a support
        // thread also removes its contact-form inquiry so EnsureContactConversations
        // cannot recreate it on the member's next visit.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteThread(int id)
        {
            if (!IsAdmin) return new HttpUnauthorizedResult();

            var thread = db.MessageThreads.FirstOrDefault(t => t.Id == id);
            if (thread == null) return HttpNotFound();

            string supportSubject = thread.Subject;
            if (!string.IsNullOrEmpty(supportSubject)
                && supportSubject.StartsWith("Support:", StringComparison.OrdinalIgnoreCase))
            {
                var participantIds = new[] { thread.ProducerUserId, thread.RecyclerUserId };
                var linkedContacts = db.ContactMessages
                    .Where(c => c.UserId.HasValue && participantIds.Contains(c.UserId.Value))
                    .ToList()
                    .Where(c => SupportThreadHelper.BuildSubject(c.Subject) == supportSubject)
                    .ToList();
                db.ContactMessages.RemoveRange(linkedContacts);
            }

            db.Messages.RemoveRange(db.Messages.Where(m => m.ThreadId == id));
            db.Notifications.RemoveRange(db.Notifications
                .Where(n => n.Type == "Message" && n.Url == "/Messages/Thread/" + id)
                .ToList());
            db.MessageThreads.Remove(thread);
            db.SaveChanges();

            TempData["SuccessMessage"] = "Conversation deleted.";
            return RedirectToAction("Index");
        }

        // POST: Messages/DeleteAllConversations
        // One-time clean-up for old demo/test chats. Contact inquiries are removed
        // as well, otherwise they would immediately recreate their support threads.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteAllConversations()
        {
            if (!IsAdmin) return new HttpUnauthorizedResult();

            db.Messages.RemoveRange(db.Messages.ToList());
            db.MessageThreads.RemoveRange(db.MessageThreads.ToList());
            db.ContactMessages.RemoveRange(db.ContactMessages.ToList());
            db.Notifications.RemoveRange(db.Notifications.Where(n => n.Type == "Message").ToList());
            db.SaveChanges();

            TempData["SuccessMessage"] = "All conversations and contact inquiries were deleted.";
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
