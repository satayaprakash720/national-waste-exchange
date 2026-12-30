namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class AddImagePathToWasteListing : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.WasteListings", "ImagePath", c => c.String(maxLength: 255));
        }
        
        public override void Down()
        {
            DropColumn("dbo.WasteListings", "ImagePath");
        }
    }
}
