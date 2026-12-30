using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// A private conversation between a waste producer and a recycler, optionally
    /// anchored to a listing or an order.
    /// </summary>
    [Table("MessageThreads")]
    public class MessageThread
    {
        [Key]
        public int Id { get; set; }

        public int? ListingId { get; set; }

        public int? OrderId { get; set; }

        public int ProducerUserId { get; set; }

        public int RecyclerUserId { get; set; }

        [StringLength(200)]
        public string Subject { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime LastMessageAt { get; set; }

        public virtual ICollection<Message> Messages { get; set; }

        public MessageThread()
        {
            Messages = new HashSet<Message>();
            CreatedAt = DateTime.Now;
            LastMessageAt = DateTime.Now;
        }
    }

    [Table("Messages")]
    public class Message
    {
        [Key]
        public int Id { get; set; }

        public int ThreadId { get; set; }

        [ForeignKey("ThreadId")]
        public virtual MessageThread Thread { get; set; }

        public int SenderUserId { get; set; }

        [Required]
        [StringLength(2000)]
        public string Body { get; set; }

        public bool IsRead { get; set; }

        public DateTime CreatedAt { get; set; }

        public Message()
        {
            CreatedAt = DateTime.Now;
        }
    }
}
