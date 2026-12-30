using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// One-time password reset token. Only a SHA-256 hash of the token is stored,
    /// so a database leak cannot be used to reset accounts. Tokens expire after
    /// one hour and are invalidated as soon as they are used.
    /// </summary>
    [Table("PasswordResetTokens")]
    public class PasswordResetToken
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        [Required]
        [StringLength(64)]
        public string TokenHash { get; set; }

        public DateTime ExpiresAt { get; set; }

        public DateTime? UsedAt { get; set; }

        public DateTime CreatedAt { get; set; }

        public PasswordResetToken()
        {
            CreatedAt = DateTime.Now;
        }
    }
}
