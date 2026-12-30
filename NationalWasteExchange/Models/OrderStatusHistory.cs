using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// Append-only timeline of an order's status changes, so both parties can see
    /// exactly what happened and when.
    /// </summary>
    [Table("OrderStatusHistories")]
    public class OrderStatusHistory
    {
        [Key]
        public int Id { get; set; }

        public int OrderId { get; set; }

        [StringLength(40)]
        public string Status { get; set; }

        [StringLength(300)]
        public string Note { get; set; }

        public int? ChangedByUserId { get; set; }

        public DateTime CreatedAt { get; set; }

        public OrderStatusHistory()
        {
            CreatedAt = DateTime.Now;
        }
    }
}
