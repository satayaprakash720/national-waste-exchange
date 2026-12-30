using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    public class BusinessProfile
    {
        [Key, ForeignKey("User")]
        public int UserId { get; set; }

        [Required]
        [StringLength(150)]
        public string BusinessName { get; set; }

        [StringLength(50)]
        public string RegistrationNumber { get; set; }

        [Required]
        [StringLength(250)]
        public string Address { get; set; }

        [Required]
        [StringLength(100)]
        public string City { get; set; }

        [Required]
        [StringLength(100)]
        public string Region { get; set; }

        [Required]
        public double Latitude { get; set; }

        [Required]
        public double Longitude { get; set; }

        [StringLength(500)]
        public string Description { get; set; }

        [StringLength(100)]
        public string ContactPerson { get; set; }

        [StringLength(300)]
        public string ProfileImagePath { get; set; }

        public DateTime CreatedDate { get; set; }

        // Navigation Property (Declared once)
        public virtual User User { get; set; }

        public BusinessProfile()
        {
            CreatedDate = DateTime.Now;
        }
    }
}