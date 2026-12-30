namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class AddRejectionReasonToWasteListing : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.WasteListings", "RejectionReason", c => c.String(maxLength: 500));
        }
        
        public override void Down()
        {
            DropColumn("dbo.WasteListings", "RejectionReason");
        }
    }
}
