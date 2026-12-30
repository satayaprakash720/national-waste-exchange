using System.Data.Entity;

using NationalWasteExchange.Models;
using NationalWasteExchange.ViewModels;
namespace NationalWasteExchange.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext()
            : base("name=ApplicationDbContext")
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<BusinessProfile> BusinessProfiles { get; set; }
        public DbSet<WasteCategory> WasteCategories { get; set; }
        public DbSet<WasteListing> WasteListings { get; set; }
        
        public DbSet<WasteUnit> WasteUnits { get; set; }
        public DbSet<ExchangeRequestItem> ExchangeRequests { get; set; }
        public DbSet<NationalWasteExchange.Models.Order> Orders { get; set; }
        public DbSet<ContactMessage> ContactMessages { get; set; }
        public DbSet<SystemSetting> SystemSettings { get; set; }

        // --- Platform features ---
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
        public DbSet<MessageThread> MessageThreads { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Favorite> Favorites { get; set; }
        public DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }
        public DbSet<RecentSearch> RecentSearches { get; set; }
        public DbSet<CompanyVerification> CompanyVerifications { get; set; }
        public DbSet<CompanyVerificationHistory> CompanyVerificationHistories { get; set; }

        // Producer payment methods + uploaded QR codes shown at recycler checkout.
        public DbSet<ProducerPaymentMethod> ProducerPaymentMethods { get; set; }
        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
        }
    }
}