using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using NationalWasteExchange.Helpers;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.Data
{
    public class DbInitializer : CreateDatabaseIfNotExists<ApplicationDbContext>
    {
        protected override void Seed(ApplicationDbContext context)
        {
            // --- Waste Categories ---
            var categories = new List<WasteCategory>
            {
                new WasteCategory { CategoryName = "Plastic", Description = "PET, HDPE, PP, and other plastics", IsActive = true },
                new WasteCategory { CategoryName = "Paper", Description = "Cardboard, office paper, newspaper", IsActive = true },
                new WasteCategory { CategoryName = "Wood", Description = "Wood scrap, sawdust, timber offcuts", IsActive = true },
                new WasteCategory { CategoryName = "Textile", Description = "Textile scrap, fabric waste", IsActive = true },
                new WasteCategory { CategoryName = "Agricultural", Description = "Rice husk, rice bran, crop residue", IsActive = true },
                new WasteCategory { CategoryName = "Organic", Description = "Food waste, organic residue", IsActive = true },
                new WasteCategory { CategoryName = "Metal", Description = "Ferrous and non-ferrous scrap metal", IsActive = true }
            };

            categories.ForEach(c => context.WasteCategories.Add(c));
            context.SaveChanges();

            // --- Waste Units ---
            var units = new List<WasteUnit>
            {
                new WasteUnit { UnitName = "kg", IsActive = true },
                new WasteUnit { UnitName = "pcs", IsActive = true },
                new WasteUnit { UnitName = "litre", IsActive = true },
                new WasteUnit { UnitName = "ton", IsActive = true },
                new WasteUnit { UnitName = "bag", IsActive = true }
            };

            if (!context.WasteUnits.Any())
            {
                units.ForEach(u => context.WasteUnits.Add(u));
                context.SaveChanges();
            }

            // --- Users ---
            var admin = new User
            {
                PasswordHash = PasswordHasher.HashPassword("admin123"),
                Email = "admin@nationalwasteexchange.com",
                PhoneNumber = "09-000000001",
                Role = "Admin",
                IsActive = true,
                FullName = "System Administrator",
                CreatedDate = DateTime.Now
            };

            context.Users.Add(admin);
            context.SaveChanges();
            context.BusinessProfiles.Add(new BusinessProfile
            {
                UserId = admin.UserId,
                BusinessName = "Waste Exchange Admin",
                Address = "Head Office",
                City = "Yangon",
                Region = "Yangon",
                CreatedDate = DateTime.Now
            });

            // Demo Producer
            var demoProducer = new User
            {
                PasswordHash = PasswordHasher.HashPassword("demo123"),
                Email = "demo@producer.com",
                PhoneNumber = "09-000000002",
                Role = "Producer",
                IsActive = true,
                FullName = "Demo Producer",
                CreatedDate = DateTime.Now
            };

            context.Users.Add(demoProducer);
            context.SaveChanges();
            context.BusinessProfiles.Add(new BusinessProfile
            {
                UserId = demoProducer.UserId,
                BusinessName = "Demo Producer Company",
                Address = "Industrial Zone",
                City = "Hlaing Tharyar",
                Region = "Yangon",
                CreatedDate = DateTime.Now
            });
            context.SaveChanges();

            // --- Sample Listings (linked to demo producer) ---
            var metal = categories.Find(c => c.CategoryName == "Metal");
            var plastic = categories.Find(c => c.CategoryName == "Plastic");
            var wood = categories.Find(c => c.CategoryName == "Wood");
            var paper = categories.Find(c => c.CategoryName == "Paper");

            var listings = new List<WasteListing>
            {
                new WasteListing {
                    UserId = demoProducer.UserId,
                    Title = "Industrial Scrap Metal (Copper/Brass)",
                    WasteCategoryId = metal.WasteCategoryId,
                    Category = "Metal",
                    Quantity = 500m,
                    Unit = "kg",
                    PricePerUnit = 4.50m,
                    Location = "Industrial Zone A, Hlaing Tharyar",
                    ProducerName = "Apex Manufacturing Co.",
                    Status = "Available",
                    ImageUrl = "https://images.unsplash.com/photo-1558618666-fcd25c85cd64?auto=format&fit=crop&w=600&q=80",
                    CreatedAt = DateTime.Now
                },
                new WasteListing {
                    UserId = demoProducer.UserId,
                    Title = "Clean Polyethylene Plastic Pellets",
                    WasteCategoryId = plastic.WasteCategoryId,
                    Category = "Plastic",
                    Quantity = 1200m,
                    Unit = "kg",
                    PricePerUnit = 1.20m,
                    Location = "District 4, Mingalardon",
                    ProducerName = "EcoPack Myanmar Ltd.",
                    Status = "Available",
                    ImageUrl = "https://images.unsplash.com/photo-1605600659873-d808a13e4d2a?auto=format&fit=crop&w=600&q=80",
                    CreatedAt = DateTime.Now
                },
                new WasteListing {
                    UserId = demoProducer.UserId,
                    Title = "Untreated Pine Wood Pallets",
                    WasteCategoryId = wood.WasteCategoryId,
                    Category = "Wood",
                    Quantity = 150m,
                    Unit = "pcs",
                    PricePerUnit = 3.00m,
                    Location = "Logistics Hub B, Shwe Lin Ban",
                    ProducerName = "Global Forwarding Services",
                    Status = "Available",
                    ImageUrl = "https://images.unsplash.com/photo-1546484475-7f7bd55792da?auto=format&fit=crop&w=600&q=80",
                    CreatedAt = DateTime.Now
                },
                new WasteListing {
                    UserId = demoProducer.UserId,
                    Title = "Recycled Cardboard Sheets (B-Grade)",
                    WasteCategoryId = paper.WasteCategoryId,
                    Category = "Paper",
                    Quantity = 3000m,
                    Unit = "kg",
                    PricePerUnit = 0.45m,
                    Location = "South Dagon Industrial Zone",
                    ProducerName = "Myanmar Paper Recyclers",
                    Status = "Available",
                    ImageUrl = "https://images.unsplash.com/photo-1586075010923-2dd4570fb338?auto=format&fit=crop&w=600&q=80",
                    CreatedAt = DateTime.Now
                },
                new WasteListing {
                    UserId = demoProducer.UserId,
                    Title = "Post-Consumer PET Bottles (Sorted)",
                    WasteCategoryId = plastic.WasteCategoryId,
                    Category = "Plastic",
                    Quantity = 2000m,
                    Unit = "kg",
                    PricePerUnit = 0.65m,
                    Location = "Hlaing Tharyar Recycling Hub",
                    ProducerName = "Green Cycle Plastics",
                    Status = "Available",
                    ImageUrl = "https://images.unsplash.com/photo-1605600659873-d808a13e4d2a?auto=format&fit=crop&w=600&q=80",
                    CreatedAt = DateTime.Now
                },
                new WasteListing {
                    UserId = demoProducer.UserId,
                    Title = "Aluminium Beverage Cans (Clean Bales)",
                    WasteCategoryId = metal.WasteCategoryId,
                    Category = "Metal",
                    Quantity = 750m,
                    Unit = "kg",
                    PricePerUnit = 1.80m,
                    Location = "South Okkalapa Recycling Centre",
                    ProducerName = "Yangon Metal Recovery",
                    Status = "Available",
                    ImageUrl = "https://images.unsplash.com/photo-1558618666-fcd25c85cd64?auto=format&fit=crop&w=600&q=80",
                    CreatedAt = DateTime.Now
                }
            };

            if (!context.WasteListings.Any())
            {
                listings.ForEach(l => context.WasteListings.Add(l));
                context.SaveChanges();
            }

            base.Seed(context);
        }
    }
}
