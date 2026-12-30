using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using NationalWasteExchange.Data;
using NationalWasteExchange.Models;
using NationalWasteExchange.ViewModels;
using NationalWasteExchange.Helpers;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
namespace NationalWasteExchange.Controllers
{
    [Authorize]
    public class WasteProducerController : Controller
    {
        private ApplicationDbContext db = new ApplicationDbContext();

        /// <summary>
        /// Every action in this controller belongs to the producer area. A recycler
        /// who lands here (old bookmark, notification link, or a stale return URL)
        /// must be sent back to the recycler dashboard instead of seeing producer
        /// data with a recycler sidebar. "Settings" is shared by both roles and is
        /// safe to render because the view picks the layout from Session["Role"].
        /// </summary>
        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            base.OnActionExecuting(filterContext);

            if (Session["UserId"] == null)
            {
                return;
            }

            string role = Session["Role"] as string ?? string.Empty;

            if (string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase))
            {
                string action = filterContext.ActionDescriptor.ActionName;

                if (string.Equals(action, "Settings", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (string.Equals(action, "Orders", StringComparison.OrdinalIgnoreCase))
                {
                    filterContext.Result = RedirectToAction("MyOrders", "Recycler");
                }
                else if (string.Equals(action, "BusinessProfile", StringComparison.OrdinalIgnoreCase))
                {
                    filterContext.Result = RedirectToAction("BusinessProfile", "Recycler");
                }
                else
                {
                    filterContext.Result = RedirectToAction("Index", "Recycler");
                }
            }

            // Producers must complete their payment setup before adding products.
            // Setting the flag here lets every producer page show a clear banner.
            // The hard server-side guard still lives on CreatePickup, so a direct
            // URL cannot bypass the requirement.
            if (!string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                int producerUserId;
                if (int.TryParse(Convert.ToString(Session["UserId"]), out producerUserId))
                {
                    ViewBag.PaymentSetupRequired = IsPaymentSetupRequired(producerUserId);
                }
            }
        }

        /// <summary>
        /// True when the signed-in producer still has to complete the mandatory
        /// payment setup. Admins and recyclers are never gated.
        /// </summary>
        private bool IsPaymentSetupRequired(int userId)
        {
            string role = Convert.ToString(Session["Role"]);
            if (string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return !PaymentSetupHelper.HasValidPaymentSetup(db, userId);
        }

        // GET: WasteProducer/Dashboard
        public ActionResult Dashboard()
        {
            return RedirectToAction("Index");
        }

        // GET: WasteProducer/Index
        public ActionResult Index()
        {
            int? userId = Session["UserId"] as int?;

            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId);

            string businessName = "Producer";
            if (profile != null && !string.IsNullOrEmpty(profile.BusinessName))
            {
                businessName = profile.BusinessName;
            }
            else if (Session["UserId"] != null)
            {
                businessName = "";
            }

            var userListings = db.WasteListings.Where(w => w.UserId == userId.Value);
            var listingIds = userListings.Select(l => l.Id).ToList();

            string currentUser = Session["UserId"] != null ? "" : businessName;

            // Recent activity = recent orders AND recycler exchange requests placed
            // on the producer's listings, so the producer sees what happened at a
            // glance (recycler ordered, produced an exchange transaction, paid, etc.).
            var recentActivities = BuildRecentActivity(userId.Value, 8);

            // Orders where the recycler has paid and the producer still has to confirm
            // the money. Surfaced on the dashboard so the receipt is never missed.
            var receiptsAwaiting = db.Orders
                .Where(o => listingIds.Contains(o.ProductID)
                            && o.Status == "Approved"
                            && o.PaymentStatus == "Paid")
                .OrderByDescending(o => o.OrderDate)
                .Take(5)
                .Select(o => new ReceiptAwaitingItem
                {
                    OrderId = o.OrderID,
                    BuyerName = o.BuyerName,
                    ProductName = o.ProductName,
                    TotalAmount = o.TotalAmount,
                    PaymentMethod = o.PaymentMethod,
                    ReceiptImagePath = o.ReceiptImagePath,
                    OrderDate = o.OrderDate
                })
                .ToList();

            // Money confirmed but the waste has not been delivered yet. The producer finishes
            // these by clicking "Mark Delivered" - nothing completes automatically.
            var readyToDeliver = db.Orders
                .Where(o => listingIds.Contains(o.ProductID)
                            && o.Status == "Approved"
                            && o.PaymentStatus == "Confirmed")
                .OrderByDescending(o => o.OrderDate)
                .Take(5)
                .Select(o => new ReceiptAwaitingItem
                {
                    OrderId = o.OrderID,
                    BuyerName = o.BuyerName,
                    ProductName = o.ProductName,
                    TotalAmount = o.TotalAmount,
                    PaymentMethod = o.PaymentMethod,
                    ReceiptImagePath = o.ReceiptImagePath,
                    OrderDate = o.OrderDate
                })
                .ToList();

            var viewModel = new WasteProducerDashboardViewModel
            {
                BusinessName = businessName,
                TotalListingsCount = userListings.Count(),
                ActivePickupsCount = userListings.Count(w => w.Status == "Active" || w.Status == "Pending"),
                ApprovedProductsCount = userListings.Count(w => w.Status == "Approved"),
                PendingProductsCount = userListings.Count(w => w.Status == "Pending"),
                CompletedPickupsCount = db.Orders.Count(o => listingIds.Contains(o.ProductID) &&
                                                             o.Status == "Completed"),
                PendingOrdersCount = db.Orders.Count(o => listingIds.Contains(o.ProductID) &&
                                                          o.Status == "Pending"),
                ReceiptsAwaitingConfirmation = receiptsAwaiting,
                ReadyToDeliver = readyToDeliver,
                TotalWasteDivertedKg = userListings
                    .Where(w => w.Status == "Completed" && w.Unit.ToLower() == "kg")
                    .Sum(w => (decimal?)w.Quantity) ?? 0.00m,
                TrustScore = 50,
                RecentActivities = recentActivities,
                Analytics = BuildAnalytics(userId.Value, "orders", "7d")
            };

            return View(viewModel);
        }

        // GET: WasteProducer/AnalyticsData?type=orders&range=7d
        // Returns the series for the Sales & Income Analytics chart. Every switch of
        // a chart card or time filter hits this endpoint, so the numbers always come
        // from the database rather than being baked into the page.
        [HttpGet]
        public ActionResult AnalyticsData(string type, string range)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return new HttpUnauthorizedResult();
            }

            return Json(BuildAnalytics(userId.Value, type, range), JsonRequestBehavior.AllowGet);
        }

        // Builds one analytics series for the current producer.
        //
        // Income rules:
        //   * Only orders whose money is real count: PaymentStatus Paid / Confirmed,
        //     or an order that reached Completed. Pending, Cancelled, Rejected and
        //     Unpaid orders are ignored entirely.
        //   * Each order row contributes its TotalAmount exactly once, and the buckets
        //     below are non-overlapping, so no income is double counted.
        private ProducerAnalyticsViewModel BuildAnalytics(int userId, string type, string range)
        {
            type = NormalizeAnalyticsType(type);
            range = NormalizeAnalyticsRange(range);

            var listingIds = db.WasteListings
                .Where(w => w.UserId == userId)
                .Select(l => l.Id)
                .ToList();

            if (listingIds.Count == 0)
            {
                return EmptyAnalytics(type, range);
            }

            var orderRows = db.Orders
                .Where(o => listingIds.Contains(o.ProductID))
                .Select(o => new
                {
                    o.OrderID,
                    o.OrderDate,
                    o.CreatedAt,
                    o.TotalAmount,
                    o.Status,
                    o.PaymentStatus
                })
                .ToList();

            // Orders that actually happened (cancelled / rejected never count).
            var validOrderRows = orderRows
                .Where(o => !IsCancelledOrRejected(o.Status, o.PaymentStatus))
                .ToList();

            // Money the producer can treat as income.
            var paidOrderRows = orderRows
                .Where(o => IsPaidOrder(o.Status, o.PaymentStatus))
                .ToList();

            DateTime today = DateTime.Today;
            DateTime start;
            string bucket; // "day" | "month"

            if (type == "daily")
            {
                // Daily Income always plots days; the filter changes how far back we go.
                int days = range == "7d" ? 7 : (range == "monthly" ? 30 : 365);
                start = today.AddDays(-(days - 1));
                bucket = "day";
            }
            else if (type == "monthly")
            {
                // Monthly Income always compares months; the filter changes the span.
                int months = range == "7d" ? 7 : (range == "monthly" ? 12 : 60);
                start = new DateTime(today.Year, today.Month, 1).AddMonths(-(months - 1));
                bucket = "month";
            }
            else if (range == "7d")
            {
                start = today.AddDays(-6);
                bucket = "day";
            }
            else if (range == "monthly")
            {
                start = today.AddDays(-29);
                bucket = "day";
            }
            else
            {
                start = new DateTime(today.Year, 1, 1);
                bucket = "month";
            }

            var points = new List<string>();
            var buckets = new List<DateTime>();

            if (bucket == "day")
            {
                for (DateTime d = start; d <= today; d = d.AddDays(1))
                {
                    buckets.Add(d);
                    points.Add(d.ToString("MMM d"));
                }
            }
            else
            {
                DateTime m = new DateTime(start.Year, start.Month, 1);
                DateTime lastMonth = new DateTime(today.Year, today.Month, 1);
                while (m <= lastMonth)
                {
                    buckets.Add(m);
                    points.Add(m.ToString("MMM yyyy"));
                    m = m.AddMonths(1);
                }
            }

            bool isCurrency = type != "orders";
            string chartStyle = (type == "orders" || type == "daily") ? "bar" : "line";

            var values = new List<decimal>();
            decimal total = 0m;
            decimal peak = 0m;

            for (int i = 0; i < buckets.Count; i++)
            {
                DateTime bucketStart = buckets[i];
                DateTime bucketEnd = bucket == "day" ? bucketStart.AddDays(1) : bucketStart.AddMonths(1);

                decimal value = 0m;
                if (isCurrency)
                {
                    foreach (var o in paidOrderRows)
                    {
                        DateTime when = EffectiveOrderDate(o.OrderDate, o.CreatedAt);
                        if (when >= bucketStart && when < bucketEnd)
                        {
                            value += o.TotalAmount;
                        }
                    }
                }
                else
                {
                    foreach (var o in validOrderRows)
                    {
                        DateTime when = EffectiveOrderDate(o.OrderDate, o.CreatedAt);
                        if (when >= bucketStart && when < bucketEnd)
                        {
                            value += 1m;
                        }
                    }
                }

                values.Add(value);
                total += value;
                if (value > peak)
                {
                    peak = value;
                }
            }

            // Income History is a cumulative running total so it reads differently
            // from Daily Income (per-day amount). The header total stays the sum of
            // the period, which is exactly the last point of the running total.
            if (type == "income")
            {
                decimal running = 0m;
                for (int i = 0; i < values.Count; i++)
                {
                    running += values[i];
                    values[i] = running;
                }
                peak = running;
            }

            return new ProducerAnalyticsViewModel
            {
                Type = type,
                Range = range,
                Title = AnalyticsTitle(type),
                Subtitle = AnalyticsSubtitle(type, range, buckets.Count, bucket),
                Unit = isCurrency ? "MMK" : "orders",
                ChartStyle = chartStyle,
                IsCurrency = isCurrency,
                Total = total,
                Peak = peak,
                Labels = points,
                Values = values
            };
        }

        private static string NormalizeAnalyticsType(string type)
        {
            string t = (type ?? string.Empty).Trim().ToLowerInvariant();
            if (t == "income" || t == "daily" || t == "monthly")
            {
                return t;
            }
            return "orders";
        }

        private static string NormalizeAnalyticsRange(string range)
        {
            string r = (range ?? string.Empty).Trim().ToLowerInvariant();
            if (r == "monthly" || r == "yearly")
            {
                return r;
            }
            return "7d";
        }

        private static string AnalyticsTitle(string type)
        {
            switch (type)
            {
                case "income": return Localization.L("Income History");
                case "daily": return Localization.L("Daily Income");
                case "monthly": return Localization.L("Monthly Income");
                default: return Localization.L("Order History");
            }
        }

        private static string AnalyticsSubtitle(string type, string range, int count, string bucket)
        {
            string span;
            if (type == "monthly")
            {
                span = range == "7d" ? "the last 7 months"
                     : range == "monthly" ? "the last 12 months"
                     : "the last 5 years";
            }
            else if (type == "daily")
            {
                span = range == "7d" ? "the last 7 days"
                     : range == "monthly" ? "the last 30 days"
                     : "the last 12 months";
            }
            else
            {
                span = range == "7d" ? "the last 7 days"
                     : range == "monthly" ? "the last 30 days"
                     : "this year";
            }

            string measure;
            switch (type)
            {
                case "income": measure = "Cumulative paid income"; break;
                case "daily": measure = "Daily revenue"; break;
                case "monthly": measure = "Monthly revenue"; break;
                default: measure = "Orders placed"; break;
            }

            string unit = bucket == "day" ? "days" : "months";

            if (Localization.IsMy)
            {
                // Burmese reads naturally as: <span>အတွင်း <measure> (<count> <unit>).
                return Localization.L(span) + "အတွင်း " + Localization.L(measure)
                     + " (" + count + " " + Localization.L(unit) + ")";
            }

            return measure + " for " + span + " (" + count + " " + unit + ")";
        }

        private static bool IsCancelledOrRejected(string status, string paymentStatus)
        {
            return Eq(status, "Cancelled")
                || Eq(status, "Rejected")
                || Eq(paymentStatus, "Cancelled")
                || Eq(paymentStatus, "Rejected");
        }

        private static bool IsPaidOrder(string status, string paymentStatus)
        {
            // Pending / cancelled / rejected orders are never income.
            if (Eq(status, "Pending") || Eq(status, "Cancelled") || Eq(status, "Rejected"))
            {
                return false;
            }

            // Unpaid / cancelled / rejected payments are never income.
            if (Eq(paymentStatus, "Unpaid") || Eq(paymentStatus, "Cancelled") || Eq(paymentStatus, "Rejected"))
            {
                return false;
            }

            // A completed order is a real paid transaction even if an older row
            // has no payment flag. Paid / Confirmed cover the normal flow.
            return Eq(status, "Completed")
                || Eq(paymentStatus, "Paid")
                || Eq(paymentStatus, "Confirmed");
        }

        private static DateTime EffectiveOrderDate(DateTime orderDate, DateTime createdAt)
        {
            if (orderDate != default(DateTime)) return orderDate;
            if (createdAt != default(DateTime)) return createdAt;
            return DateTime.Now;
        }

        private static bool Eq(string value, string expected)
        {
            return string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static ProducerAnalyticsViewModel EmptyAnalytics(string type, string range)
        {
            return new ProducerAnalyticsViewModel
            {
                Type = type,
                Range = range,
                Title = AnalyticsTitle(type),
                Subtitle = AnalyticsSubtitle(type, range, 0, type == "monthly" ? "month" : "day"),
                Unit = type == "orders" ? "orders" : "MMK",
                ChartStyle = (type == "orders" || type == "daily") ? "bar" : "line",
                IsCurrency = type != "orders",
                Total = 0m,
                Peak = 0m
            };
        }

        // GET: WasteProducer/CreatePickup
        [HttpGet]
        public ActionResult CreatePickup()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Mandatory payment setup: a producer cannot open Add Product until
            // at least one payment method is enabled with details / QR code.
            if (IsPaymentSetupRequired(userId.Value))
            {
                TempData["ErrorMessage"] = PaymentSetupHelper.RequiredMessage;
                return RedirectToAction("PaymentSettings");
            }

            CleanupUnusedCategoriesAndUnits();

            ViewBag.WasteCategoryId = CategorySelectList();
            ViewBag.UnitList = UnitSelectList();

            return View(new WasteListing { Quantity = 1, PricePerUnit = 1 });
        }

        // POST: WasteProducer/CreatePickup
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CreatePickup(WasteListing listing, HttpPostedFileBase imageFile,
            string NewCategoryName, string NewUnitName)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Re-check on POST so the requirement cannot be bypassed by posting
            // directly to this action.
            if (IsPaymentSetupRequired(userId.Value))
            {
                TempData["ErrorMessage"] = PaymentSetupHelper.RequiredMessage;
                return RedirectToAction("PaymentSettings");
            }

            // --- Category: resolve existing or create new ---
            if (listing.WasteCategoryId == -1 && !string.IsNullOrWhiteSpace(NewCategoryName))
            {
                var cat = db.WasteCategories
                    .FirstOrDefault(c => c.CategoryName.Trim().ToLower() == NewCategoryName.Trim().ToLower());
                if (cat == null)
                {
                    cat = new WasteCategory
                    {
                        CategoryName = NewCategoryName.Trim(),
                        Description = "User-created category",
                        IsActive = true
                    };
                    db.WasteCategories.Add(cat);
                    db.SaveChanges();
                }
                listing.WasteCategoryId = cat.WasteCategoryId;
                listing.Category = cat.CategoryName;
            }

            // --- Unit: resolve existing or create new ---
            if (listing.Unit == "__new__" && !string.IsNullOrWhiteSpace(NewUnitName))
            {
                listing.Unit = NewUnitName.Trim();
                var unit = db.WasteUnits
                    .FirstOrDefault(u => u.UnitName.Trim().ToLower() == listing.Unit.ToLower());
                if (unit == null)
                {
                    db.WasteUnits.Add(new WasteUnit { UnitName = listing.Unit, IsActive = true });
                    db.SaveChanges();
                }
            }

            listing.UserId = userId.Value;

            if (Session["UserId"] != null)
            {
                listing.ProducerName = db.Users.Where(x=>x.UserId==userId.Value).Select(x=>x.FullName ?? x.Email).FirstOrDefault() ?? "";
            }

            var selectedCategory = db.WasteCategories.Find(listing.WasteCategoryId);
            if (selectedCategory != null)
            {
                listing.Category = selectedCategory.CategoryName;
            }

            // Quantity and price must be whole numbers of at least 1.
            if (listing.Quantity < 1)
            {
                ModelState.AddModelError("Quantity", "Quantity must be at least 1.");
            }
            if (listing.PricePerUnit < 1)
            {
                ModelState.AddModelError("PricePerUnit", "Price / Unit must be at least 1.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    listing.CreatedAt = DateTime.Now;
                    listing.Status = "Pending";

                    if (imageFile != null && imageFile.ContentLength > 0)
                    {
                        string uploadPath = Helpers.ImageUploadHelper.SaveSafe(
                            imageFile,
                            Server.MapPath("~/Uploads/Listings/"),
                            "listing");

                        if (uploadPath == null)
                        {
                            ModelState.AddModelError("", "Only image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.");
                            return View(listing);
                        }

                        listing.ImagePath = "/Uploads/Listings/" + Path.GetFileName(uploadPath);
                    }

                    db.WasteListings.Add(listing);
                    db.SaveChanges();

                    TempData["SuccessMessage"] = "Pickup request created successfully!";
                    return RedirectToAction("ManageListings");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", "An error occurred while saving the listing: " + ex.Message);
                }
            }

            ViewBag.WasteCategoryId = CategorySelectList(listing.WasteCategoryId);
            ViewBag.UnitList = UnitSelectList(listing.Unit);

            return View(listing);
        }

        private IQueryable<WasteCategory> InUseCategories()
        {
            return db.WasteCategories.Where(c => db.WasteListings.Any(w => w.WasteCategoryId == c.WasteCategoryId));
        }

        private SelectList CategorySelectList(int? selected = null)
        {
            var items = db.WasteCategories.Where(c => c.IsActive).OrderBy(c => c.CategoryName).ToList();
            var list = new List<SelectListItem>();
            list.Add(new SelectListItem { Value = "-1", Text = "➕ " + Localization.L("Create New Category") });
            foreach (var c in items)
            {
                list.Add(new SelectListItem { Value = c.WasteCategoryId.ToString(), Text = Localization.L(c.CategoryName) });
            }
            string sel = (selected.HasValue && selected.Value > 0) ? selected.Value.ToString() : null;
            return new SelectList(list, "Value", "Text", sel);
        }

        private SelectList UnitSelectList(string selected = null)
        {
            var items = db.WasteUnits.Where(u => u.IsActive).OrderBy(u => u.UnitName).Select(u => u.UnitName).ToList();
            var list = new List<SelectListItem>();
            list.Add(new SelectListItem { Value = "__new__", Text = "➕ Create New Unit" });
            foreach (var u in items)
            {
                list.Add(new SelectListItem { Value = u, Text = u });
            }
            string sel = !string.IsNullOrEmpty(selected) && selected != "__new__" ? selected : null;
            return new SelectList(list, "Value", "Text", sel);
        }

        // Removes categories/units that are no longer referenced by any listing
        private void CleanupUnusedCategoriesAndUnits()
        {
            var usedCategoryIds = db.WasteListings.Select(w => w.WasteCategoryId).Distinct().ToList();
            var unusedCategories = db.WasteCategories
                .Where(c => !usedCategoryIds.Contains(c.WasteCategoryId) && c.Description == "User-created category")
                .ToList();
            if (unusedCategories.Any())
            {
                db.WasteCategories.RemoveRange(unusedCategories);
            }

            var usedUnits = db.WasteListings.Select(w => w.Unit).Where(u => u != null).Distinct().ToList()
                                .Select(u => u.Trim().ToLower()).ToList();
            var allUnits = db.WasteUnits.ToList();
            var seedUnits = new[] { "kg", "pcs", "litre", "liters", "ton", "tons", "bag", "m" };
            var unusedUnits = allUnits
                .Where(u => !usedUnits.Contains(u.UnitName.Trim().ToLower()))
                .Where(u => !seedUnits.Contains(u.UnitName.Trim().ToLower()))
                .ToList();
            if (unusedUnits.Any())
            {
                db.WasteUnits.RemoveRange(unusedUnits);
            }

            db.SaveChanges();
        }

        // GET: WasteProducer/ManageListings
        public ActionResult ManageListings()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var listings = db.WasteListings
                             .Include(w => w.WasteCategory)
                             .Where(w => w.UserId == userId.Value)
                             .OrderByDescending(w => w.CreatedAt)
                             .ToList();

            return View(listings);
        }

        // POST: WasteProducer/UpdateStock - producer sets/increases stock level for a listing
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateStock(int id, decimal newQty)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var listing = db.WasteListings.FirstOrDefault(w => w.Id == id && w.UserId == userId.Value);
            if (listing == null)
            {
                return HttpNotFound();
            }

            if (newQty < 0)
            {
                TempData["ErrorMessage"] = "Stock cannot be negative.";
                return RedirectToAction("ManageListings");
            }

            listing.Quantity = newQty;
            // Restocking above zero restores an approved listing back to available.
            if (newQty > 0 && string.Equals(listing.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                listing.Status = "Approved";
            }
            // Setting stock to zero marks it completed/out-of-stock (removed from marketplace).
            else if (newQty == 0 && !string.Equals(listing.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                listing.Status = "Completed";
            }
            db.Entry(listing).Property(w => w.Quantity).IsModified = true;
            db.Entry(listing).Property(w => w.Status).IsModified = true;

            bool validateOnSave = db.Configuration.ValidateOnSaveEnabled;
            db.Configuration.ValidateOnSaveEnabled = false;
            try
            {
                db.SaveChanges();
            }
            finally
            {
                db.Configuration.ValidateOnSaveEnabled = validateOnSave;
            }

            TempData["SuccessMessage"] = string.Format("Stock for '{0}' updated to {1} {2}.", listing.Title, newQty, listing.Unit);
            return RedirectToAction("ManageListings");
        }

        // GET: WasteProducer/Orders (sidebar link) and WasteProducer/Orders/5 (per listing)
        [HttpGet]
        public ActionResult Orders(int? id)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var producerListings = db.WasteListings.Where(w => w.UserId == userId.Value).ToList();
            var listingIds = producerListings.Select(l => l.Id).ToList();

            // Housekeeping: expire pending orders the producer never answered.
            OrderLifecycleHelper.ExpireStalePendingOrders(db);

            List<Order> orders;
            WasteListing listing = null;

            if (id.HasValue)
            {
                listing = producerListings.FirstOrDefault(l => l.Id == id.Value);
                if (listing == null)
                {
                    return HttpNotFound();
                }
                orders = db.Orders
                           .Where(o => o.ProductID == id.Value)
                           .OrderByDescending(o => o.OrderDate)
                           .ToList();
                ViewBag.ListingTitle = listing.Title;
                ViewBag.StockLevel = listing.Quantity;
                ViewBag.Unit = listing.Unit;
            }
            else
            {
                // Sidebar "Orders" page: all orders across the producer's listings.
                orders = db.Orders
                           .Where(o => listingIds.Contains(o.ProductID))
                           .OrderByDescending(o => o.OrderDate)
                           .ToList();
                ViewBag.ListingTitle = "All Orders";
                ViewBag.StockLevel = 0;
                ViewBag.Unit = "";
            }

            var orderIds = orders.Select(o => o.OrderID).ToList();
            ViewBag.OrderHistory = db.OrderStatusHistories
                .Where(h => orderIds.Contains(h.OrderId))
                .OrderBy(h => h.CreatedAt)
                .ToList()
                .GroupBy(h => h.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Buyer account + business profile for the read-only details dialog.
            var buyerIds = orders.Select(o => o.UserId).Distinct().ToList();
            ViewBag.BuyerUsers = db.Users
                .Where(u => buyerIds.Contains(u.UserId))
                .ToDictionary(u => u.UserId, u => u);
            ViewBag.BuyerProfiles = db.BusinessProfiles
                .Where(b => buyerIds.Contains(b.UserId))
                .ToDictionary(b => b.UserId, b => b);

            return View(orders);
        }

        // POST: WasteProducer/AcceptOrder/5 - producer accepts a pending order
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AcceptOrder(int orderId)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = GetOwnedOrder(userId.Value, orderId);
            if (order != null && string.Equals(order.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                order.Status = "Approved";
                OrderLifecycleHelper.AddHistory(db, order.OrderID, "Approved",
                    "Producer accepted the order.", userId.Value);
                db.SaveChanges();

                NotificationHelper.Notify(db, order.UserId, "Order",
                    "Order accepted",
                    "Your order #" + order.OrderID + " (" + order.ProductName + ") was accepted. You can now pay and upload the receipt.",
                    "/Recycler/MyOrders");

                TempData["SuccessMessage"] = "Order accepted.";
            }
            return RedirectToAction("Orders");
        }

        // POST: WasteProducer/MarkDelivered/5 - producer hands the waste over.
        // This moves the order to "Delivered" and stops there. The recycler still has
        // to confirm the waste actually arrived, so only their "Confirm Received"
        // click sets "Completed". It is blocked until the producer has the money.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult MarkDelivered(int orderId)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = GetOwnedOrder(userId.Value, orderId);
            bool accepted = string.Equals(order == null ? null : order.Status, "Approved", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(order == null ? null : order.Status, "Accepted", StringComparison.OrdinalIgnoreCase);
            bool paid = string.Equals(order == null ? null : order.PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase);

            if (order != null && accepted && paid)
            {
                order.Status = "Delivered";
                OrderLifecycleHelper.AddHistory(db, order.OrderID, "Delivered",
                    "Producer marked the waste as delivered.", userId.Value);
                db.SaveChanges();

                NotificationHelper.Notify(db, order.UserId, "Order",
                    "Order delivered",
                    "Order #" + order.OrderID + " (" + order.ProductName + ") was marked delivered. Please confirm you received it.",
                    "/Recycler/MyOrders");

                TempData["SuccessMessage"] = "Marked as delivered. Waiting for the buyer to confirm they received it.";
            }
            else if (order != null && accepted && !paid)
            {
                TempData["SuccessMessage"] = "Confirm the payment first. You can only mark delivery once you have the money.";
            }
            return RedirectToAction("Orders");
        }

        // POST: WasteProducer/RejectOrder/5 - producer rejects a pending order
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RejectOrder(int orderId)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = GetOwnedOrder(userId.Value, orderId);
            if (order != null && string.Equals(order.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                order.Status = "Rejected";
                order.CancelledAt = DateTime.Now;

                // Return the reserved stock to the listing so a rejected order
                // does not permanently consume inventory.
                OrderLifecycleHelper.ReturnReservedStock(db, order);
                OrderLifecycleHelper.AddHistory(db, order.OrderID, "Rejected",
                    "Producer rejected the order.", userId.Value);

                db.SaveChanges();

                NotificationHelper.Notify(db, order.UserId, "Order",
                    "Order rejected",
                    "The producer rejected order #" + order.OrderID + " (" + order.ProductName + "). The reserved stock was released.",
                    "/Recycler/MyOrders");

                TempData["SuccessMessage"] = "Order rejected. Stock has been returned to the listing.";
            }
            return RedirectToAction("Orders");
        }

        // POST: WasteProducer/ConfirmPayment/5 - producer confirms they received the buyer's payment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ConfirmPayment(int orderId)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = GetOwnedOrder(userId.Value, orderId);
            if (order != null && (string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(order.PaymentStatus, "Cash on Delivery", StringComparison.OrdinalIgnoreCase)))
            {
                // Confirming money only records the payment. It deliberately does NOT
                // complete the order: "Completed" means the producer has delivered the
                // waste AND has the money, so that is a separate manual step.
                order.PaymentStatus = "Confirmed";
                OrderLifecycleHelper.AddHistory(db, order.OrderID, "PaymentConfirmed",
                    "Producer confirmed the payment was received.", userId.Value);
                db.SaveChanges();

                NotificationHelper.Notify(db, order.UserId, "Payment",
                    "Payment confirmed",
                    "The producer confirmed your payment for order #" + order.OrderID + " (" + order.ProductName + ").",
                    "/Recycler/MyOrders");

                TempData["SuccessMessage"] = "Money received. When you have delivered the waste, mark the order as completed.";
            }
            return RedirectToAction("Orders");
        }

        // Convenience: fetch an order that belongs to one of the producer's listings.
        private Order GetOwnedOrder(int userId, int orderId)
        {
            var listingIds = db.WasteListings.Where(w => w.UserId == userId).Select(l => l.Id).ToList();
            return db.Orders.FirstOrDefault(o => o.OrderID == orderId && listingIds.Contains(o.ProductID));
        }

        // GET: WasteProducer/EditListing/5
        [HttpGet]
        public ActionResult EditListing(int id)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var listing = db.WasteListings.FirstOrDefault(w => w.Id == id && w.UserId == userId.Value);
            if (listing == null)
            {
                return HttpNotFound();
            }

            ViewBag.WasteCategoryId = new SelectList(
                db.WasteCategories.Where(c => c.IsActive)
                    .OrderBy(c => c.CategoryName).ToList()
                    .Select(c => new SelectListItem
                    {
                        Value = c.WasteCategoryId.ToString(),
                        Text = Localization.L(c.CategoryName)
                    }),
                "Value",
                "Text",
                listing.WasteCategoryId.ToString()
            );

            ViewBag.UnitList = new SelectList(
                new[] { "kg", "tons", "lbs", "cubic meters", "pieces", "liters" },
                listing.Unit
            );

            return View(listing);
        }

        // POST: WasteProducer/EditListing
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult EditListing(WasteListing listing, HttpPostedFileBase imageFile)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (listing.Quantity < 1)
            {
                ModelState.AddModelError("Quantity", "Quantity must be at least 1.");
            }
            if (listing.PricePerUnit < 1)
            {
                ModelState.AddModelError("PricePerUnit", "Price / Unit must be at least 1.");
            }

            if (ModelState.IsValid)
            {
                var existingListing = db.WasteListings.FirstOrDefault(w => w.Id == listing.Id && w.UserId == userId.Value);
                if (existingListing != null)
                {
                    // Only a stock-level or unit change keeps the current status. Editing
                    // any other detail sends the listing back to the admin queue, exactly
                    // like a brand-new listing.
                    bool detailsChanged =
                        !string.Equals(existingListing.Title ?? string.Empty, listing.Title ?? string.Empty, StringComparison.Ordinal)
                        || existingListing.WasteCategoryId != listing.WasteCategoryId
                        || existingListing.PricePerUnit != listing.PricePerUnit
                        || !string.Equals(existingListing.Location ?? string.Empty, listing.Location ?? string.Empty, StringComparison.Ordinal)
                        || !string.Equals(existingListing.Description ?? string.Empty, listing.Description ?? string.Empty, StringComparison.Ordinal)
                        || (imageFile != null && imageFile.ContentLength > 0);

                    existingListing.Title = listing.Title;
                    existingListing.WasteCategoryId = listing.WasteCategoryId;
                    existingListing.Quantity = listing.Quantity;
                    existingListing.Unit = listing.Unit;
                    existingListing.PricePerUnit = listing.PricePerUnit;
                    existingListing.Location = listing.Location;
                    existingListing.Description = listing.Description;

                    var category = db.WasteCategories.Find(listing.WasteCategoryId);
                    if (category != null)
                    {
                        existingListing.Category = category.CategoryName;
                    }

                    if (imageFile != null && imageFile.ContentLength > 0)
                    {
                        string uploadPath = Helpers.ImageUploadHelper.SaveSafe(
                            imageFile,
                            Server.MapPath("~/Uploads/Listings/"),
                            "listing");

                        if (uploadPath == null)
                        {
                            ModelState.AddModelError("", "Only image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.");
                            return View(listing);
                        }

                        existingListing.ImagePath = "/Uploads/Listings/" + Path.GetFileName(uploadPath);
                    }

                    if (detailsChanged)
                    {
                        existingListing.Status = "Pending";
                    }

                    db.Entry(existingListing).State = EntityState.Modified;
                    db.SaveChanges();

                    TempData["SuccessMessage"] = detailsChanged
                        ? "Listing updated and sent to the admin for approval."
                        : "Listing updated successfully!";
                    return RedirectToAction("ManageListings");
                }
                else
                {
                    return HttpNotFound();
                }
            }

            ViewBag.WasteCategoryId = new SelectList(
                db.WasteCategories.Where(c => c.IsActive)
                    .OrderBy(c => c.CategoryName).ToList()
                    .Select(c => new SelectListItem
                    {
                        Value = c.WasteCategoryId.ToString(),
                        Text = Localization.L(c.CategoryName)
                    }),
                "Value",
                "Text",
                listing.WasteCategoryId.ToString()
            );

            ViewBag.UnitList = new SelectList(
                new[] { "kg", "tons", "lbs", "cubic meters", "pieces", "liters" },
                listing.Unit
            );

            return View(listing);
        }

        // POST: WasteProducer/DeleteListing/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteListing(int id)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var listing = db.WasteListings.FirstOrDefault(w => w.Id == id && w.UserId == userId.Value);
            if (listing != null)
            {
                // Clean up physical file if it exists
                if (!string.IsNullOrEmpty(listing.ImagePath))
                {
                    string filePath = Server.MapPath(listing.ImagePath);
                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }

                db.WasteListings.Remove(listing);
                db.SaveChanges();
                TempData["SuccessMessage"] = "Listing deleted successfully.";
            }

            return RedirectToAction("ManageListings");
        }

        // GET: WasteProducer/Settings
        // GET: WasteProducer/Settings
        [HttpGet]
        public ActionResult Settings()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = db.Users.Find(userId.Value);
            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);

            var viewModel = new SettingsViewModel { Email = user != null ? user.Email : "", PhoneNumber = user != null ? user.PhoneNumber : "",

            };

            return View(viewModel);
        }
        // POST: WasteProducer/Settings
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Settings(SettingsViewModel model)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (ModelState.IsValid)
            {
                // 1. Update User table details (email is changeable)
                var user = db.Users.Find(userId.Value);
                if (user != null)
                {
                    string emailLower = model.Email.ToLower();
                    if (!string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase) &&
                        db.Users.Any(u => u.UserId != userId.Value && u.Email.ToLower() == emailLower))
                    {
                        ModelState.AddModelError("Email", "This email is already taken.");
                        return View(model);
                    }

                    user.Email = model.Email;
                    user.Email = model.Email;
                    user.PhoneNumber = model.PhoneNumber;
                }

                // 2. Update or create BusinessProfile details
                var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);
                if (profile != null)
                {
                    profile.ContactPerson = user.FullName ?? user.Email;
                    db.Entry(profile).State = EntityState.Modified;
                }
                else
                {
                    // If profile doesn't exist yet, create a new one
                    profile = new BusinessProfile
                    {
                        UserId = userId.Value,
                        ContactPerson = user != null ? (user.FullName ?? user.Email) : "",
                        Address = "N/A", // Default placeholder if required by model
                        City = "N/A",
                        Region = "N/A"
                    };
                    db.BusinessProfiles.Add(profile);
                }

                // 3. Save changes to SQL Server database
                db.SaveChanges();

                // 4. Refresh session + auth cookie with the new email
                
                if (Request.IsAuthenticated)
                {
                    System.Web.Security.FormsAuthentication.SetAuthCookie(model.Email, true);
                }

                TempData["SuccessMessage"] = "Settings updated successfully!";
                return RedirectToAction("Settings");
            }

            return View(model);
        }

        // GET: WasteProducer/BusinessProfile
        [HttpGet]
        public ActionResult BusinessProfile()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);
            if (profile == null)
            {
                profile = new BusinessProfile
                {
                    UserId = userId.Value,
                    Address = "",
                    City = "",
                    Region = ""
                };
            }

            return View(profile);
        }

        // POST: WasteProducer/BusinessProfile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult BusinessProfile(BusinessProfile model, HttpPostedFileBase profileImage)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (model.Latitude == 0 || model.Longitude == 0)
            {
                ModelState.AddModelError("Latitude", "GPS Latitude and Longitude are required. Please enter valid coordinates.");
            }

            if (ModelState.IsValid)
            {
                var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);
                if (profile != null)
                {
                    profile.BusinessName = model.BusinessName;
                    profile.RegistrationNumber = model.RegistrationNumber;
                    profile.Address = model.Address;
                    profile.City = model.City;
                    profile.Region = model.Region;
                    profile.ContactPerson = model.ContactPerson;
                    profile.Description = model.Description;
                    profile.Latitude = model.Latitude;
                    profile.Longitude = model.Longitude;
                    db.Entry(profile).State = EntityState.Modified;
                }
                else
                {
                    profile = new BusinessProfile
                    {
                        UserId = userId.Value,
                        BusinessName = model.BusinessName,
                        RegistrationNumber = model.RegistrationNumber,
                        Address = model.Address,
                        City = model.City,
                        Region = model.Region,
                        ContactPerson = model.ContactPerson,
                        Description = model.Description,
                        Latitude = model.Latitude,
                        Longitude = model.Longitude,
                        CreatedDate = DateTime.Now
                    };
                    db.BusinessProfiles.Add(profile);
                }

                // Optional profile picture upload.
                if (profileImage != null && profileImage.ContentLength > 0)
                {
                    string uploadPath = Helpers.ImageUploadHelper.SaveSafe(
                        profileImage,
                        Server.MapPath("~/Uploads/Profiles/"),
                        "producer");

                    if (uploadPath == null)
                    {
                        ModelState.AddModelError("", "Only image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.");
                        return View(model);
                    }

                    profile.ProfileImagePath = "/Uploads/Profiles/" + System.IO.Path.GetFileName(uploadPath);
                }

                db.SaveChanges();
                TempData["SuccessMessage"] = "Business profile updated successfully!";
                return RedirectToAction("BusinessProfile");
            }

            model.UserId = userId.Value;
            return View(model);
        }

        // GET: WasteProducer/PaymentSettings
        // Each producer configures which payment methods they accept and uploads
        // their own QR code for every enabled method. Recyclers only see these.
        [HttpGet]
        public ActionResult PaymentSettings()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var saved = db.ProducerPaymentMethods
                .Where(p => p.ProducerUserId == userId.Value)
                .ToList();

            var methods = new List<ProducerPaymentMethod>();
            foreach (var definition in PaymentMethodCatalog.All)
            {
                var row = saved.FirstOrDefault(p => PaymentMethodCatalog.SameMethod(p.Method, definition.Name));
                methods.Add(row ?? new ProducerPaymentMethod
                {
                    ProducerUserId = userId.Value,
                    Method = definition.Name,
                    UpdatedAt = DateTime.Now
                });
            }

            return View("~/Views/WasteProducer/PaymentSettings.cshtml", methods);
        }

        // POST: WasteProducer/PaymentSettings
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PaymentSettings(FormCollection form)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var saved = db.ProducerPaymentMethods
                .Where(p => p.ProducerUserId == userId.Value)
                .ToList();

            var errors = new List<string>();

            foreach (var definition in PaymentMethodCatalog.All)
            {
                var row = saved.FirstOrDefault(p => PaymentMethodCatalog.SameMethod(p.Method, definition.Name));
                bool isNew = row == null;

                if (isNew)
                {
                    row = new ProducerPaymentMethod
                    {
                        ProducerUserId = userId.Value,
                        Method = definition.Name,
                        UpdatedAt = DateTime.Now
                    };
                }

                bool changed = isNew;
                bool enabled = IsFormChecked(form, "enabled_" + definition.Slug);
                bool removeQr = IsFormChecked(form, "removeQr_" + definition.Slug);

                string accountName = (form["accountName_" + definition.Slug] ?? string.Empty).Trim();
                string accountNumber = (form["accountNumber_" + definition.Slug] ?? string.Empty).Trim();

                string newAccountName = string.IsNullOrWhiteSpace(accountName) ? null : accountName;
                string newAccountNumber = string.IsNullOrWhiteSpace(accountNumber) ? null : accountNumber;

                if (!string.Equals(row.AccountName, newAccountName, StringComparison.Ordinal))
                {
                    row.AccountName = newAccountName;
                    changed = true;
                }

                if (!string.Equals(row.AccountNumber, newAccountNumber, StringComparison.Ordinal))
                {
                    row.AccountNumber = newAccountNumber;
                    changed = true;
                }

                HttpPostedFileBase qrFile = Request.Files["qrFile_" + definition.Slug];
                if (qrFile != null && qrFile.ContentLength > 0)
                {
                    string savedPath = ImageUploadHelper.SaveSafe(
                        qrFile,
                        Server.MapPath("~/Uploads/PaymentQr/"),
                        "qr_" + userId.Value + "_" + definition.Slug);

                    if (savedPath == null)
                    {
                        errors.Add(Localization.L("Only image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted."));
                    }
                    else
                    {
                        DeletePaymentQrFile(row.QrImagePath);
                        row.QrImagePath = "/Uploads/PaymentQr/" + Path.GetFileName(savedPath);
                        changed = true;
                    }
                }
                else if (removeQr && !string.IsNullOrEmpty(row.QrImagePath))
                {
                    DeletePaymentQrFile(row.QrImagePath);
                    row.QrImagePath = null;
                    changed = true;
                }

                if (enabled && string.IsNullOrEmpty(row.QrImagePath))
                {
                    errors.Add(string.Format(
                        Localization.L("{0} needs a QR code before it can be enabled."),
                        definition.Name));
                    enabled = false;
                }

                if (row.IsEnabled != enabled)
                {
                    row.IsEnabled = enabled;
                    changed = true;
                }

                if (changed)
                {
                    row.UpdatedAt = DateTime.Now;
                    if (isNew)
                    {
                        db.ProducerPaymentMethods.Add(row);
                    }
                    else
                    {
                        db.Entry(row).State = EntityState.Modified;
                    }
                }
            }

            db.SaveChanges();

            if (errors.Count > 0)
            {
                TempData["ErrorMessage"] = string.Join(" ", errors);
            }
            else if (PaymentSetupHelper.HasValidPaymentSetup(db, userId.Value))
            {
                TempData["SuccessMessage"] = "Payment setup saved. You can now add products.";
            }
            else
            {
                TempData["SuccessMessage"] = "Payment settings saved.";
            }

            return RedirectToAction("PaymentSettings");
        }

        private static bool IsFormChecked(FormCollection form, string key)
        {
            string value = form[key];
            return !string.IsNullOrEmpty(value)
                && (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(value, "on", StringComparison.OrdinalIgnoreCase)
                    || value == "1");
        }

        // Deletes a previously uploaded QR image. Only files inside the dedicated
        // payment-QR folder are touched, so a corrupted path can never delete
        // something else on disk.
        private void DeletePaymentQrFile(string qrImagePath)
        {
            const string folder = "/Uploads/PaymentQr/";
            if (string.IsNullOrWhiteSpace(qrImagePath)
                || !qrImagePath.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                string physicalPath = Server.MapPath("~" + qrImagePath);
                if (System.IO.File.Exists(physicalPath))
                {
                    System.IO.File.Delete(physicalPath);
                }
            }
            catch
            {
                // A missing/unreadable old image must never block saving the settings.
            }
        }

        public ActionResult PickupHistory()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var viewModel = new WasteProducerDashboardViewModel
            {
                RecentActivities = BuildRecentActivity(userId.Value, null)
            };

            return View(viewModel);
        }

        private List<ViewModels.RecentActivityItem> BuildRecentActivity(int userId, int? take)
        {
            var listingIds = db.WasteListings
                .Where(w => w.UserId == userId)
                .Select(l => l.Id)
                .ToList();

            var orderActivity = db.Orders
                .Where(o => listingIds.Contains(o.ProductID))
                .OrderByDescending(o => o.OrderDate)
                .ToList()
                .Select(o => new ViewModels.RecentActivityItem
                {
                    Id = o.OrderID,
                    ListingId = o.ProductID,
                    Title = o.ProductName,
                    Subtitle = "Order by " + o.BuyerName,
                    Status = o.Status,
                    Date = o.OrderDate
                });

            var exchangeActivity = db.ExchangeRequests
                .Where(r => listingIds.Contains(r.ListingId))
                .OrderByDescending(r => r.RequestDate)
                .ToList()
                .Select(r => new ViewModels.RecentActivityItem
                {
                    Id = r.Id,
                    ListingId = r.ListingId,
                    Title = r.ListingTitle,
                    Subtitle = "Transaction by " + r.BuyerName,
                    Status = r.Status,
                    Date = r.RequestDate
                });

            IQueryable<ViewModels.RecentActivityItem> merged = orderActivity
                .Concat(exchangeActivity)
                .AsQueryable()
                .OrderByDescending(a => a.Date);

            return (take.HasValue ? merged.Take(take.Value) : merged).ToList();
        }

        public ActionResult Reports(DateTime? from, DateTime? to)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);
            ViewBag.BusinessName = profile != null && !string.IsNullOrEmpty(profile.BusinessName)
                ? profile.BusinessName : "Producer";

            var model = BuildProducerReport(userId.Value, from, to);
            return View(model);
        }

        public ActionResult ExportReports(DateTime? from, DateTime? to)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var model = BuildProducerReport(userId.Value, from, to);
            var rows = new List<string[]>
            {
                new[] { "Order ID", "Date", "Buyer", "Product", "Quantity", "Unit", "Total (MMK)", "Status", "Payment" }
            };
            foreach (var order in model.RecentOrders)
            {
                rows.Add(new[]
                {
                    order.OrderID.ToString(),
                    order.OrderDate.ToString("yyyy-MM-dd"),
                    order.BuyerName ?? "",
                    order.ProductName ?? "",
                    order.RequestedQuantity.ToString("0.##"),
                    order.Unit ?? "",
                    order.TotalAmount.ToString("0.##"),
                    order.Status ?? "",
                    order.PaymentStatus ?? ""
                });
            }
            rows.Add(new string[0]);
            rows.Add(new[] { "Total orders", model.TotalOrders.ToString() });
            rows.Add(new[] { "Completed", model.CompletedOrders.ToString() });
            rows.Add(new[] { "Cancelled", model.CancelledOrders.ToString() });
            rows.Add(new[] { "Revenue (MMK)", model.Revenue.ToString("0.##") });
            rows.Add(new[] { "Total quantity", model.TotalQuantity.ToString("0.##") });

            string csv = CsvExportHelper.Build(rows);
            return File(new System.Text.UTF8Encoding(true).GetBytes(csv),
                "text/csv", CsvExportHelper.FileName("producer_report"));
        }

        private ReportViewModel BuildProducerReport(int userId, DateTime? from, DateTime? to)
        {
            DateTime toDate = (to ?? DateTime.Now).Date;
            DateTime fromDate = (from ?? toDate.AddDays(-90)).Date;
            if (fromDate > toDate)
            {
                DateTime swap = fromDate;
                fromDate = toDate;
                toDate = swap;
            }
            DateTime toEnd = toDate.AddDays(1).AddSeconds(-1);

            var listingIds = db.WasteListings
                .Where(l => l.UserId == userId)
                .Select(l => l.Id)
                .ToList();
            var categories = db.WasteListings
                .Where(l => l.UserId == userId)
                .Select(l => new { l.Id, l.Category })
                .ToDictionary(l => l.Id, l => l.Category);

            var orders = db.Orders
                .Where(o => listingIds.Contains(o.ProductID)
                            && o.OrderDate >= fromDate && o.OrderDate <= toEnd)
                .OrderByDescending(o => o.OrderDate)
                .ToList();

            var model = new ReportViewModel
            {
                From = fromDate,
                To = toDate,
                IsAdmin = false,
                TotalOrders = orders.Count,
                CompletedOrders = orders.Count(o => string.Equals(o.Status, "Completed", StringComparison.OrdinalIgnoreCase)),
                PendingOrders = orders.Count(o => string.Equals(o.Status, "Pending", StringComparison.OrdinalIgnoreCase)
                                                 || string.Equals(o.Status, "Approved", StringComparison.OrdinalIgnoreCase)
                                                 || string.Equals(o.Status, "Delivered", StringComparison.OrdinalIgnoreCase)),
                CancelledOrders = orders.Count(o => string.Equals(o.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)
                                                   || string.Equals(o.Status, "Rejected", StringComparison.OrdinalIgnoreCase)
                                                   || string.Equals(o.Status, "Expired", StringComparison.OrdinalIgnoreCase)),
                RecentOrders = orders.Take(200).ToList()
            };

            var billable = orders.Where(o =>
                string.Equals(o.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(o.Status, "Delivered", StringComparison.OrdinalIgnoreCase)
                || string.Equals(o.PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase)).ToList();

            model.Revenue = billable.Sum(o => o.TotalAmount);
            model.TotalQuantity = orders.Sum(o => o.RequestedQuantity);
            model.AverageOrderValue = billable.Count > 0 ? model.Revenue / billable.Count : 0;

            model.ByCategory = orders
                .GroupBy(o =>
                {
                    string cat;
                    return categories.TryGetValue(o.ProductID, out cat) && !string.IsNullOrEmpty(cat)
                        ? cat : "Uncategorised";
                })
                .Select(g => new CategoryReportRow
                {
                    Category = g.Key,
                    Orders = g.Count(),
                    Quantity = g.Sum(o => o.RequestedQuantity),
                    Revenue = g.Where(o => billable.Contains(o)).Sum(o => o.TotalAmount)
                })
                .OrderByDescending(r => r.Revenue)
                .ThenByDescending(r => r.Quantity)
                .ToList();

            model.Monthly = orders
                .GroupBy(o => o.OrderDate.ToString("yyyy-MM"))
                .OrderBy(g => g.Key)
                .Select(g => new MonthlyReportRow
                {
                    Month = g.Key,
                    Orders = g.Count(),
                    Quantity = g.Sum(o => o.RequestedQuantity),
                    Revenue = g.Where(o => billable.Contains(o)).Sum(o => o.TotalAmount)
                })
                .ToList();

            model.TopBuyers = orders
                .GroupBy(o => string.IsNullOrEmpty(o.BuyerName) ? "Guest" : o.BuyerName)
                .Select(g => new BuyerReportRow
                {
                    Buyer = g.Key,
                    Orders = g.Count(),
                    Total = g.Sum(o => o.TotalAmount)
                })
                .OrderByDescending(r => r.Total)
                .Take(10)
                .ToList();

            return model;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}