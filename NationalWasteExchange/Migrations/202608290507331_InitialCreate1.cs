namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class InitialCreate1 : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.WasteListings", "ImageUrl", c => c.String());
        }

        public override void Down()
        {
            DropColumn("dbo.WasteListings", "ImageUrl");
        }
    }
}
