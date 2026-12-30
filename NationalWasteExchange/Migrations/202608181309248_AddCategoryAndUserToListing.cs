namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class AddCategoryAndUserToListing : DbMigration
    {
        public override void Up()
        {
            DropForeignKey("dbo.WasteListings", "User_UserId", "dbo.Users");
            DropForeignKey("dbo.WasteListings", "WasteCategory_WasteCategoryId", "dbo.WasteCategories");
            DropIndex("dbo.WasteListings", new[] { "User_UserId" });
            DropIndex("dbo.WasteListings", new[] { "WasteCategory_WasteCategoryId" });
            RenameColumn(table: "dbo.WasteListings", name: "User_UserId", newName: "UserId");
            RenameColumn(table: "dbo.WasteListings", name: "WasteCategory_WasteCategoryId", newName: "WasteCategoryId");
            AlterColumn("dbo.WasteListings", "Category", c => c.String(maxLength: 50));
            AlterColumn("dbo.WasteListings", "ProducerName", c => c.String(maxLength: 100));
            AlterColumn("dbo.WasteListings", "UserId", c => c.Int(nullable: false));
            AlterColumn("dbo.WasteListings", "WasteCategoryId", c => c.Int(nullable: false));
            CreateIndex("dbo.WasteListings", "UserId");
            CreateIndex("dbo.WasteListings", "WasteCategoryId");
            AddForeignKey("dbo.WasteListings", "UserId", "dbo.Users", "UserId", cascadeDelete: true);
            AddForeignKey("dbo.WasteListings", "WasteCategoryId", "dbo.WasteCategories", "WasteCategoryId", cascadeDelete: true);
        }
        
        public override void Down()
        {
            DropForeignKey("dbo.WasteListings", "WasteCategoryId", "dbo.WasteCategories");
            DropForeignKey("dbo.WasteListings", "UserId", "dbo.Users");
            DropIndex("dbo.WasteListings", new[] { "WasteCategoryId" });
            DropIndex("dbo.WasteListings", new[] { "UserId" });
            AlterColumn("dbo.WasteListings", "WasteCategoryId", c => c.Int());
            AlterColumn("dbo.WasteListings", "UserId", c => c.Int());
            AlterColumn("dbo.WasteListings", "ProducerName", c => c.String(nullable: false, maxLength: 100));
            AlterColumn("dbo.WasteListings", "Category", c => c.String(nullable: false, maxLength: 50));
            RenameColumn(table: "dbo.WasteListings", name: "WasteCategoryId", newName: "WasteCategory_WasteCategoryId");
            RenameColumn(table: "dbo.WasteListings", name: "UserId", newName: "User_UserId");
            CreateIndex("dbo.WasteListings", "WasteCategory_WasteCategoryId");
            CreateIndex("dbo.WasteListings", "User_UserId");
            AddForeignKey("dbo.WasteListings", "WasteCategory_WasteCategoryId", "dbo.WasteCategories", "WasteCategoryId");
            AddForeignKey("dbo.WasteListings", "User_UserId", "dbo.Users", "UserId");
        }
    }
}
