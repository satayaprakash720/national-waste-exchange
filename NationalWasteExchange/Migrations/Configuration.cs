namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity;
    using System.Data.Entity.Migrations;
    using System.Linq;

    public sealed class Configuration : DbMigrationsConfiguration<NationalWasteExchange.Data.ApplicationDbContext>
    {
        public Configuration()
        {
            AutomaticMigrationsEnabled = false;
            AutomaticMigrationDataLossAllowed = true;
            ContextKey = "NationalWasteExchange.Data.ApplicationDbContext";
        }

protected override void Seed(NationalWasteExchange.Data.ApplicationDbContext context)
        {
            SeedCategories(context);
            SeedUnits(context);
            //SeedUsers(context);
        }

        private void SeedCategories(NationalWasteExchange.Data.ApplicationDbContext context)
        {
            var categories = new[]
            {
                new Models.WasteCategory { CategoryName = "Plastic", Description = "PET, HDPE, PP, and other plastics", IsActive = true },
                new Models.WasteCategory { CategoryName = "Paper", Description = "Cardboard, office paper, newspaper", IsActive = true },
                new Models.WasteCategory { CategoryName = "Wood", Description = "Wood scrap, sawdust, timber offcuts", IsActive = true },
                new Models.WasteCategory { CategoryName = "Textile", Description = "Textile scrap, fabric waste", IsActive = true },
                new Models.WasteCategory { CategoryName = "Agricultural", Description = "Rice husk, rice bran, crop residue", IsActive = true },
                new Models.WasteCategory { CategoryName = "Organic", Description = "Food waste, organic residue", IsActive = true },
                new Models.WasteCategory { CategoryName = "Metal", Description = "Ferrous and non-ferrous scrap metal", IsActive = true }
            };

            foreach (var c in categories)
            {
                if (!context.WasteCategories.Any(x => x.CategoryName == c.CategoryName))
                {
                    context.WasteCategories.Add(c);
                }
            }
            context.SaveChanges();
        }

        private void SeedUnits(NationalWasteExchange.Data.ApplicationDbContext context)
        {
            var units = new[]
            {
                new Models.WasteUnit { UnitName = "kg", IsActive = true },
                new Models.WasteUnit { UnitName = "pcs", IsActive = true },
                new Models.WasteUnit { UnitName = "litre", IsActive = true },
                new Models.WasteUnit { UnitName = "ton", IsActive = true },
                new Models.WasteUnit { UnitName = "bag", IsActive = true },
                new Models.WasteUnit { UnitName = "m", IsActive = true }
            };

            foreach (var u in units)
            {
                if (!context.WasteUnits.Any(x => x.UnitName == u.UnitName))
                {
                    context.WasteUnits.Add(u);
                }
            }
            context.SaveChanges();
        }

        private void SeedUsers(NationalWasteExchange.Data.ApplicationDbContext context)
        {
            if (!context.Users.Any(u => u.Email == "admin@nationalwasteexchange.com"))
            {
                var admin = new Models.User
                {
                    PasswordHash = Helpers.PasswordHasher.HashPassword("admin123"),
                    Email = "admin@nationalwasteexchange.com",
                    PhoneNumber = "09-000000001",
                    Role = "Admin",
                    IsActive = true,
                    FullName = "System Administrator",
                    CreatedDate = DateTime.Now
                };
                context.Users.Add(admin);
                context.SaveChanges();

                if (!context.BusinessProfiles.Any(b => b.UserId == admin.UserId))
                {
                    context.BusinessProfiles.Add(new Models.BusinessProfile
                    {
                        UserId = admin.UserId,
                        BusinessName = "Waste Exchange Admin",
                        Address = "Head Office",
                        City = "Yangon",
                        Region = "Yangon",
                        CreatedDate = DateTime.Now
                    });
                    context.SaveChanges();
                }
            }
        }
    }
}
