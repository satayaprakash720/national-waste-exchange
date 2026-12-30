using System.Collections.Generic;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.ViewModels
{
    public class RecyclerBrowseItem
    {
        public WasteListing Listing { get; set; }
        public double DistanceKm { get; set; }
        public int MatchScore { get; set; }
        public string ProducerBusinessName { get; set; }
    }

    public class RecyclerBrowseViewModel
    {
        public RecyclerBrowseViewModel()
        {
            Items = new List<RecyclerBrowseItem>();
            Categories = new List<string>();
        }

        public List<RecyclerBrowseItem> Items { get; set; }
        public List<string> Categories { get; set; }

        public string SearchQuery { get; set; }
        public string SelectedCategory { get; set; }
        public string SortBy { get; set; } // distance | newest | price
        public double? MaxDistanceKm { get; set; }

        public bool HasLocation { get; set; }
    }
}
