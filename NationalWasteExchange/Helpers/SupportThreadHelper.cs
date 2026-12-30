using System;
using System.Data.Entity;
using System.Linq;
using NationalWasteExchange.Data;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Keeps the contact form and the Messages inbox in sync. A contact message
    /// opens (or reopens) a "Support: ..." conversation between the member and the
    /// site administrator, so it is visible in the member's Messages page straight
    /// away - before an admin has replied.
    /// </summary>
    public static class SupportThreadHelper
    {
        /// <summary>
        /// The subject shared by the contact message and its support conversation.
        /// The admin reply code uses the same format to find the conversation.
        /// </summary>
        public static string BuildSubject(string subject)
        {
            string clean = string.IsNullOrWhiteSpace(subject) ? "Your message" : subject.Trim();
            string result = "Support: " + clean;
            return result.Length > 200 ? result.Substring(0, 200) : result;
        }

        public static int FindAdminId(ApplicationDbContext db)
        {
            if (db == null) return 0;

            var admin = db.Users
                .Where(u => u.Role == "Admin" && u.IsActive)
                .OrderBy(u => u.UserId)
                .FirstOrDefault();

            return admin != null ? admin.UserId : 0;
        }

        /// <summary>
        /// Finds the member's conversation with the admin for this subject, creating
        /// it when it does not exist yet.
        /// </summary>
        public static MessageThread EnsureThread(ApplicationDbContext db, User user, int adminId, string subject)
        {
            if (db == null || user == null || adminId <= 0) return null;

            bool userIsRecycler = string.Equals(user.Role, "Recycler", StringComparison.OrdinalIgnoreCase);
            int producerId = userIsRecycler ? adminId : user.UserId;
            int recyclerId = userIsRecycler ? user.UserId : adminId;
            string threadSubject = BuildSubject(subject);

            // Support is a shared inbox: any active administrator may answer. Reuse
            // the member's existing conversation for this subject even when a
            // different admin replies, instead of opening a second thread.
            var adminIds = db.Users
                .Where(u => u.Role == "Admin")
                .Select(u => u.UserId)
                .ToList();
            if (!adminIds.Contains(adminId)) adminIds.Add(adminId);

            var thread = db.MessageThreads
                .Where(t => t.Subject == threadSubject
                         && ((t.ProducerUserId == user.UserId && adminIds.Contains(t.RecyclerUserId))
                          || (t.RecyclerUserId == user.UserId && adminIds.Contains(t.ProducerUserId))))
                .OrderByDescending(t => t.LastMessageAt)
                .FirstOrDefault();

            if (thread == null)
            {
                thread = new MessageThread
                {
                    ProducerUserId = producerId,
                    RecyclerUserId = recyclerId,
                    Subject = threadSubject,
                    CreatedAt = DateTime.Now,
                    LastMessageAt = DateTime.Now
                };
                db.MessageThreads.Add(thread);
                db.SaveChanges();
            }

            return thread;
        }

        /// <summary>
        /// Adds the member's contact message as the first (or next) message of the
        /// support conversation. Returns the conversation, or null when it could not
        /// be created.
        /// </summary>
        public static MessageThread AddUserMessage(ApplicationDbContext db, User user, int adminId,
            string subject, string body, DateTime createdAt, bool markRead)
        {
            if (db == null || user == null || adminId <= 0 || string.IsNullOrWhiteSpace(body)) return null;

            var thread = EnsureThread(db, user, adminId, subject);
            if (thread == null) return null;

            string text = body.Trim();
            if (text.Length > 2000) text = text.Substring(0, 2000);

            db.Messages.Add(new Message
            {
                ThreadId = thread.Id,
                SenderUserId = user.UserId,
                Body = text,
                IsRead = markRead,
                CreatedAt = createdAt == default(DateTime) ? DateTime.Now : createdAt
            });

            thread.LastMessageAt = DateTime.Now;
            db.SaveChanges();
            return thread;
        }
    }
}
