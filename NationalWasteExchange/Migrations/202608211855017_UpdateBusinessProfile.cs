namespace NationalWasteExchange.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class UpdateBusinessProfile : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.BusinessProfiles", "ContactPerson", c => c.String(maxLength: 100));
            AddColumn("dbo.Users", "FullName", c => c.String());
            AddColumn("dbo.Users", "CompanyName", c => c.String());
        }
        
        public override void Down()
        {
            DropColumn("dbo.Users", "CompanyName");
            DropColumn("dbo.Users", "FullName");
            DropColumn("dbo.BusinessProfiles", "ContactPerson");
        }
    }
}
