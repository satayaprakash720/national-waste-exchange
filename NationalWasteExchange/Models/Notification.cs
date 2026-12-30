using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// A persistent in-app notification. Rows are written by the controllers when
    /// something happens that the user needs to know about (order placed, payment
    /// confirmed, listing approved, new message, verification result, ...).
    /// </summary>
    [Table("Notifications")]
    public class Notification
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        [StringLength(40)]
        public string Type { get; set; } // Order, Payment, Listing, Message, Verification, System

        [StringLength(150)]
        public string Title { get; set; }

        [StringLength(500)]
        public string Message { get; set; }

        [StringLength(300)]
        public string Url { get; set; }

        public bool IsRead { get; set; }

        public DateTime CreatedAt { get; set; }

        public Notification()
        {
            CreatedAt = DateTime.Now;
        }
    }
}
