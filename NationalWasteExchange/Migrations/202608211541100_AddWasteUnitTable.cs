namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class AddWasteUnitTable : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "dbo.WasteUnits",
                c => new
                    {
                        WasteUnitId = c.Int(nullable: false, identity: true),
                        UnitName = c.String(nullable: false, maxLength: 50),
                        IsActive = c.Boolean(nullable: false),
                    })
                .PrimaryKey(t => t.WasteUnitId);
            
        }
        
        public override void Down()
        {
            DropTable("dbo.WasteUnits");
        }
    }
}
