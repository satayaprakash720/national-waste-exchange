using System;

namespace NationalWasteExchange.ViewModels
{
    public class ExchangeRequestItem
    {
        public int Id { get; set; }

        // ADD THIS MISSING PROPERTY:
        public int ListingId { get; set; }

        public string ListingTitle { get; set; }
        public string ProducerName { get; set; }
        public string BuyerName { get; set; }
        public double RequestedQuantity { get; set; }
        public decimal OfferedPricePerUnit { get; set; }
        public decimal TotalAmount { get; set; }
        public string Notes { get; set; }
        public string Status { get; set; }
        public DateTime RequestDate { get; set; }

        // ---- Transaction state machine (escrow/simulated + delivery) ----
        // PaymentStatus: Requested | PaymentPending | Paid | Held | Released
        public string PaymentStatus { get; set; }

        // DeliveryStatus: Pending | ReadyForPickup | InTransit | Delivered | Confirmed
        public string DeliveryStatus { get; set; }

        // Rating left by the recycler on the completed transaction (0 = not rated)
        public int Rating { get; set; }

        public string RatingComment { get; set; }

        // Rating the producer leaves in return on the recycler (0 = not rated)
        public int ProducerRating { get; set; }

        public string ProducerRatingComment { get; set; }

        // Optional photo proof uploaded by the recycler when confirming receipt
        public string ReceiptImagePath { get; set; }

        public DateTime LastUpdated { get; set; }
    }
}
