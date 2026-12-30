namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class InitialCreate : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "dbo.BusinessProfiles",
                c => new
                    {
                        UserId = c.Int(nullable: false),
                        BusinessName = c.String(nullable: false, maxLength: 150),
                        RegistrationNumber = c.String(maxLength: 50),
                        Address = c.String(nullable: false, maxLength: 250),
                        City = c.String(nullable: false, maxLength: 100),
                        Region = c.String(nullable: false, maxLength: 100),
                        Latitude = c.Double(nullable: false),
                        Longitude = c.Double(nullable: false),
                        Description = c.String(maxLength: 500),
                        CreatedDate = c.DateTime(nullable: false),
                    })
                .PrimaryKey(t => t.UserId)
                .ForeignKey("dbo.Users", t => t.UserId)
                .Index(t => t.UserId);
            
            CreateTable(
                "dbo.Users",
                c => new
                    {
                        UserId = c.Int(nullable: false, identity: true),
                                                PasswordHash = c.String(nullable: false, maxLength: 255),
                        Role = c.String(nullable: false, maxLength: 20),
                        Email = c.String(nullable: false, maxLength: 100),
                        PhoneNumber = c.String(maxLength: 20),
                        IsActive = c.Boolean(nullable: false),
                        CreatedDate = c.DateTime(nullable: false),
                    })
                .PrimaryKey(t => t.UserId);
            
            CreateTable(
                "dbo.WasteListings",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Title = c.String(nullable: false, maxLength: 150),
                        Category = c.String(nullable: false, maxLength: 50),
                        Quantity = c.Decimal(nullable: false, precision: 18, scale: 2),
                        Unit = c.String(nullable: false, maxLength: 20),
                        PricePerUnit = c.Decimal(nullable: false, precision: 18, scale: 2),
                        Location = c.String(nullable: false, maxLength: 200),
                        ProducerName = c.String(nullable: false, maxLength: 100),
                        Status = c.String(maxLength: 20),
                        Description = c.String(),
                        CreatedAt = c.DateTime(nullable: false),
                        User_UserId = c.Int(),
                        WasteCategory_WasteCategoryId = c.Int(),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.Users", t => t.User_UserId)
                .ForeignKey("dbo.WasteCategories", t => t.WasteCategory_WasteCategoryId)
                .Index(t => t.User_UserId)
                .Index(t => t.WasteCategory_WasteCategoryId);
            
            CreateTable(
                "dbo.WasteCategories",
                c => new
                    {
                        WasteCategoryId = c.Int(nullable: false, identity: true),
                        CategoryName = c.String(nullable: false, maxLength: 100),
                        Description = c.String(maxLength: 250),
                        IsActive = c.Boolean(nullable: false),
                    })
                .PrimaryKey(t => t.WasteCategoryId);
            
        }
        
        public override void Down()
        {
            DropForeignKey("dbo.WasteListings", "WasteCategory_WasteCategoryId", "dbo.WasteCategories");
            DropForeignKey("dbo.BusinessProfiles", "UserId", "dbo.Users");
            DropForeignKey("dbo.WasteListings", "User_UserId", "dbo.Users");
            DropIndex("dbo.WasteListings", new[] { "WasteCategory_WasteCategoryId" });
            DropIndex("dbo.WasteListings", new[] { "User_UserId" });
            DropIndex("dbo.BusinessProfiles", new[] { "UserId" });
            DropTable("dbo.WasteCategories");
            DropTable("dbo.WasteListings");
            DropTable("dbo.Users");
            DropTable("dbo.BusinessProfiles");
        }
    }
}
