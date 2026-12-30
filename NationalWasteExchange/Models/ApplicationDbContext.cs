using System.Data.Entity;

namespace NationalWasteExchange.Models
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext()
            : base("name=ApplicationDbContext")
        {
        }

        public DbSet<WasteListing> WasteListings { get; set; }
        public DbSet<ContactMessage> ContactMessages { get; set; }
    }
}