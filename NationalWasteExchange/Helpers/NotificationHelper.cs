using System;
using System.Linq;
using NationalWasteExchange.Data;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Small helper used by every controller to push a persistent notification.
    /// Adding + saving in one place keeps the call sites short and makes sure a
    /// notification failure can never break the business action.
    /// </summary>
    public static class NotificationHelper
    {
        public static void Notify(ApplicationDbContext db, int userId, string type,
            string title, string message, string url)
        {
            if (db == null || userId <= 0)
            {
                return;
            }

            try
            {
                db.Notifications.Add(new Notification
                {
                    UserId = userId,
                    Type = type,
                    Title = Truncate(title, 150),
                    Message = Truncate(message, 500),
                    Url = Truncate(url, 300),
                    IsRead = false,
                    CreatedAt = DateTime.Now
                });
                db.SaveChanges();
            }
            catch
            {
                // Notifications are a convenience; never let them break the action.
            }
        }

        /// <summary>
        /// Notifies every active admin. Used for new verification submissions and
        /// disputed orders.
        /// </summary>
        public static void NotifyAdmins(ApplicationDbContext db, string type,
            string title, string message, string url)
        {
            if (db == null)
            {
                return;
            }

            try
            {
                var adminIds = db.Users
                    .Where(u => u.Role == "Admin" && u.IsActive)
                    .Select(u => u.UserId)
                    .ToList();

                foreach (int adminId in adminIds)
                {
                    db.Notifications.Add(new Notification
                    {
                        UserId = adminId,
                        Type = type,
                        Title = Truncate(title, 150),
                        Message = Truncate(message, 500),
                        Url = Truncate(url, 300),
                        IsRead = false,
                        CreatedAt = DateTime.Now
                    });
                }
                db.SaveChanges();
            }
            catch
            {
            }
        }

        private static string Truncate(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= max ? value : value.Substring(0, max);
        }
    }
}
