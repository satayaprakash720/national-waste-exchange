using System.Collections.Generic;

namespace NationalWasteExchange.ViewModels
{
    public class WasteListingItem
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public decimal Quantity { get; set; }
        public string Unit { get; set; }
        public decimal PricePerUnit { get; set; }
        public string Location { get; set; }
        public string ProducerName { get; set; }
        public string BusinessName { get; set; }
        public string BusinessAddress { get; set; }
        public string BusinessCity { get; set; }
        public string BusinessRegion { get; set; }
        public string Status { get; set; }
        public string Description { get; set; }
        public string ImageUrl { get; set; }
        public string ImagePath { get; set; }
        public string ProducerEmail { get; set; }

        // Favourites and distance for the filter UI.
        public bool IsFavorite { get; set; }
        public double DistanceKm { get; set; }
        public bool HasCoordinates { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }

        // Real demand signals used by the homepage "featured" ranking.
        // These are read from Orders / ExchangeRequests, never invented.
        public int CompletedOrders { get; set; }
        public int ActiveOrders { get; set; }
        public int RequestCount { get; set; }

        public int PopularOrderCount
        {
            get { return CompletedOrders + ActiveOrders; }
        }
    }

    public class MarketplaceViewModel
    {
        // Constructor initialization for older C# compilers
        public MarketplaceViewModel()
        {
            Listings = new List<WasteListingItem>();
            FeaturedListings = new List<WasteListingItem>();
        }

        public string SearchQuery { get; set; }
        public string SelectedCategory { get; set; }
        public List<WasteListingItem> Listings { get; set; }

        // Marketplace filters
        public int? MaxDistanceKm { get; set; }

        // Distance filter state. The UI uses these to explain what happened
        // when a visitor asks for "within X km" but cannot be located.
        public bool IsUserLoggedIn { get; set; }
        public bool HasUserLocation { get; set; }
        public bool DistanceFilterRequested { get; set; }
        public bool DistanceFilterApplied { get; set; }
        public string UserLocationName { get; set; }
        public string DistanceFilterMessage { get; set; }

        // Homepage-only selection ranked by real popularity / customer interest.
        public List<WasteListingItem> FeaturedListings { get; set; }

        // Paging
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    }
}