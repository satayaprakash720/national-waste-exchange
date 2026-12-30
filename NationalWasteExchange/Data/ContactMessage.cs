using System;

namespace NationalWasteExchange.Models
{
    public class ContactMessage
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Subject { get; set; }
        public string Message { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsRead { get; set; }

        // Account that submitted the message (null for older/legacy rows). This
        // lets an admin reply reach the right user even if they typed a phone
        // number instead of an email address.
        public int? UserId { get; set; }

        // Admin reply to this inquiry. Reply text is kept for the admin UI,
        // RepliedAt/RepliedByUserId record when and by whom it was answered.
        public string Reply { get; set; }
        public DateTime? RepliedAt { get; set; }
        public int? RepliedByUserId { get; set; }
    }
}