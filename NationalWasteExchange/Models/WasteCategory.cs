using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NationalWasteExchange.Models
{
    public class WasteCategory
    {
        [Key]
        public int WasteCategoryId { get; set; }

        [Required]
        [StringLength(100)]
        public string CategoryName { get; set; }

        [StringLength(250)]
        public string Description { get; set; }

        public bool IsActive { get; set; }

        // Navigation Property
        public virtual ICollection<WasteListing> WasteListings { get; set; }

        public WasteCategory()
        {
            IsActive = true;
            WasteListings = new HashSet<WasteListing>();
        }
    }
}