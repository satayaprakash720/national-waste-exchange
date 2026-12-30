using System;
using System.Collections.Generic;
using System.Linq;
using NationalWasteExchange.Data;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Shared order lifecycle rules: status history, stock release and automatic
    /// expiry of pending orders that a producer never answers.
    /// </summary>
    public static class OrderLifecycleHelper
    {
        public const int PendingExpiryHours = 168; // 7 days

        public static void AddHistory(ApplicationDbContext db, int orderId, string status,
            string note, int? changedByUserId)
        {
            if (db == null || orderId <= 0) return;
            try
            {
                db.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = orderId,
                    Status = status,
                    Note = note,
                    ChangedByUserId = changedByUserId,
                    CreatedAt = DateTime.Now
                });
            }
            catch
            {
            }
        }

        /// <summary>
        /// Returns the stock reserved by an order to its listing. Mirrors the
        /// rules used by cancel/reject so every release path behaves the same.
        /// </summary>
        public static void ReturnReservedStock(ApplicationDbContext db, Order order)
        {
            if (db == null || order == null) return;
            var listing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
            if (listing == null) return;

            if (string.Equals(listing.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                listing.Quantity = order.RequestedQuantity > 0 ? order.RequestedQuantity : 0.01m;
                listing.Status = "Approved";
            }
            else
            {
                listing.Quantity = listing.Quantity + order.RequestedQuantity;
            }
        }

        /// <summary>
        /// Expires pending orders older than <see cref="PendingExpiryHours"/>,
        /// releases their stock and notifies both sides. Safe to call on every
        /// dashboard/orders request; it only touches rows that need it.
        /// </summary>
        public static int ExpireStalePendingOrders(ApplicationDbContext db)
        {
            if (db == null) return 0;

            int expired = 0;
            try
            {
                DateTime now = DateTime.Now;
                DateTime cutoff = now.AddHours(-PendingExpiryHours);

                var stale = db.Orders
                    .Where(o => o.Status == "Pending"
                                && ((o.ExpiresAt == null && o.CreatedAt < cutoff)
                                    || (o.ExpiresAt != null && o.ExpiresAt < now)))
                    .ToList();

                if (stale.Count == 0)
                {
                    return 0;
                }

                var listingIds = stale.Select(o => o.ProductID).Distinct().ToList();
                var listings = db.WasteListings
                    .Where(l => listingIds.Contains(l.Id))
                    .ToDictionary(l => l.Id, l => l);

                foreach (var order in stale)
                {
                    order.Status = "Expired";
                    order.CancelledAt = now;
                    if (string.Equals(order.PaymentStatus, "Unpaid", StringComparison.OrdinalIgnoreCase)
                        || string.IsNullOrEmpty(order.PaymentStatus))
                    {
                        order.PaymentStatus = "Cancelled";
                    }

                    // Release the reservation directly from the pre-loaded map.
                    WasteListing listing;
                    if (listings.TryGetValue(order.ProductID, out listing))
                    {
                        if (string.Equals(listing.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                        {
                            listing.Quantity = order.RequestedQuantity > 0 ? order.RequestedQuantity : 0.01m;
                            listing.Status = "Approved";
                        }
                        else
                        {
                            listing.Quantity = listing.Quantity + order.RequestedQuantity;
                        }
                    }

                    AddHistory(db, order.OrderID, "Expired",
                        "No response from the producer within " + (PendingExpiryHours / 24) + " days.",
                        null);
                    expired++;
                }

                db.SaveChanges();

                // Notify after the main save so the ids/history are consistent.
                foreach (var order in stale)
                {
                    WasteListing listing;
                    listings.TryGetValue(order.ProductID, out listing);

                    int producerUserId = listing != null ? listing.UserId : 0;
                    if (order.UserId > 0)
                    {
                        NotificationHelper.Notify(db, order.UserId, "Order",
                            "Order expired",
                            "Order #" + order.OrderID + " (" + order.ProductName + ") expired because the producer did not respond in time. Your stock reservation was released.",
                            "/Recycler/MyOrders");
                    }
                    if (producerUserId > 0)
                    {
                        NotificationHelper.Notify(db, producerUserId, "Order",
                            "Order expired",
                            "Order #" + order.OrderID + " (" + order.ProductName + ") expired without a response. The reserved stock is available again.",
                            "/WasteProducer/Orders");
                    }
                }
            }
            catch
            {
                // Lifecycle housekeeping must never break a page load.
            }

            return expired;
        }
    }
}
