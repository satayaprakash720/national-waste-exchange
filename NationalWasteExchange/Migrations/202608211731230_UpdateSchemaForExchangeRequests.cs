namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class UpdateSchemaForExchangeRequests : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "dbo.ExchangeRequestItems",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        ListingId = c.Int(nullable: false),
                        ListingTitle = c.String(),
                        BuyerName = c.String(),
                        RequestedQuantity = c.Double(nullable: false),
                        OfferedPricePerUnit = c.Decimal(nullable: false, precision: 18, scale: 2),
                        Notes = c.String(),
                        Status = c.String(),
                        RequestDate = c.DateTime(nullable: false),
                    })
                .PrimaryKey(t => t.Id);
            
        }
        
        public override void Down()
        {
            DropTable("dbo.ExchangeRequestItems");
        }
    }
}
