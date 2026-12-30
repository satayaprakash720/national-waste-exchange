using System;
using System.Collections.Generic;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.ViewModels
{
    public class MessageThreadItem
    {
        public int ThreadId { get; set; }
        public string Subject { get; set; }
        public string OtherUserName { get; set; }
        public string ListingTitle { get; set; }
        public string LastMessagePreview { get; set; }
        public DateTime LastMessageAt { get; set; }
        public int UnreadCount { get; set; }

        /// <summary>
        /// Support, Order, Listing or Direct. Admins use this to tell the
        /// different kinds of conversation apart in the shared inbox.
        /// </summary>
        public string ConversationType { get; set; }
    }

    public class BuyerContactItem
    {
        public int UserId { get; set; }
        public string Name { get; set; }
        public int OrderCount { get; set; }
    }

    /// <summary>
    /// A person the signed-in user can start a real conversation with.
    /// </summary>
    public class MessageRecipientItem
    {
        public int UserId { get; set; }
        public string Name { get; set; }
        public string Role { get; set; }
    }

    public class CategoryReportRow
    {
        public string Category { get; set; }
        public decimal Quantity { get; set; }
        public decimal Revenue { get; set; }
        public int Orders { get; set; }
    }

    public class MonthlyReportRow
    {
        public string Month { get; set; }
        public decimal Quantity { get; set; }
        public decimal Revenue { get; set; }
        public int Orders { get; set; }
    }

    public class BuyerReportRow
    {
        public string Buyer { get; set; }
        public int Orders { get; set; }
        public decimal Total { get; set; }
    }

    public class ReportViewModel
    {
        public ReportViewModel()
        {
            ByCategory = new List<CategoryReportRow>();
            Monthly = new List<MonthlyReportRow>();
            TopBuyers = new List<BuyerReportRow>();
            RecentOrders = new List<Order>();
        }

        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public bool IsAdmin { get; set; }

        public int TotalOrders { get; set; }
        public int CompletedOrders { get; set; }
        public int PendingOrders { get; set; }
        public int CancelledOrders { get; set; }

        public decimal Revenue { get; set; }
        public decimal TotalQuantity { get; set; }
        public decimal AverageOrderValue { get; set; }

        public List<CategoryReportRow> ByCategory { get; set; }
        public List<MonthlyReportRow> Monthly { get; set; }
        public List<BuyerReportRow> TopBuyers { get; set; }
        public List<Order> RecentOrders { get; set; }
    }
}
