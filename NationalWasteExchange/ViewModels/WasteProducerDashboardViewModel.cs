using System;
using System.Collections.Generic;

namespace NationalWasteExchange.ViewModels
{
    public class WasteProducerDashboardViewModel
    {
        public string BusinessName { get; set; }
        public int TotalListingsCount { get; set; }
        public int ActivePickupsCount { get; set; }
        public int ApprovedProductsCount { get; set; }
        public int PendingProductsCount { get; set; }
        public int CompletedPickupsCount { get; set; }
        public int PendingOrdersCount { get; set; }
        // Orders where the recycler has paid and uploaded a receipt that the
        // producer still has to confirm by clicking "Received".
        public List<ReceiptAwaitingItem> ReceiptsAwaitingConfirmation { get; set; }
        // Money is in, but the producer has not yet delivered the waste. These are
        // the orders the producer still has to finish by hand.
        public List<ReceiptAwaitingItem> ReadyToDeliver { get; set; }
        public decimal TotalWasteDivertedKg { get; set; }

        public int TrustScore { get; set; }

        public List<RecentActivityItem> RecentActivities { get; set; }

        // Initial series rendered by the Sales & Income Analytics chart.
        public ProducerAnalyticsViewModel Analytics { get; set; }

        public WasteProducerDashboardViewModel()
        {
            RecentActivities = new List<RecentActivityItem>();
            ReceiptsAwaitingConfirmation = new List<ReceiptAwaitingItem>();
            ReadyToDeliver = new List<ReceiptAwaitingItem>();
        }
    }

    // One row in the "Payment Received - Confirm" panel.
    public class ReceiptAwaitingItem
    {
        public int OrderId { get; set; }
        public string BuyerName { get; set; }
        public string ProductName { get; set; }
        public decimal TotalAmount { get; set; }
        public string PaymentMethod { get; set; }
        public string ReceiptImagePath { get; set; }
        public DateTime OrderDate { get; set; }
    }

    public class RecentActivityItem
    {
        public int Id { get; set; }
        public int ListingId { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Status { get; set; }
        public DateTime Date { get; set; }
    }
}