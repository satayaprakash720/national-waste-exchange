using System;
using System.ComponentModel.DataAnnotations;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// One payment method configured by a producer (KBZ Pay, CB Pay, Wave Money,
    /// AYA Pay, MMQR or Bank Transfer). The producer can enable each method and
    /// upload their own QR code image, which is then shown to recyclers at checkout.
    /// </summary>
    public class ProducerPaymentMethod
    {
        public int Id { get; set; }

        [Required]
        public int ProducerUserId { get; set; }

        [Required]
        [StringLength(30)]
        public string Method { get; set; }

        [StringLength(100)]
        public string AccountName { get; set; }

        [StringLength(60)]
        public string AccountNumber { get; set; }

        [StringLength(300)]
        public string QrImagePath { get; set; }

        public bool IsEnabled { get; set; }

        public DateTime UpdatedAt { get; set; }

        public ProducerPaymentMethod()
        {
            UpdatedAt = DateTime.Now;
        }
    }
}
