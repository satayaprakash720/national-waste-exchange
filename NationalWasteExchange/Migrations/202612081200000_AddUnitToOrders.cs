namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class AddUnitToOrders : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.Orders", "Unit", c => c.String(maxLength: 20));
        }
        
        public override void Down()
        {
            DropColumn("dbo.Orders", "Unit");
        }
    }
}