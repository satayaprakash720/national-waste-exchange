using System;
using System.Linq;
using NationalWasteExchange.Data;
using NationalWasteExchange.ViewModels;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Builds the dashboard notification counts in one place so the sidebar badges and
    /// the top navigation bell always show the same numbers. The bell shows the combined
    /// total of every badge visible on the current dashboard (orders + messages + ...).
    /// </summary>
    public static class DashboardNotificationHelper
    {
        public static SidebarNotifBags Build(ApplicationDbContext db, int userId, string role)
        {
            var model = new SidebarNotifBags();
            if (db == null || userId <= 0) return model;

            if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
            {
                string currentProducer = userId.ToString();
                var producerListingIds = db.WasteListings
                    .Where(l => l.UserId == userId || l.ProducerName == currentProducer)
                    .Select(l => l.Id)
                    .ToList();

                // Orders awaiting the producer's decision (accept / reject).
                model.PendingRequests = db.Orders
                    .Count(o => producerListingIds.Contains(o.ProductID) && o.Status == "Pending");

                // Orders where the recycler has paid and uploaded a receipt but the
                // producer has not confirmed receiving the money yet.
                model.PaymentReceipts = db.Orders
                    .Count(o => producerListingIds.Contains(o.ProductID)
                                && o.Status == "Approved"
                                && o.PaymentStatus == "Paid");

                // Listings that need the producer's attention (awaiting approval or rejected).
                model.Listings = db.WasteListings
                    .Count(l => producerListingIds.Contains(l.Id) &&
                                (l.Status == "Pending" || l.Status == "Rejected"));

                // Listings that have run out of stock (sold out / completed).
                model.OutOfStock = db.WasteListings
                    .Count(l => producerListingIds.Contains(l.Id) &&
                                (l.Quantity <= 0.01m || l.Status == "Completed"));

                model.UnreadMessages = UnreadPrivateMessages(db, userId);
                model.UnreadConversations = model.UnreadMessages;
            }
            else if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                model.PendingListings = db.WasteListings.Count(l => l.Status == "Pending");
                model.UnreadMessages = db.ContactMessages.Count(m => !m.IsRead);
                // Admin sees every real conversation, so the conversation badge
                // counts every message the admin did not send themselves.
                model.UnreadConversations = db.Messages.Count(m => !m.IsRead && m.SenderUserId != userId);
                model.Users = db.Users.Count(u => !u.IsActive);
                // Badge for the Transactions menu item. Must match what the page itself counts.
                model.Escrow = db.Orders.Count(o => o.Status == "Pending" || o.PaymentStatus == "Paid");
            }
            else if (string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase))
            {
                // Only orders the recycler can actually act on right now. Orders that are
                // merely waiting on the producer are excluded.
                model.MyRequests = db.Orders
                    .Count(o => o.UserId == userId &&
                                (o.Status == "Pending"
                                 || o.Status == "Delivered"
                                 || (o.Status == "Approved" && o.PaymentStatus == "Unpaid")));
                model.UnreadMessages = UnreadPrivateMessages(db, userId);
                model.UnreadConversations = model.UnreadMessages;
            }

            return model;
        }

        /// <summary>Unread private messages in threads this user takes part in.</summary>
        public static int UnreadPrivateMessages(ApplicationDbContext db, int userId)
        {
            if (db == null || userId <= 0) return 0;

            var threadIds = db.MessageThreads
                .Where(t => t.ProducerUserId == userId || t.RecyclerUserId == userId)
                .Select(t => t.Id)
                .ToList();

            if (threadIds.Count == 0) return 0;

            return db.Messages
                .Count(m => threadIds.Contains(m.ThreadId) && !m.IsRead && m.SenderUserId != userId);
        }

        /// <summary>
        /// Number shown on the "listings" menu item. Producers care about stock
        /// alerts; admins care about listings waiting for approval.
        /// </summary>
        public static int ListingsBadge(SidebarNotifBags model, string role)
        {
            if (model == null) return 0;

            if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
            {
                return model.OutOfStock;
            }

            return model.PendingListings;
        }

        /// <summary>
        /// Sum of every dashboard badge visible to the role. This is what the top
        /// navigation bell shows, e.g. 5 orders + 1 message = 6.
        /// </summary>
        public static int Total(SidebarNotifBags model, string role)
        {
            if (model == null) return 0;

            if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
            {
                return model.PendingRequests + model.PaymentReceipts + model.OutOfStock + model.UnreadMessages;
            }

            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return model.PendingListings + model.Users + model.Escrow + model.UnreadMessages + model.UnreadConversations;
            }

            if (string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase))
            {
                return model.MyRequests + model.UnreadMessages;
            }

            return 0;
        }
    }
}
