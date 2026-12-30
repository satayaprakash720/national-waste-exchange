using System;
using System.Collections.Generic;

namespace NationalWasteExchange.ViewModels
{
    public class RecyclerDashboardViewModel
    {
        public string BusinessName { get; set; }
        public int AvailableListingsCount { get; set; }
        public int PendingRequestsCount { get; set; }
        public int CompletedOrdersCount { get; set; }
        public int PaidPendingCount { get; set; }
        public int AwaitingPaymentCount { get; set; }
        public int CancellableCount { get; set; }
        public int ConfirmReceiptCount { get; set; }
        public int TrustScore { get; set; }

        // Lifetime totals across every order this recycler has ever placed.
        public int TotalOrdersCount { get; set; }
        public decimal TotalSpent { get; set; }
        public decimal TotalQuantityPurchased { get; set; }

        // Supporting tables shown under the metric cards.
        public List<RecyclerDashboardOrder> RecentOrders { get; set; }

        // Orders the producer has accepted but the recycler has not paid for yet.
        // These are the ones that block progress, so they get their own panel.
        public List<RecyclerDashboardOrder> OrdersAwaitingPayment { get; set; }

        // Orders still waiting on the producer. Nothing has been committed yet, so the
        // recycler can still cancel these from the dashboard.
        public List<RecyclerDashboardOrder> CancellableOrders { get; set; }

        // Orders the producer has handed over. The recycler has to confirm receipt
        // before the order closes, so these are the ones waiting on them.
        public List<RecyclerDashboardOrder> OrdersToConfirm { get; set; }

        public RecyclerDashboardViewModel()
        {
            RecentOrders = new List<RecyclerDashboardOrder>();
            OrdersAwaitingPayment = new List<RecyclerDashboardOrder>();
            CancellableOrders = new List<RecyclerDashboardOrder>();
            OrdersToConfirm = new List<RecyclerDashboardOrder>();
        }
    }

    // One row in the dashboard's "Recent Orders" table.
    public class RecyclerDashboardOrder
    {
        public int OrderID { get; set; }
        public string ProductName { get; set; }
        public decimal RequestedQuantity { get; set; }
        public string Unit { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; }
        public string PaymentStatus { get; set; }
        public DateTime OrderDate { get; set; }
    }

    // One row in the dashboard's "Newly Listed Waste" table.
    public class RecyclerDashboardListing
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public decimal Quantity { get; set; }
        public string Unit { get; set; }
        public decimal PricePerUnit { get; set; }
        public string ProducerName { get; set; }
        public string City { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}