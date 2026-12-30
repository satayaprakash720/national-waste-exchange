using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    [Table("WasteListings")]
    public class WasteListing
    {
        public WasteListing()
        {
            Status = "Pending";
            CreatedAt = DateTime.Now;
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        // Session will populate this in the controller before saving
        public int UserId { get; set; }

        [Required(ErrorMessage = "Title is required")]
        [StringLength(150, ErrorMessage = "Title cannot exceed 150 characters")]
        public string Title { get; set; }

        [Required(ErrorMessage = "Waste Category is required")]
        [Display(Name = "Waste Category")]
        public int WasteCategoryId { get; set; }

        [ForeignKey("WasteCategoryId")]
        public virtual WasteCategory WasteCategory { get; set; }

        [StringLength(50)]
        public string Category { get; set; }

        [Required(ErrorMessage = "Quantity is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Quantity must be greater than zero")]
        public decimal Quantity { get; set; }

        [Required(ErrorMessage = "Unit of measurement is required")]
        [StringLength(20, ErrorMessage = "Unit cannot exceed 20 characters")]
        public string Unit { get; set; }

        [Required(ErrorMessage = "Price per unit is required")]
        [Range(0, double.MaxValue, ErrorMessage = "Price cannot be negative")]
        [Display(Name = "Price Per Unit (MMK)")]
        public decimal PricePerUnit { get; set; }

        [Required(ErrorMessage = "Location is required")]
        [StringLength(200, ErrorMessage = "Location cannot exceed 200 characters")]
        public string Location { get; set; }

        [Display(Name = "Producer Name")]
        [StringLength(100, ErrorMessage = "Producer Name cannot exceed 100 characters")]
        public string ProducerName { get; set; }

        [StringLength(20)]
        public string Status { get; set; }

        [StringLength(500)]
        [Display(Name = "Rejection Reason")]
        [DataType(DataType.MultilineText)]
        public string RejectionReason { get; set; }

        [DataType(DataType.MultilineText)]
        public string Description { get; set; }

        [Display(Name = "Image Path")]
        [StringLength(255)]
        public string ImagePath { get; set; }

        [DataType(DataType.DateTime)]
        public DateTime CreatedAt { get; set; }
        public string ImageUrl { get; set; }

        // --- Geo & availability enhancements ---
        [StringLength(100)]
        [Display(Name = "Waste Subtype")]
        public string Subtype { get; set; }

        [Display(Name = "Pickup Latitude")]
        public double Latitude { get; set; }

        [Display(Name = "Pickup Longitude")]
        public double Longitude { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Available Date")]
        public DateTime? AvailableDate { get; set; }
      
}
       
    }




