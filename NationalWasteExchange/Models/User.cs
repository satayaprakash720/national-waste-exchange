using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    public class User
    {
        [Key]
        public int UserId { get; set; }

        [Required]
        [StringLength(255)]
        public string PasswordHash { get; set; }

        [Required]
        [StringLength(20)]
        public string Role { get; set; } // Admin, Producer, Recycler

        [Required]
        [StringLength(100)]
        [EmailAddress]
        [Index("UX_Users_Email", IsUnique = true)]
        public string Email { get; set; }

        [StringLength(20)]
        public string PhoneNumber { get; set; }

        public bool IsActive { get; set; }

        public DateTime CreatedDate { get; set; }

        public string FullName { get; set; }
        public string CompanyName { get; set; }

        [NotMapped] // Prevents EF from querying a 'Status' column in SQL Server
        public string Status { get; set; }

        // Navigation Properties
        public virtual BusinessProfile BusinessProfile { get; set; }
        public virtual ICollection<WasteListing> WasteListings { get; set; }

        public User()
        {
            IsActive = true;
            Status = "Active";
            CreatedDate = DateTime.Now;
            WasteListings = new HashSet<WasteListing>();
        }
    }
}