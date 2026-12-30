using System;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// A marketplace search saved for a signed-in user so the category/search
    /// filter can show recent searches across devices.
    /// </summary>
    public class RecentSearch
    {
        public int Id { get; set; }
        public int UserId { get; set; }

        /// <summary>Free-text query. May be empty when only a category was chosen.</summary>
        public string Query { get; set; }

        /// <summary>Category value used by the filter. Empty means "All Categories".</summary>
        public string Category { get; set; }

        public DateTime LastUsedAt { get; set; }
    }
}
