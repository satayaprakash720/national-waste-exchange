using System;
using System.ComponentModel.DataAnnotations;

namespace NationalWasteExchange.Models
{
    public class Order
    {
        
        public int OrderID { get; set; }
        public int UserId { get; set; }
        
        
        public int ProductID { get; set; }
        public string ProductName { get; set; }

        
        public decimal Price { get; set; }

        
        public string BuyerName { get; set; }
        public string BuyerPhone { get; set; }
        public string DeliveryAddress { get; set; }

        
        public DateTime OrderDate { get; set; }
        public string Status { get; set; }



        public decimal TotalAmount { get; set; }
        public decimal RequestedQuantity { get; set; }

        // Unit of measurement copied from the listing when the order is placed
        // (kg, ton, piece, pcs...). Stored with the order so historical records
        // keep the unit that was valid at the time of purchase.
        [StringLength(20)]
        public string Unit { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Notes { get; set; }

        public string PaymentMethod { get; set; }
        public decimal AvailableQuantity { get; set; }

        // Payment / transaction state: Unpaid | Paid | Confirmed
        public string PaymentStatus { get; set; }

        // Proof-of-payment image uploaded by the buyer (receipt / transfer picture).
        public string ReceiptImagePath { get; set; }

        // --- Order lifecycle hardening ---
        // Pending orders that nobody accepts expire automatically after this time.
        public DateTime? ExpiresAt { get; set; }

        // None | Open | Resolved
        [StringLength(20)]
        public string DisputeStatus { get; set; }

        [StringLength(500)]
        public string DisputeReason { get; set; }

        public DateTime? CancelledAt { get; set; }

        public DateTime? RefundedAt { get; set; }

    }

    // Lightweight producer/seller card for the recycler's My Orders table,
    // so the buyer can see who owns the listing they ordered from.
    public class OrderProducerInfo
    {
        public int UserId { get; set; }
        public string DisplayName { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string Location { get; set; }
    }
}