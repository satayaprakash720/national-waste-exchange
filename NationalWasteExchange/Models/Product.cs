using System;

namespace NationalWasteExchange.Models
{
    public class Product
    {
        
        public int ProductID { get; set; }

        
        public string ProductName { get; set; }

        
        public string Category { get; set; }

        
        public string Description { get; set; }

        
        public string Quantity { get; set; }

        public string Location { get; set; }

        
        public decimal Price { get; set; }

        
        public string SellerName { get; set; }
    }
}