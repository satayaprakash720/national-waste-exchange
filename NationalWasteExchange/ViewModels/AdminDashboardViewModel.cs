using System.Collections.Generic;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int TotalWasteProducers { get; set; }
        public int TotalRecyclers { get; set; }
        public int TotalHomeWasteProducers { get; set; }
        public int TotalListings { get; set; }
        public int PendingOrders { get; set; }
        public int OrdersInEscrow { get; set; }

        public List<User> RecentUsers { get; set; }
        public List<WasteListing> RecentListings { get; set; }
    }
}