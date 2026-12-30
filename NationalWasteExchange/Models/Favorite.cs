using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// A listing a recycler saved to their watchlist. Unique per (user, listing)
    /// is enforced by the controller, not the database, to keep upgrades simple.
    /// </summary>
    [Table("Favorites")]
    public class Favorite
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        public int ListingId { get; set; }

        public DateTime CreatedAt { get; set; }

        public Favorite()
        {
            CreatedAt = DateTime.Now;
        }
    }
}
