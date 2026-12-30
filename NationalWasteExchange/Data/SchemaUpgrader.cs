using System;
using System.Data.Entity;
using System.Data.SqlClient;
using System.IO;

namespace NationalWasteExchange.Data
{
    /// <summary>
    /// Idempotently adds the new platform tables/columns to an existing LocalDB
    /// database. The project keeps its existing explicit EF migrations for the
    /// original schema; this upgrader lets us add new features without forcing a
    /// developer to re-scaffold migrations against a live database.
    ///
    /// Every statement is guarded with IF NOT EXISTS / COL_LENGTH so it is safe to
    /// run on every Application_Start, on a fresh database, and on an old one.
    ///
    /// The statements run on a dedicated SqlConnection rather than through the EF
    /// context: if EF model initialisation fails (for example, a database that is
    /// behind the current model) the context can be left in a faulted state where
    /// every ExecuteSqlCommand call throws, which would silently skip the whole
    /// upgrade. A plain connection always works as long as SQL Server is reachable.
    /// </summary>
    public static class SchemaUpgrader
    {
        public static void Upgrade(ApplicationDbContext db)
        {
            if (db == null) return;

            // Make sure a brand-new database file is created from the current model.
            // CreateIfNotExists only acts when the database is missing and does not
            // perform the model-compatibility check that an initializer would run.
            string connectionString;
            try
            {
                db.Database.CreateIfNotExists();
                connectionString = db.Database.Connection.ConnectionString;
            }
            catch (Exception ex)
            {
                Log("CreateIfNotExists", ex);
                try
                {
                    connectionString = db.Database.Connection.ConnectionString;
                }
                catch (Exception inner)
                {
                    Log("ConnectionString", inner);
                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Log("ConnectionString", new InvalidOperationException("The ApplicationDbContext connection string is empty."));
                return;
            }

            try
            {
                using (var connection = new SqlConnection(connectionString))
                {
                    connection.Open();
                    foreach (string sql in Statements)
                    {
                        try
                        {
                            using (var command = connection.CreateCommand())
                            {
                                command.CommandText = sql;
                                command.CommandTimeout = 60;
                                command.ExecuteNonQuery();
                            }
                        }
                        catch (Exception ex)
                        {
                            Log("Statement", ex);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Connection", ex);
            }
        }

        private static void Log(string stage, Exception ex)
        {
            System.Diagnostics.Trace.TraceError("SchemaUpgrader [" + stage + "]: " + ex);

            try
            {
                string dir = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/Errors");
                if (string.IsNullOrEmpty(dir)) return;
                Directory.CreateDirectory(dir);
                File.AppendAllText(
                    Path.Combine(dir, "schema-upgrade.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + stage + "] " + ex + Environment.NewLine);
            }
            catch
            {
                // Diagnostics must never break application start-up.
            }
        }

        private static readonly string[] Statements = new[]
        {
            // --- Notifications ---
            @"IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
              CREATE TABLE [dbo].[Notifications] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [UserId] INT NOT NULL,
                [Type] NVARCHAR (40) NULL,
                [Title] NVARCHAR (150) NULL,
                [Message] NVARCHAR (500) NULL,
                [Url] NVARCHAR (300) NULL,
                [IsRead] BIT NOT NULL DEFAULT ((0)),
                [CreatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.Notifications] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.Notifications', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_UserId' AND object_id = OBJECT_ID(N'dbo.Notifications'))
              CREATE INDEX [IX_Notifications_UserId] ON [dbo].[Notifications] ([UserId]);",

            // --- Password reset tokens ---
            @"IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NULL
              CREATE TABLE [dbo].[PasswordResetTokens] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [UserId] INT NOT NULL,
                [TokenHash] NVARCHAR (64) NOT NULL,
                [ExpiresAt] DATETIME NOT NULL,
                [UsedAt] DATETIME NULL,
                [CreatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.PasswordResetTokens] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PasswordResetTokens_TokenHash' AND object_id = OBJECT_ID(N'dbo.PasswordResetTokens'))
              CREATE INDEX [IX_PasswordResetTokens_TokenHash] ON [dbo].[PasswordResetTokens] ([TokenHash]);",

            // --- Message threads ---
            @"IF OBJECT_ID(N'dbo.MessageThreads', N'U') IS NULL
              CREATE TABLE [dbo].[MessageThreads] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [ListingId] INT NULL,
                [OrderId] INT NULL,
                [ProducerUserId] INT NOT NULL,
                [RecyclerUserId] INT NOT NULL,
                [Subject] NVARCHAR (200) NULL,
                [CreatedAt] DATETIME NOT NULL,
                [LastMessageAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.MessageThreads] PRIMARY KEY ([Id])
              );",

            // --- Messages ---
            @"IF OBJECT_ID(N'dbo.Messages', N'U') IS NULL
              CREATE TABLE [dbo].[Messages] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [ThreadId] INT NOT NULL,
                [SenderUserId] INT NOT NULL,
                [Body] NVARCHAR (2000) NOT NULL,
                [IsRead] BIT NOT NULL DEFAULT ((0)),
                [CreatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.Messages] PRIMARY KEY ([Id]),
                CONSTRAINT [FK_dbo.Messages_dbo.MessageThreads_ThreadId]
                  FOREIGN KEY ([ThreadId]) REFERENCES [dbo].[MessageThreads] ([Id]) ON DELETE CASCADE
              );",

            @"IF OBJECT_ID(N'dbo.Messages', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Messages_ThreadId' AND object_id = OBJECT_ID(N'dbo.Messages'))
              CREATE INDEX [IX_Messages_ThreadId] ON [dbo].[Messages] ([ThreadId]);",

            // --- Favorites / watchlist ---
            @"IF OBJECT_ID(N'dbo.Favorites', N'U') IS NULL
              CREATE TABLE [dbo].[Favorites] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [UserId] INT NOT NULL,
                [ListingId] INT NOT NULL,
                [CreatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.Favorites] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.Favorites', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Favorites_UserId_ListingId' AND object_id = OBJECT_ID(N'dbo.Favorites'))
              CREATE INDEX [IX_Favorites_UserId_ListingId] ON [dbo].[Favorites] ([UserId], [ListingId]);",

            // --- Order status timeline ---
            @"IF OBJECT_ID(N'dbo.OrderStatusHistories', N'U') IS NULL
              CREATE TABLE [dbo].[OrderStatusHistories] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [OrderId] INT NOT NULL,
                [Status] NVARCHAR (40) NULL,
                [Note] NVARCHAR (300) NULL,
                [ChangedByUserId] INT NULL,
                [CreatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.OrderStatusHistories] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.OrderStatusHistories', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OrderStatusHistories_OrderId' AND object_id = OBJECT_ID(N'dbo.OrderStatusHistories'))
              CREATE INDEX [IX_OrderStatusHistories_OrderId] ON [dbo].[OrderStatusHistories] ([OrderId]);",

            // --- Recent searches (marketplace filter history per user) ---
            @"IF OBJECT_ID(N'dbo.RecentSearches', N'U') IS NULL
              CREATE TABLE [dbo].[RecentSearches] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [UserId] INT NOT NULL,
                [Query] NVARCHAR (200) NULL,
                [Category] NVARCHAR (100) NULL,
                [LastUsedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.RecentSearches] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.RecentSearches', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RecentSearches_UserId' AND object_id = OBJECT_ID(N'dbo.RecentSearches'))
              CREATE INDEX [IX_RecentSearches_UserId] ON [dbo].[RecentSearches] ([UserId]);",

            // --- Company verification (admin review of DICA registration) ---
            @"IF OBJECT_ID(N'dbo.CompanyVerifications', N'U') IS NULL
              CREATE TABLE [dbo].[CompanyVerifications] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [UserId] INT NOT NULL,
                [DicaStatus] NVARCHAR (30) NOT NULL DEFAULT (N'Not Submitted'),
                [VerificationStatus] NVARCHAR (20) NOT NULL DEFAULT (N'Pending'),
                [DicaReference] NVARCHAR (60) NULL,
                [RejectionReason] NVARCHAR (500) NULL,
                [Notes] NVARCHAR (500) NULL,
                [DicaCheckedAt] DATETIME NULL,
                [VerifiedAt] DATETIME NULL,
                [VerifiedByUserId] INT NULL,
                [CreatedAt] DATETIME NOT NULL,
                [UpdatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.CompanyVerifications] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.CompanyVerifications', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CompanyVerifications_UserId' AND object_id = OBJECT_ID(N'dbo.CompanyVerifications'))
              CREATE UNIQUE INDEX [IX_CompanyVerifications_UserId] ON [dbo].[CompanyVerifications] ([UserId]);",

            @"IF OBJECT_ID(N'dbo.CompanyVerificationHistories', N'U') IS NULL
              CREATE TABLE [dbo].[CompanyVerificationHistories] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [UserId] INT NOT NULL,
                [Action] NVARCHAR (50) NULL,
                [PreviousStatus] NVARCHAR (20) NULL,
                [NewStatus] NVARCHAR (20) NULL,
                [DicaStatus] NVARCHAR (30) NULL,
                [Note] NVARCHAR (500) NULL,
                [PerformedByUserId] INT NULL,
                [CreatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.CompanyVerificationHistories] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.CompanyVerificationHistories', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CompanyVerificationHistories_UserId' AND object_id = OBJECT_ID(N'dbo.CompanyVerificationHistories'))
              CREATE INDEX [IX_CompanyVerificationHistories_UserId] ON [dbo].[CompanyVerificationHistories] ([UserId]);",

            // --- Producer payment methods / QR codes (KBZ, CB, Wave, AYA, MMQR, Bank) ---
            @"IF OBJECT_ID(N'dbo.ProducerPaymentMethods', N'U') IS NULL
              CREATE TABLE [dbo].[ProducerPaymentMethods] (
                [Id] INT IDENTITY (1,1) NOT NULL,
                [ProducerUserId] INT NOT NULL,
                [Method] NVARCHAR (30) NOT NULL,
                [AccountName] NVARCHAR (100) NULL,
                [AccountNumber] NVARCHAR (60) NULL,
                [QrImagePath] NVARCHAR (300) NULL,
                [IsEnabled] BIT NOT NULL DEFAULT ((0)),
                [UpdatedAt] DATETIME NOT NULL,
                CONSTRAINT [PK_dbo.ProducerPaymentMethods] PRIMARY KEY ([Id])
              );",

            @"IF OBJECT_ID(N'dbo.ProducerPaymentMethods', N'U') IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProducerPaymentMethods_ProducerUserId_Method' AND object_id = OBJECT_ID(N'dbo.ProducerPaymentMethods'))
              CREATE UNIQUE INDEX [IX_ProducerPaymentMethods_ProducerUserId_Method] ON [dbo].[ProducerPaymentMethods] ([ProducerUserId], [Method]);",

            // Backfill one pending verification row for every existing company.
            @"IF OBJECT_ID(N'dbo.CompanyVerifications', N'U') IS NOT NULL
              AND OBJECT_ID(N'dbo.BusinessProfiles', N'U') IS NOT NULL
              BEGIN
                INSERT INTO [dbo].[CompanyVerifications]
                  ([UserId], [DicaStatus], [VerificationStatus], [CreatedAt], [UpdatedAt])
                SELECT bp.[UserId],
                       CASE WHEN bp.[RegistrationNumber] IS NOT NULL
                                 AND LTRIM(RTRIM(bp.[RegistrationNumber])) <> N''
                                 AND bp.[RegistrationNumber] <> N'N/A'
                            THEN N'Submitted' ELSE N'Not Submitted' END,
                       N'Pending', GETDATE(), GETDATE()
                FROM [dbo].[BusinessProfiles] bp
                INNER JOIN [dbo].[Users] u ON u.[UserId] = bp.[UserId]
                WHERE u.[Role] <> N'Admin'
                  AND NOT EXISTS (SELECT 1 FROM [dbo].[CompanyVerifications] cv WHERE cv.[UserId] = bp.[UserId]);
              END;",

            // --- Order lifecycle columns ---
            @"IF COL_LENGTH(N'dbo.Orders', N'ExpiresAt') IS NULL
              ALTER TABLE [dbo].[Orders] ADD [ExpiresAt] DATETIME NULL;",

            @"IF COL_LENGTH(N'dbo.Orders', N'DisputeStatus') IS NULL
              ALTER TABLE [dbo].[Orders] ADD [DisputeStatus] NVARCHAR (20) NULL;",

            @"IF COL_LENGTH(N'dbo.Orders', N'DisputeReason') IS NULL
              ALTER TABLE [dbo].[Orders] ADD [DisputeReason] NVARCHAR (500) NULL;",

            @"IF COL_LENGTH(N'dbo.Orders', N'CancelledAt') IS NULL
              ALTER TABLE [dbo].[Orders] ADD [CancelledAt] DATETIME NULL;",

            @"IF COL_LENGTH(N'dbo.Orders', N'RefundedAt') IS NULL
              ALTER TABLE [dbo].[Orders] ADD [RefundedAt] DATETIME NULL;",

            // --- Contact message replies ---
            @"IF COL_LENGTH(N'dbo.ContactMessages', N'UserId') IS NULL
              ALTER TABLE [dbo].[ContactMessages] ADD [UserId] INT NULL;",

            @"IF COL_LENGTH(N'dbo.ContactMessages', N'Reply') IS NULL
              ALTER TABLE [dbo].[ContactMessages] ADD [Reply] NVARCHAR (2000) NULL;",

            @"IF COL_LENGTH(N'dbo.ContactMessages', N'RepliedAt') IS NULL
              ALTER TABLE [dbo].[ContactMessages] ADD [RepliedAt] DATETIME NULL;",

            @"IF COL_LENGTH(N'dbo.ContactMessages', N'RepliedByUserId') IS NULL
              ALTER TABLE [dbo].[ContactMessages] ADD [RepliedByUserId] INT NULL;",

            // --- Lookup data for a brand-new database (CreateDatabaseIfNotExists
            //     does not run the migrations Seed method) ---
            @"IF OBJECT_ID(N'dbo.WasteCategories', N'U') IS NOT NULL
              BEGIN
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteCategories] WHERE [CategoryName] = N'Plastic')
                  INSERT INTO [dbo].[WasteCategories] ([CategoryName],[Description],[IsActive]) VALUES (N'Plastic',N'PET, HDPE, PP, and other plastics',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteCategories] WHERE [CategoryName] = N'Paper')
                  INSERT INTO [dbo].[WasteCategories] ([CategoryName],[Description],[IsActive]) VALUES (N'Paper',N'Cardboard, office paper, newspaper',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteCategories] WHERE [CategoryName] = N'Wood')
                  INSERT INTO [dbo].[WasteCategories] ([CategoryName],[Description],[IsActive]) VALUES (N'Wood',N'Wood scrap, sawdust, timber offcuts',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteCategories] WHERE [CategoryName] = N'Textile')
                  INSERT INTO [dbo].[WasteCategories] ([CategoryName],[Description],[IsActive]) VALUES (N'Textile',N'Textile scrap, fabric waste',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteCategories] WHERE [CategoryName] = N'Agricultural')
                  INSERT INTO [dbo].[WasteCategories] ([CategoryName],[Description],[IsActive]) VALUES (N'Agricultural',N'Rice husk, rice bran, crop residue',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteCategories] WHERE [CategoryName] = N'Organic')
                  INSERT INTO [dbo].[WasteCategories] ([CategoryName],[Description],[IsActive]) VALUES (N'Organic',N'Food waste, organic residue',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteCategories] WHERE [CategoryName] = N'Metal')
                  INSERT INTO [dbo].[WasteCategories] ([CategoryName],[Description],[IsActive]) VALUES (N'Metal',N'Ferrous and non-ferrous scrap metal',1);
              END;",

            @"IF OBJECT_ID(N'dbo.WasteUnits', N'U') IS NOT NULL
              BEGIN
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteUnits] WHERE [UnitName] = N'kg')
                  INSERT INTO [dbo].[WasteUnits] ([UnitName],[IsActive]) VALUES (N'kg',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteUnits] WHERE [UnitName] = N'pcs')
                  INSERT INTO [dbo].[WasteUnits] ([UnitName],[IsActive]) VALUES (N'pcs',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteUnits] WHERE [UnitName] = N'litre')
                  INSERT INTO [dbo].[WasteUnits] ([UnitName],[IsActive]) VALUES (N'litre',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteUnits] WHERE [UnitName] = N'ton')
                  INSERT INTO [dbo].[WasteUnits] ([UnitName],[IsActive]) VALUES (N'ton',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteUnits] WHERE [UnitName] = N'bag')
                  INSERT INTO [dbo].[WasteUnits] ([UnitName],[IsActive]) VALUES (N'bag',1);
                IF NOT EXISTS (SELECT 1 FROM [dbo].[WasteUnits] WHERE [UnitName] = N'm')
                  INSERT INTO [dbo].[WasteUnits] ([UnitName],[IsActive]) VALUES (N'm',1);
              END;"
        };
    }
}
