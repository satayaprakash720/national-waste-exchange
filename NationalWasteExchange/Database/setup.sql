/* ============================================================
   National Waste Exchange - Database Setup
   ------------------------------------------------------------
   The site uses Entity Framework Code-First with automatic
   migrations: as long as the target SQL Server / LocalDB
   instance is running, the application will create and upgrade
   the 'NationalWasteExchangeDb' database itself on first run.
   This script only ensures the empty database exists up front.

   HOW TO USE
   ----------
   Option A - SQL Server Express / full SQL Server:
     sqlcmd -S .\SQLEXPRESS -i setup.sql

   Option B - LocalDB (no install needed beyond SqlLocalDB):
     1. Open a command prompt (or double-click InstallLocalDb.cmd)
     2. sqllocaldb create v11.0
        sqllocaldb start v11.0
     3. sqlcmd -S "(localdb)\v11.0" -i setup.sql

   THEN, to point the site at your server, edit Web.config:
     <add name="ApplicationDbContext"
          connectionString="Data Source=.\SQLEXPRESS;
              Initial Catalog=NationalWasteExchangeDb;
              Integrated Security=True"
          providerName="System.Data.SqlClient" />
   ============================================================ */

IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'NationalWasteExchangeDb')
BEGIN
    CREATE DATABASE NationalWasteExchangeDb;
    PRINT N'Database NationalWasteExchangeDb created.';
END
ELSE
BEGIN
    PRINT N'Database NationalWasteExchangeDb already exists.';
END
GO