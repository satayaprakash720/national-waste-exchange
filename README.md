<p align="center">
  <img src="NationalWasteExchange/Content/images/logo-recycle-r.png" width="110" alt="National Waste Exchange logo" />
</p>

<h1 align="center">National Waste Exchange</h1>

<p align="center">
  <strong>A bilingual (English / မြန်မာ) marketplace that connects waste producers with recyclers in Myanmar.</strong>
</p>

<p align="center">
  <a href="http://nationalwasteexchange.tryasp.net"><img src="https://img.shields.io/badge/LIVE%20DEMO-nationalwasteexchange.tryasp.net-16a34a?style=for-the-badge" alt="Live Demo" /></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.5-512BD4" alt=".NET Framework 4.5" />
  <img src="https://img.shields.io/badge/ASP.NET-MVC%205-512BD4" alt="ASP.NET MVC 5" />
  <img src="https://img.shields.io/badge/Entity%20Framework-6.2-512BD4" alt="Entity Framework 6" />
  <img src="https://img.shields.io/badge/Database-SQL%20Server-CC2927" alt="SQL Server" />
  <img src="https://img.shields.io/badge/UI-Bootstrap%205.3-7952B3" alt="Bootstrap 5" />
</p>

![National Waste Exchange hero](NationalWasteExchange/Content/images/hero.jpg)

---

## About the project

**National Waste Exchange** is a full-stack web application where factories, farms, workshops and households list recyclable or reusable waste material, and recyclers or manufacturers buy it.

Producers publish listings with a real quantity, unit, price, photo and map location. An administrator reviews listings and company verification requests. Recyclers browse the marketplace, place orders, pay with local payment methods (KBZ Pay, CB Pay, Wave Money, AYA Pay, MMQR, bank transfer) and upload a payment receipt for the seller to confirm.

The entire application is server-rendered **ASP.NET MVC 5** on **.NET Framework 4.5**, backed by **SQL Server / Entity Framework 6**. The interface is fully bilingual (English and Burmese) and works on mobile and desktop.

**Live demo:** <http://nationalwasteexchange.tryasp.net>

> The live demo is a free shared-hosting instance, so the first load may take a few seconds while the app pool wakes up.

---

## Features

### For visitors
- Browse approved waste listings with category, material, location and price filters
- Interactive map view of listings (Leaflet + OpenStreetMap)
- Listing details with photo gallery, quantity, unit, price and producer information
- Search, category pages, About, FAQ and Contact pages
- English / Burmese language switcher
- Responsive, mobile-first layout

### For producers & households (sellers)
- Register as a business **Producer** or household **Home** seller
- Dashboard with statistics and analytics charts (Chart.js)
- Create, edit, pause and delete listings with photos, quantity, unit and map location
- Order management: accept, confirm payment, update order status with a full timeline
- Payment settings: configure local payment methods and upload QR codes
- Business profile and company verification upload (documents reviewed by admin)
- Messaging with buyers, notifications and favorites
- CSV report export

### For recyclers (buyers)
- Browse and filter the marketplace, save favorites
- Place orders and pay by local payment methods, upload payment receipts
- Order tracking, payment history and receipt viewing
- Messaging with sellers and notifications
- Business profile and verification

### For administrators
- Admin dashboard with platform-wide statistics and reports
- Approve or reject listings (with rejection reason)
- Review and approve company verification requests
- Manage users, roles and account status
- Manage orders, support requests and contact messages
- Site settings, payment method catalog, CSV exports

### Platform & security
- Role-based authentication (ASP.NET Forms Authentication + server-side session)
- PBKDF2 password hashing
- Anti-forgery tokens on all state-changing forms, with graceful re-login on expired tokens
- Login throttling against brute-force attempts
- Security headers on every response (nosniff, SAMEORIGIN, referrer policy, etc.)
- Private receipts served only to the owning user or an admin
- Friendly error page + file logging (never exposes stack traces to visitors)

---

## Technology stack

| Layer | Technology |
|---|---|
| Framework | .NET Framework 4.5, C# |
| Web | ASP.NET MVC 5, Razor views, Web API 5 |
| ORM / data | Entity Framework 6.2 Code First, SQL Server (LocalDB for development) |
| Authentication | Forms Authentication, role-based authorization, PBKDF2 hashing |
| Front end | Razor, Bootstrap 5.3, Bootstrap Icons, jQuery 1.10, custom responsive CSS, bundled Noto Sans Myanmar font |
| Maps | Leaflet + OpenStreetMap tiles / Nominatim geocoding |
| Charts | Chart.js, GSAP |
| Localization | English / Burmese (cookie `nwe_lang`, `?lang=en` / `?lang=my`) |
| Email | Optional SMTP; falls back to writing `.eml` files under `App_Data/Mail/` |

---

## Project structure

```text
NationalWasteExchange.sln
README.md
NationalWasteExchange/
├── App_Start/              Route configuration
├── Controllers/            10 MVC controllers (Home, Account, Admin, Listings,
│                           WasteProducer, Recycler, Messages, Favorites, Receipts, Error)
├── Data/                   ApplicationDbContext, DbInitializer, SchemaUpgrader
├── Filters/                NoCache, anti-forgery error handling
├── Helpers/                PasswordHasher, LoginThrottle, Localization, MailHelper,
│                           ImageUploadHelper, OrderLifecycleHelper, CSV export, ...
├── Migrations/             EF6 Code First migrations
├── Models/                 Entity classes (User, WasteListing, Order, MessageThread, ...)
├── ViewModels/             View models for dashboards, marketplace, auth, settings
├── Views/                  Razor views (Home, Account, Admin, WasteProducer, Recycler, Shared)
├── Content/                CSS, fonts, bundled vendor libraries, stock images
├── Scripts/                jQuery + validation (unobtrusive)
├── Database/               Optional LocalDB bootstrap script + setup.sql
├── App_Data/               Runtime data (receipts, verification uploads, mail, error logs)
├── Uploads/                Runtime uploads (listing photos, profile images, payment QR codes)
├── Global.asax(.cs)        App startup, schema upgrade, HTTPS redirect, error logging, security headers
└── Web.config              Connection string, app settings, machineKey, auth, caching
```

Uploaded files and database files are **not** committed — only placeholder files and the source code are tracked.

---

## Getting started

### Prerequisites
- **Visual Studio 2022** (or 2019) with the **ASP.NET and web development** workload
- **.NET Framework 4.5** targeting pack (or retarget the project to 4.8 when Visual Studio asks — the code is compatible)
- **SQL Server Express LocalDB** (2012 or newer)

### Run it locally

```powershell
git clone https://github.com/satayaprakash720/national-waste-exchange.git
cd national-waste-exchange
```

1. Make sure a LocalDB instance named `v11.0` exists (only needed once):
   ```powershell
   sqllocaldb create v11.0
   sqllocaldb start v11.0
   ```
   > If your machine only has `MSSQLLocalDB`, either create `v11.0` as above or change the instance name in the `ApplicationDbContext` connection string in `NationalWasteExchange/Web.config`.

2. Open **`NationalWasteExchange.sln`** in Visual Studio.
3. Right-click the solution → **Restore NuGet Packages** (the packages folder is not committed).
4. Press **F5** (IIS Express).

On the first request the application:
- creates the SQL Server database `NationalWasteExchangeDb` automatically (file placed in a sibling `NationalWasteExchangeDbData` folder),
- creates/upgrades all tables via EF migrations + `SchemaUpgrader`,
- seeds the default waste categories and units.

### First account

No accounts are included in the repository. Open `/Account/Register` and create a seller or recycler account.

To create an **administrator**, register a normal account, then promote it in the database:

```sql
UPDATE dbo.Users SET Role = 'Admin' WHERE Email = 'you@example.com';
```

Log in again and open `/Admin/Dashboard`.

---

## Configuration (`Web.config`)

| Key | Purpose | Default in repo |
|---|---|---|
| `connectionStrings:ApplicationDbContext` | SQL Server connection used by Entity Framework | LocalDB `(LocalDb)\v11.0`, database file under the sibling `NationalWasteExchangeDbData` folder |
| `SiteBaseUrl` | Public base URL used for canonical links, sitemap and absolute URLs | `http://nationalwasteexchange.tryasp.net` |
| `ForceHttps` | Redirect all HTTP traffic to HTTPS | `false` |
| `SmtpHost`, `SmtpPort`, `SmtpUser`, `SmtpPassword`, `SmtpFrom`, `SmtpEnableSsl` | Outgoing mail. Leave `SmtpHost` empty to write mails to `App_Data/Mail/` | empty (mail written to disk) |
| `QrContent:*` | Placeholder payment account text used to generate demonstration QR codes | demo values |
| `machineKey` | Fixed keys so login cookies survive app-pool recycles | **development key — replace in production** |

Never commit real production credentials. Replace both the connection string and `machineKey` before deploying.

---

## Database

- **Engine:** SQL Server (LocalDB for local development, full SQL Server for production).
- **Schema management:** EF6 Code First migrations plus an idempotent `SchemaUpgrader` that runs at every app start and adds newer platform tables/columns if they are missing.
- **Database creation:** handled automatically on first run. `Database/setup.sql` is available if you prefer to create the empty database up front.
- **Files & folders:** `Uploads/` (listing images, profile pictures, payment QR codes) and `App_Data/` (payment receipts, verification documents, mail, error logs) need write permission for the application pool identity.

---

## Deployment notes

The application is a standard ASP.NET MVC 5 (.NET Framework) app and runs on any Windows IIS host with .NET Framework 4.5+ (4.8 recommended) and SQL Server:

1. Build/publish the web project (or commit pre-built output to a deploy branch) and upload it to the site root.
2. Create a SQL Server database on the host and put its connection string into `ApplicationDbContext` in `Web.config`.
3. Generate a new `<machineKey>` for the production site.
4. Set `SiteBaseUrl` to your public URL and keep `ForceHttps=false` until HTTPS is working, then switch it to `true`.
5. Make sure the app-pool identity can write to `Uploads/` and `App_Data/`.
6. Optional: configure SMTP (`SmtpHost`, etc.) to send real e-mail.

The repository's default `Web.config` uses LocalDB and contains no production secrets.

---

## Notes & limitations

- **Payments are manual:** buyers pay through local wallets/banks and upload a receipt; the seller confirms it. No live payment gateway is integrated.
- **Maps need internet:** Leaflet map tiles and address lookup use OpenStreetMap services.
- **E-mail is optional:** without SMTP settings, messages are saved to `App_Data/Mail/` instead of being sent.
- **Self-service password reset is disabled by design**; administrators can manage accounts from the admin panel.

---

## Author

**Satya Prakash**

- GitHub: [@satayaprakash720](https://github.com/satayaprakash720)
- Telegram: [@Harry_6600](https://t.me/Harry_6600)
- Live demo: <http://nationalwasteexchange.tryasp.net>
