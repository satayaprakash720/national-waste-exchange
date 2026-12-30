using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using NationalWasteExchange.ViewModels;
using NationalWasteExchange.Data;
using NationalWasteExchange.Models;
using NationalWasteExchange.Helpers;

namespace NationalWasteExchange.Controllers
{
    public class HomeController : Controller
    {
        private NationalWasteExchange.Data.ApplicationDbContext db = new NationalWasteExchange.Data.ApplicationDbContext();

        // Admin Controller က လှမ်းယူသုံးနိုင်ရန် static list
        public static List<ContactMessage> _contactMessages = new List<ContactMessage>();

        // GET: Home/Index
        public ActionResult Index(string searchQuery, string selectedCategory, int? page, bool browse = false,
            int? maxDistanceKm = null)
        {
            // Admins stay inside the portal; they cannot browse the public marketplace.
            // Producer / Home accounts are normally bounced to their own dashboard, but
            // when a dashboard link opens the site with browse=true they are allowed to
            // view and search the marketplace as a visitor. Recyclers may open the public
            // home page directly (for example from the "Waste Material Exchange" link on
            // their dashboard), so they are not redirected here.
            string role = Session["Role"] != null ? Session["Role"].ToString() : "";
            if (!browse)
            {
                if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Dashboard", "Admin");
                }
                if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Index", "WasteProducer");
                }
            }

            int pageNum = (page ?? 1) < 1 ? 1 : (page ?? 1);
            int pageSize = 12;
            var paged = GetPagedListings(searchQuery, selectedCategory, pageNum, pageSize,
                maxDistanceKm);

            // Dynamically retrieve unique categories from listings database
            ViewBag.Categories = GetCategories();

            // Recent searches for the signed-in user (account-saved, max 5).
            ViewBag.RecentSearches = GetRecentSearches();

            var viewModel = new MarketplaceViewModel
            {
                Listings = paged.Items,
                SearchQuery = searchQuery,
                SelectedCategory = selectedCategory,
                MaxDistanceKm = maxDistanceKm,
                Page = pageNum,
                PageSize = pageSize,
                TotalItems = paged.Total,
                TotalPages = (int)Math.Ceiling((double)paged.Total / pageSize),
                FeaturedListings = GetFeaturedListings()
            };

            ApplyDistanceState(viewModel);

            return View(viewModel);
        }

        // GET: Home/SearchListings (Called via AJAX auto-search)
        public ActionResult SearchListings(string searchQuery, string selectedCategory, int? page, bool browse = false,
            int? maxDistanceKm = null)
        {
            string role = Session["Role"] != null ? Session["Role"].ToString() : "";
            if (!browse)
            {
                if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Dashboard", "Admin");
                }
                if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Index", "WasteProducer");
                }
                if (string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Index", "Recycler");
                }
            }

            int pageNum = (page ?? 1) < 1 ? 1 : (page ?? 1);
            int pageSize = 12;
            var paged = GetPagedListings(searchQuery, selectedCategory, pageNum, pageSize,
                maxDistanceKm);

            // Return the cards AND the pagination so Prev/Next and the page numbers
            // are always rebuilt for the current result set.
            var ajaxModel = new MarketplaceViewModel
            {
                Listings = paged.Items,
                SearchQuery = searchQuery,
                SelectedCategory = selectedCategory,
                MaxDistanceKm = maxDistanceKm,
                Page = pageNum,
                PageSize = pageSize,
                TotalItems = paged.Total,
                TotalPages = (int)Math.Ceiling((double)paged.Total / pageSize)
            };

            ApplyDistanceState(ajaxModel);

            return PartialView("_MarketplaceResults", ajaxModel);
        }

        public ActionResult About()
        {
            ViewBag.Message = "Waste Exchange Portal connects waste producers with buyers to minimize environmental impact.";
            return View();
        }

        public ActionResult FAQ()
        {
            ViewBag.Title = "FAQ";
            return View();
        }

        // Public map showing all producers with real lat/lng coordinates.
        public ActionResult Map()
        {
            // Pass the signed-in user's saved business location so the map's
            // "Use My Current Location" can use their real GPS coordinates.
            int? userId = Session["UserId"] as int?;
            double? myLat = null, myLng = null;
            if (userId != null)
            {
                var bp = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);
                if (bp != null && bp.Latitude != 0 && bp.Longitude != 0)
                {
                    myLat = bp.Latitude;
                    myLng = bp.Longitude;
                }
            }
            ViewBag.MyLatitude = myLat;
            ViewBag.MyLongitude = myLng;
            ViewBag.MyName = null;
            ViewBag.MyUserId = userId;
            ViewBag.IsLoggedIn = userId != null;
            ViewBag.BizProfileUrl = null;
            if (userId != null)
            {
                var role = db.Users.Where(u => u.UserId == userId.Value).Select(u => u.Role).FirstOrDefault();
                if (role == "Recycler") { ViewBag.BizProfileUrl = Url.Action("BusinessProfile", "Recycler"); }
                else if (role == "Producer" || role == "Home") { ViewBag.BizProfileUrl = Url.Action("BusinessProfile", "WasteProducer"); }
            }
            return View();
        }

        // JSON feed of map pins: producers only. Recyclers never appear in this feed -
        // a signed-in user's own location is rendered client-side as a separate
        // "Your Location" pin that is used purely as the distance/zoom origin.
        [HttpGet]
        public JsonResult MapMarkers()
        {
            var markers = (from bp in db.BusinessProfiles
                           join u in db.Users on bp.UserId equals u.UserId
                           where (u.Role == "Producer" || u.Role == "Home")
                                 && bp.Latitude != 0 && bp.Longitude != 0
                           select new
                           {
                               id = u.UserId,
                               name = bp.BusinessName ?? (u.FullName ?? u.Email),
                               role = u.Role,
                               address = bp.Address ?? "",
                               city = bp.City ?? "",
                               region = bp.Region ?? "",
                               lat = bp.Latitude,
                               lng = bp.Longitude,
                               photoUrl = bp.ProfileImagePath ?? ""
                           }).ToList();

            var producerIds = markers.Select(m => m.id).ToList();
            var listingPhotoByUser = db.WasteListings
                .Where(l => producerIds.Contains(l.UserId) && l.Status == "Approved" && l.Quantity > 0
                       && (l.ImagePath != null || l.ImageUrl != null))
                .GroupBy(l => l.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => x.ImagePath ?? x.ImageUrl).FirstOrDefault(s => !string.IsNullOrEmpty(s))
                );
            var listingsByUser = db.WasteListings
                .Where(l => producerIds.Contains(l.UserId) && l.Status == "Approved" && l.Quantity > 0)
                .GroupBy(l => l.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => (object)g.Select(l => new
                    {
                        title = l.Title,
                        qty = l.Quantity,
                        unit = l.Unit,
                        price = l.PricePerUnit
                    }).ToList()
                );

            var enriched = markers.Select(m => new
            {
                m.id,
                m.name,
                m.role,
                m.address,
                m.city,
                m.region,
                m.lat,
                m.lng,
                profileUrl = "/Home/ProducerProfile/" + m.id,
                photo = !string.IsNullOrEmpty(m.photoUrl)
                    ? m.photoUrl
                    : (listingPhotoByUser.ContainsKey(m.id) ? listingPhotoByUser[m.id] : ""),
                materials = listingsByUser.ContainsKey(m.id) ? listingsByUser[m.id] : new List<object>()
            }).ToList();

            return Json(enriched, JsonRequestBehavior.AllowGet);
        }

        public ActionResult Contact()
        {
            ViewBag.Message = "Get in touch with the Waste Exchange support team.";

            // The contact form is for signed-in users only. Guests are asked to
            // log in first and then brought straight back to this page.
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account",
                    new { returnUrl = Url.Action("Contact", "Home") });
            }

            // Prefill (but keep editable) the form with the account's name and
            // email/phone so the user does not have to retype them.
            ViewBag.IsLoggedIn = true;
            ViewBag.PrefillName = "";
            ViewBag.PrefillEmail = "";

            var user = db.Users.Find(userId.Value);
            if (user != null)
            {
                ViewBag.PrefillName = !string.IsNullOrWhiteSpace(user.FullName)
                    ? user.FullName
                    : (!string.IsNullOrWhiteSpace(user.CompanyName) ? user.CompanyName : user.Email);
                ViewBag.PrefillEmail = !string.IsNullOrWhiteSpace(user.Email)
                    ? user.Email
                    : user.PhoneNumber;
            }

            return View();
        }

        // GET: Home/Details/185 (full-page listing details with a Buy Now action)
        public ActionResult Details(int id)
        {
            var listing = db.WasteListings.AsNoTracking().FirstOrDefault(l => l.Id == id);
            if (listing == null)
            {
                return HttpNotFound();
            }

            var model = new WasteListingItem
            {
                Id = listing.Id,
                UserId = listing.UserId,
                Title = listing.Title,
                Category = listing.Category,
                Quantity = listing.Quantity,
                Unit = listing.Unit,
                PricePerUnit = listing.PricePerUnit,
                Location = listing.Location,
                ProducerName = listing.ProducerName,
                Status = listing.Status,
                Description = listing.Description,
                ImageUrl = listing.ImageUrl,
                ImagePath = listing.ImagePath,
                Latitude = listing.Latitude,
                Longitude = listing.Longitude
            };

            // Attach the seller's registered business profile + account email so the
            // seller block shows real company info instead of a bare listing name.
            var profile = db.BusinessProfiles.AsNoTracking()
                              .FirstOrDefault(bp => bp.UserId == listing.UserId);
            if (profile != null)
            {
                model.BusinessName = profile.BusinessName;
                model.BusinessAddress = profile.Address;
                model.BusinessCity = profile.City;
                model.BusinessRegion = profile.Region;

                if (string.IsNullOrEmpty(model.Location))
                {
                    model.Location = string.Join(", ",
                        new[] { profile.Region, profile.City }
                            .Where(s => !string.IsNullOrWhiteSpace(s)));
                }
            }

            if (string.IsNullOrEmpty(model.ProducerName) && profile != null)
            {
                model.ProducerName = profile.BusinessName;
            }

            var seller = db.Users.AsNoTracking().FirstOrDefault(u => u.UserId == listing.UserId);
            if (seller != null)
            {
                model.ProducerEmail = seller.Email;
            }

            // Let the page show a filled bookmark when this listing is already saved.
            int detailUserId;
            if (Session["UserId"] != null && int.TryParse(Session["UserId"].ToString(), out detailUserId))
            {
                model.IsFavorite = db.Favorites.AsNoTracking()
                    .Any(f => f.UserId == detailUserId && f.ListingId == id);
            }

            return View(model);
        }

        // GET: Home/BuyNow/1 (ဝယ်ယူရန် Form ကို ပြသပေးခြင်း)
        public ActionResult BuyNow(int id)
        {
            // A logged-in account (Recycler) is required to place an order.
            if (Session["UserId"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            string role = Session["Role"] != null ? Session["Role"].ToString() : "";
            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Dashboard", "Admin");
            }
            if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Index", "WasteProducer");
            }

            var listing = db.WasteListings.Find(id);
            if (listing == null)
            {
                return HttpNotFound();
            }

            // Auto-fill the buyer's name and phone from their account / business profile.
            string buyerName = "";
            string buyerPhone = "";
            string buyerAddress = "";

            if (Session["UserId"] != null)
            {
                int sessionUserId = Convert.ToInt32(Session["UserId"]);
                var user = db.Users.Find(sessionUserId);
                if (user != null)
                {
                    buyerPhone = user.PhoneNumber ?? "";
                    var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == sessionUserId);
                    if (profile != null)
                    {
                        if (!string.IsNullOrEmpty(profile.BusinessName))
                        {
                            buyerName = profile.BusinessName;
                        }

                        // Delivery address is pre-filled from the business profile so the
                        // buyer does not have to retype it on every order. Still editable.
                        var parts = new List<string>();
                        if (!string.IsNullOrWhiteSpace(profile.Address)) parts.Add(profile.Address.Trim());
                        if (!string.IsNullOrWhiteSpace(profile.City)) parts.Add(profile.City.Trim());
                        if (!string.IsNullOrWhiteSpace(profile.Region)) parts.Add(profile.Region.Trim());
                        buyerAddress = string.Join(", ", parts.Distinct());
                    }

                    if (string.IsNullOrEmpty(buyerName) && !string.IsNullOrEmpty(user.FullName))
                    {
                        buyerName = user.FullName;
                    }
                    else if (string.IsNullOrEmpty(buyerName) && !string.IsNullOrEmpty(user.CompanyName))
                    {
                        buyerName = user.CompanyName;
                    }
                    else if (string.IsNullOrEmpty(buyerName))
                    {
                        buyerName = user.FullName ?? user.Email;
                    }
                }
            }

            var orderModel = new Order
            {
                ProductID = listing.Id,
                ProductName = listing.Title,
                Price = listing.PricePerUnit,
                Unit = listing.Unit,
                RequestedQuantity = 1, // Default Quantity
                AvailableQuantity = listing.Quantity, 
                TotalAmount = listing.PricePerUnit * 1,
                BuyerName = buyerName,
                BuyerPhone = buyerPhone,
                DeliveryAddress = buyerAddress,
                PaymentMethod = ""
            };

            // Real product image for the summary card (matching marketplace fallback).
            ViewBag.ListingImage = !string.IsNullOrEmpty(listing.ImagePath)
                ? listing.ImagePath
                : !string.IsNullOrEmpty(listing.ImageUrl)
                    ? listing.ImageUrl
                    : "/Content/images/placeholder.svg";

            return View(orderModel);
        }

        // POST: Home/BuyNow (ဝယ်ယူသူ ပို့လိုက်သည့် Data များကို သိမ်းဆည်းခြင်း)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult BuyNow(Order model)
        {
            // A logged-in account (Recycler) is required to place an order.
            if (Session["UserId"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            string role = Session["Role"] != null ? Session["Role"].ToString() : "";
            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Dashboard", "Admin");
            }
            if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Index", "WasteProducer");
            }

            var listing = db.WasteListings.FirstOrDefault(l => l.Id == model.ProductID);
            if (listing == null)
            {
                TempData["ErrorMessage"] = "Listing not found or no longer available.";
                return RedirectToAction("Index");
            }

            if (ModelState.IsValid)
            {
                // Always take the price and unit of measurement from the listing in the
                // database. This keeps the order record faithful to the product and
                // prevents a posted (or stale) hidden field from changing either value.
                model.Price = listing.PricePerUnit;
                model.Unit = listing.Unit;
                model.ProductName = listing.Title;

                // စုစုပေါင်း ကျသင့်ငွေ တွက်ချက်ခြင်း
                model.TotalAmount = model.RequestedQuantity * model.Price;
                model.CreatedAt = DateTime.Now;
                model.OrderDate = DateTime.Now;
                model.Status = "Pending";
                model.AvailableQuantity = listing.Quantity;
                model.PaymentStatus = "Unpaid";
                model.UserId = Session["UserId"] != null ? Convert.ToInt32(Session["UserId"]) : 0;

                // Ensure the requested quantity is at least 1 and does not exceed what is available.
                if (model.RequestedQuantity < 1)
                {
                    TempData["ErrorMessage"] = "Requested quantity must be at least 1.";
                    return RedirectToAction("BuyNow", new { id = model.ProductID });
                }
                if (model.RequestedQuantity > listing.Quantity)
                {
                    TempData["ErrorMessage"] = "Requested quantity exceeds available stock.";
                    return RedirectToAction("BuyNow", new { id = model.ProductID });
                }

                // Reduce available stock and mark the listing as sold out when it runs out.
                // The model requires Quantity >= 0.01, so a sold-out listing is floored at 0.01
                // and hidden from the marketplace by its Status no longer being "Approved".
                decimal remaining = listing.Quantity - model.RequestedQuantity;
                if (remaining <= 0)
                {
                    listing.Quantity = 0.01m;
                    listing.Status = "Completed";
                }
                else
                {
                    listing.Quantity = remaining;
                }

                // Save the order and the stock reduction atomically so an order is never
                // recorded without the corresponding stock being reduced.
                // Only redirect to My Orders after the database write has completed.
                try
                {
                    db.Orders.Add(model);
                    db.SaveChanges();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError("BuyNow save failed: " + ex);
                    TempData["ErrorMessage"] = "We could not save your order. Please try again.";
                    return RedirectToAction("BuyNow", new { id = model.ProductID });
                }

                TempData["SuccessMessage"] = "Your order has been placed successfully!";
                return RedirectToAction("MyOrders", "Recycler");
            }
            return View(model);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]

        public ActionResult SendMessage(ContactMessage model)
        {
            bool isAjax = Request.IsAjaxRequest();

            // Only signed-in users may submit the contact form. A guest still gets
            // a sensible answer if they post directly (e.g. with an expired session).
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                if (isAjax)
                {
                    Response.StatusCode = 401;
                    return Json(new
                    {
                        success = false,
                        message = "Please log in to send a message.",
                        messageMy = Localization.ToMyanmar("Please log in to send a message."),
                        login = true
                    });
                }
                return RedirectToAction("Login", "Account",
                    new { returnUrl = Url.Action("Contact", "Home") });
            }

            // If the model is valid, save the message.
            if (ModelState.IsValid)
            {
                model.UserId = userId.Value;
                model.CreatedAt = DateTime.Now;
                _contactMessages.Add(model);
                db.ContactMessages.Add(model);
                db.SaveChanges();

                // A contact form message is also a support conversation. Create it
                // (or reopen the existing one) so the inquiry is already waiting in
                // the member's Messages page before an admin replies.
                try
                {
                    var me = db.Users.FirstOrDefault(u => u.UserId == userId.Value);
                    int adminId = SupportThreadHelper.FindAdminId(db);
                    if (me != null && adminId > 0
                        && !string.Equals(me.Role, "Admin", StringComparison.OrdinalIgnoreCase))
                    {
                        var thread = SupportThreadHelper.AddUserMessage(
                            db, me, adminId, model.Subject, model.Message, model.CreatedAt, false);

                        if (thread != null)
                        {
                            NotificationHelper.Notify(db, adminId, "Message",
                                "New support message",
                                "A member sent a new message through the contact form.",
                                "/Messages/Thread/" + thread.Id);
                        }
                    }
                }
                catch (Exception ex)
                {
                    // The contact message is already saved; the inbox copy is a
                    // convenience and must not make the form look like it failed.
                    System.Diagnostics.Trace.TraceError("Support conversation create failed: " + ex);
                }

                // Return JSON for AJAX requests (used by the async form).
                if (isAjax)
                {
                    return Json(new
                    {
                        success = true,
                        message = "Message sent successfully!",
                        messageMy = Localization.ToMyanmar("Message sent successfully!")
                    });
                }

                // For normal (non-AJAX) form posts, redirect back to Contact
                // with a TempData success message so it shows a popup.
                TempData["SuccessMessage"] = "Message sent successfully! We will get back to you soon.";
                return RedirectToAction("Contact");
            }

            if (isAjax)
            {
                return Json(new
                {
                    success = false,
                    message = "Invalid data submitted.",
                    messageMy = Localization.ToMyanmar("Invalid data submitted.")
                });
            }
            return RedirectToAction("Contact");
        }

        // Helper: Fetch distinct categories dynamically (cached for 5 minutes)
        private List<string> GetCategories()
        {
            string cacheKey = "MarketplaceCategories";
            var cached = HttpContext.Cache[cacheKey] as List<string>;
            if (cached != null)
            {
                return cached;
            }

            var categories = db.WasteListings
                .Where(item => item != null && !string.IsNullOrEmpty(item.Category))
                .Select(item => item.Category)
                .Distinct()
                .OrderBy(cat => cat)
                .ToList();

            categories.Insert(0, "All Categories");

            HttpContext.Cache.Insert(cacheKey, categories, null,
                DateTime.Now.AddMinutes(5), TimeSpan.Zero);
            return categories;
        }

        // Helper: Filter listings by query and category with paging.
        private PagedListings GetPagedListings(string searchQuery, string selectedCategory, int page, int pageSize,
            int? maxDistanceKm = null)
        {
            // Base query on approved, in-stock listings (read-only, no tracking).
            var query = db.WasteListings
                .AsNoTracking()
                .Where(item => item.Status == "Approved" && item.Quantity > 0);

            if (!string.IsNullOrEmpty(selectedCategory) && selectedCategory != "All Categories")
            {
                query = query.Where(item =>
                    item.Category != null && item.Category.Equals(selectedCategory, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrEmpty(searchQuery))
            {
                string term = searchQuery.Trim().ToLower();
                query = query.Where(item =>
                    (item.Title != null && item.Title.ToLower().Contains(term)) ||
                    (item.Category != null && item.Category.ToLower().Contains(term)) ||
                    (item.Location != null && item.Location.ToLower().Contains(term)) ||
                    (item.ProducerName != null && item.ProducerName.ToLower().Contains(term)));
            }

            // Newest listings first.
            query = query.OrderByDescending(item => item.Id);

            bool distanceFilter = maxDistanceKm.HasValue && maxDistanceKm.Value > 0 && GetCurrentUserLocation() != null;
            Func<IQueryable<WasteListing>, List<WasteListingItem>> project = q => q
                .Select(item => new WasteListingItem
                {
                    Id = item.Id,
                    UserId = item.UserId,
                    Title = item.Title,
                    Category = item.Category,
                    Quantity = item.Quantity,
                    Unit = item.Unit,
                    PricePerUnit = item.PricePerUnit,
                    Location = item.Location,
                    ProducerName = item.ProducerName,
                    Status = item.Status,
                    Description = item.Description,
                    ImageUrl = item.ImageUrl,
                    ImagePath = item.ImagePath,
                    Latitude = item.Latitude,
                    Longitude = item.Longitude
                })
                .ToList();

            List<WasteListingItem> listings;
            int total;

            if (distanceFilter)
            {
                // Distance is computed from the signed-in user's business profile.
                // Load the filtered set, attach coordinates, filter, then page so
                // counts and page numbers stay consistent.
                var all = project(query);
                AttachProducerInfo(all);
                int radius = maxDistanceKm.Value;
                all = all.Where(l => l.HasCoordinates && l.DistanceKm >= 0 && l.DistanceKm <= radius).ToList();
                total = all.Count;
                listings = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();
                AttachFavorites(listings);
                return new PagedListings { Items = listings, Total = total };
            }

            total = query.Count();
            listings = project(query.Skip((page - 1) * pageSize).Take(pageSize));

            // Attach the producer's registered business profile so the marketplace
            // cards show real company info and search works by location.
            AttachProducerInfo(listings);
            AttachFavorites(listings);
            return new PagedListings { Items = listings, Total = total };
        }

        // Helper: coordinates of the signed-in user's business profile, if any.
        private double[] GetCurrentUserLocation()
        {
            var location = GetUserLocationInfo();
            return location == null ? null : new[] { location.Latitude, location.Longitude };
        }

        // Helper: location + display name of the signed-in user's business.
        private UserLocationInfo GetUserLocationInfo()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return null;
            }

            var profile = db.BusinessProfiles
                .AsNoTracking()
                .Where(bp => bp.UserId == userId.Value)
                .Select(bp => new UserLocationInfo
                {
                    Latitude = bp.Latitude,
                    Longitude = bp.Longitude,
                    Name = bp.BusinessName,
                    City = bp.City
                })
                .FirstOrDefault();

            if (profile == null || (profile.Latitude == 0 && profile.Longitude == 0))
            {
                return null;
            }

            return profile;
        }

        // Helper: explain the state of the "Within (km)" filter to the view.
        // The actual filtering happens in GetPagedListings; this only tells the
        // visitor whether their business location is available and whether the
        // distance restriction was applied.
        private void ApplyDistanceState(MarketplaceViewModel model)
        {
            if (model == null) return;

            model.IsUserLoggedIn = Session["UserId"] != null;
            var location = GetUserLocationInfo();
            model.HasUserLocation = location != null;
            if (location != null)
            {
                model.UserLocationName = !string.IsNullOrWhiteSpace(location.Name)
                    ? location.Name
                    : location.City;
            }

            if (!model.MaxDistanceKm.HasValue || model.MaxDistanceKm.Value <= 0)
            {
                return;
            }

            model.DistanceFilterRequested = true;

            if (!model.IsUserLoggedIn)
            {
                model.DistanceFilterMessage = string.Format(
                    Localization.L("Sign in and add your business location to show only materials within {0} km of you."),
                    model.MaxDistanceKm.Value);
                return;
            }

            if (location == null)
            {
                model.DistanceFilterMessage = Localization.L(
                    "Your business profile does not have a map location yet. Set your business location to filter materials by distance.");
                return;
            }

            model.DistanceFilterApplied = true;
            model.DistanceFilterMessage = string.Format(
                Localization.L("Showing materials within {0} km of {1}."),
                model.MaxDistanceKm.Value,
                string.IsNullOrWhiteSpace(model.UserLocationName)
                    ? Localization.L("your business location")
                    : model.UserLocationName);
        }

        // Helper: attach real business profile + account email to listing cards.
        private void AttachProducerInfo(List<WasteListingItem> listings)
        {
            if (listings == null || listings.Count == 0)
            {
                return;
            }

            var userIds = listings.Select(l => l.UserId).Distinct().ToList();
            var businessProfiles = db.BusinessProfiles
                .AsNoTracking()
                .Where(bp => userIds.Contains(bp.UserId))
                .ToDictionary(bp => bp.UserId, bp => bp);
            var users = db.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .ToDictionary(u => u.UserId, u => u.Email);
            var origin = GetCurrentUserLocation();

            foreach (var item in listings)
            {
                BusinessProfile profile = null;
                if (businessProfiles.TryGetValue(item.UserId, out profile))
                {
                    item.BusinessName = profile.BusinessName;
                    item.BusinessAddress = profile.Address;
                    item.BusinessCity = profile.City;
                    item.BusinessRegion = profile.Region;
                }
                string email;
                if (users.TryGetValue(item.UserId, out email))
                {
                    item.ProducerEmail = email;
                }
                if (origin != null)
                {
                    // Prefer the pickup coordinates stored on the listing; fall back
                    // to the producer's registered business location so distance
                    // filtering still works for older listings without coords.
                    double lat = item.Latitude;
                    double lng = item.Longitude;
                    if ((lat == 0 && lng == 0) && profile != null)
                    {
                        lat = profile.Latitude;
                        lng = profile.Longitude;
                    }

                    if (lat != 0 || lng != 0)
                    {
                        item.Latitude = lat;
                        item.Longitude = lng;
                        item.HasCoordinates = true;
                        item.DistanceKm = HaversineKm(origin[0], origin[1], lat, lng);
                    }
                }
            }
        }

        private void AttachFavorites(List<WasteListingItem> listings)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null || listings == null || listings.Count == 0)
            {
                return;
            }

            var ids = listings.Select(l => l.Id).ToList();
            var favorites = db.Favorites
                .AsNoTracking()
                .Where(f => f.UserId == userId.Value && ids.Contains(f.ListingId))
                .Select(f => f.ListingId)
                .ToList();

            var set = new HashSet<int>(favorites);
            foreach (var item in listings)
            {
                item.IsFavorite = set.Contains(item.Id);
            }
        }

        private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
        {
            const double earthRadiusKm = 6371.0;
            double dLat = (lat2 - lat1) * Math.PI / 180.0;
            double dLon = (lon2 - lon1) * Math.PI / 180.0;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                     + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0)
                     * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        // Helper: pick homepage featured materials from real demand signals.
        // Popularity is measured from Orders (completed + in-progress) and
        // ExchangeRequestItems. Rejected/cancelled activity is ignored.
        // The number of featured listings is not fixed: every listing within the
        // top demand band is included, so the section grows/shrinks with real use.
        private List<WasteListingItem> GetFeaturedListings()
        {
            var candidates = db.WasteListings
                .AsNoTracking()
                .Where(l => l.Status == "Approved" && l.Quantity > 0 && l.PricePerUnit > 0)
                .ToList();

            if (candidates.Count == 0)
            {
                return new List<WasteListingItem>();
            }

            var candidateIds = candidates.Select(l => l.Id).ToList();
            var demand = new Dictionary<int, DemandInfo>();

            var orders = db.Orders
                .AsNoTracking()
                .Where(o => candidateIds.Contains(o.ProductID))
                .Select(o => new { o.ProductID, o.Status, o.RequestedQuantity, o.OrderDate })
                .ToList();

            foreach (var order in orders)
            {
                bool cancelled = string.Equals(order.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)
                              || string.Equals(order.Status, "Rejected", StringComparison.OrdinalIgnoreCase);
                if (cancelled)
                {
                    continue;
                }

                bool completed = string.Equals(order.Status, "Completed", StringComparison.OrdinalIgnoreCase);
                bool active = string.Equals(order.Status, "Pending", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(order.Status, "Approved", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(order.Status, "Delivered", StringComparison.OrdinalIgnoreCase);
                if (!completed && !active)
                {
                    continue;
                }

                DemandInfo info = GetDemandInfo(demand, order.ProductID);
                if (completed)
                {
                    info.CompletedOrders++;
                }
                else
                {
                    info.ActiveOrders++;
                }
                info.OrderedQuantity += (double)order.RequestedQuantity;
                if (order.OrderDate > info.LastActivity)
                {
                    info.LastActivity = order.OrderDate;
                }
            }

            var requests = db.ExchangeRequests
                .AsNoTracking()
                .Where(r => candidateIds.Contains(r.ListingId))
                .Select(r => new { r.ListingId, r.Status, r.RequestedQuantity, r.Rating })
                .ToList();

            foreach (var request in requests)
            {
                bool cancelled = string.Equals(request.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)
                              || string.Equals(request.Status, "Rejected", StringComparison.OrdinalIgnoreCase);
                if (cancelled)
                {
                    continue;
                }

                DemandInfo info = GetDemandInfo(demand, request.ListingId);
                info.RequestCount++;
                info.RequestedQuantity += request.RequestedQuantity;
                if (request.Rating > 0)
                {
                    info.RatingSum += request.Rating;
                    info.RatingCount++;
                }
                info.LastActivity = DateTime.Now;
            }

            var scored = new List<FeaturedCandidate>();
            foreach (var listing in candidates)
            {
                DemandInfo info;
                if (!demand.TryGetValue(listing.Id, out info))
                {
                    info = new DemandInfo();
                }

                // Small "attractiveness" contribution (photo, description, stock,
                // freshness, complete seller info). It only breaks ties and gives
                // the section a sensible fallback before any order exists.
                double appeal = 0;
                if (!string.IsNullOrEmpty(listing.ImagePath) || !string.IsNullOrEmpty(listing.ImageUrl))
                {
                    appeal += 3;
                }
                if (!string.IsNullOrWhiteSpace(listing.Description) && listing.Description.Trim().Length >= 40)
                {
                    appeal += 2;
                }
                if (listing.Quantity >= 100)
                {
                    appeal += 1.5;
                }
                int ageDays = (DateTime.Now.Date - listing.CreatedAt.Date).Days;
                if (ageDays <= 30)
                {
                    appeal += 2.5;
                }
                else if (ageDays <= 90)
                {
                    appeal += 1;
                }
                if (!string.IsNullOrWhiteSpace(listing.Location) && !string.IsNullOrWhiteSpace(listing.ProducerName))
                {
                    appeal += 1.5;
                }

                scored.Add(new FeaturedCandidate
                {
                    Listing = listing,
                    Demand = info,
                    Score = info.EngagementScore + appeal
                });
            }

            List<FeaturedCandidate> selected;
            var engaged = scored
                .Where(c => c.Demand.EngagementScore > 0)
                .OrderByDescending(c => c.Score)
                .ThenByDescending(c => c.Demand.LastActivity)
                .ToList();

            if (engaged.Count > 0)
            {
                // Keep the real demand leaders. 25% of the leader's score is a
                // data-driven floor, not a fixed product count.
                double cutoff = engaged[0].Score * 0.25;
                selected = engaged.Where(c => c.Score >= cutoff).ToList();
            }
            else
            {
                // No order/request history yet: show the most complete, fresh real
                // listings (top quartile) instead of fake "popular" data.
                int take = Math.Max(1, (int)Math.Ceiling(scored.Count * 0.25));
                selected = scored
                    .OrderByDescending(c => c.Score)
                    .ThenByDescending(c => c.Listing.CreatedAt)
                    .Take(take)
                    .ToList();
            }

            var featured = selected.Select(c => new WasteListingItem
            {
                Id = c.Listing.Id,
                UserId = c.Listing.UserId,
                Title = c.Listing.Title,
                Category = c.Listing.Category,
                Quantity = c.Listing.Quantity,
                Unit = c.Listing.Unit,
                PricePerUnit = c.Listing.PricePerUnit,
                Location = c.Listing.Location,
                ProducerName = c.Listing.ProducerName,
                Status = c.Listing.Status,
                Description = c.Listing.Description,
                ImageUrl = c.Listing.ImageUrl,
                ImagePath = c.Listing.ImagePath,
                CompletedOrders = c.Demand.CompletedOrders,
                ActiveOrders = c.Demand.ActiveOrders,
                RequestCount = c.Demand.RequestCount
            }).ToList();

            AttachProducerInfo(featured);
            return featured;
        }

        private static DemandInfo GetDemandInfo(Dictionary<int, DemandInfo> demand, int listingId)
        {
            DemandInfo info;
            if (!demand.TryGetValue(listingId, out info))
            {
                info = new DemandInfo();
                demand[listingId] = info;
            }
            return info;
        }

        private class DemandInfo
        {
            public int CompletedOrders { get; set; }
            public int ActiveOrders { get; set; }
            public int RequestCount { get; set; }
            public double OrderedQuantity { get; set; }
            public double RequestedQuantity { get; set; }
            public double RatingSum { get; set; }
            public int RatingCount { get; set; }
            public DateTime LastActivity { get; set; }

            public double EngagementScore
            {
                get
                {
                    double rating = RatingCount > 0 ? RatingSum / RatingCount : 0;
                    return CompletedOrders * 120.0
                         + ActiveOrders * 45.0
                         + RequestCount * 70.0
                         + Math.Min(OrderedQuantity, 200.0) * 0.5
                         + Math.Min(RequestedQuantity, 200.0) * 0.25
                         + rating * 10.0;
                }
            }
        }

        private class FeaturedCandidate
        {
            public WasteListing Listing { get; set; }
            public DemandInfo Demand { get; set; }
            public double Score { get; set; }
        }

        // Helper: Filter for producer name + registered business address (location).
        private List<WasteListingItem> GetFilteredListings(string searchQuery, string selectedCategory)
        {
            return GetPagedListings(searchQuery, selectedCategory, 1, int.MaxValue).Items;
        }

        private class PagedListings
        {
            public List<WasteListingItem> Items { get; set; }
            public int Total { get; set; }
        }

        private class UserLocationInfo
        {
            public double Latitude { get; set; }
            public double Longitude { get; set; }
            public string Name { get; set; }
            public string City { get; set; }
        }

        private static bool ContainsSearchable(string value, string term)
        {
            return value != null && value.ToLower().Contains(term);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }

        private double AverageRating(int userId)
        {
            var ratings = db.ExchangeRequests
                .Where(r => r.ProducerRating > 0
                            && db.WasteListings.Any(l => l.Id == r.ListingId && l.UserId == userId))
                .Select(r => (int?)r.ProducerRating)
                .ToList();
            if (ratings.Count == 0 || ratings.All(v => v == null))
            {
                return 0;
            }
            var valid = ratings.Where(v => v.HasValue).Select(v => v.Value).ToList();
            return valid.Count == 0 ? 0 : valid.Average();
        }

        // Public producer profile (TikTok-style: header + all their listings)
        public ActionResult ProducerProfile(int id)
        {
            var user = db.Users.FirstOrDefault(u => u.UserId == id);
            if (user == null)
            {
                return HttpNotFound();
            }

            var profile = db.BusinessProfiles.FirstOrDefault(bp => bp.UserId == id);
            var listings = db.WasteListings
                             .Where(l => l.UserId == id && l.Status == "Approved" && l.Quantity > 0)
                             .OrderByDescending(l => l.Id)
                             .Select(l => new WasteListingItem
                             {
                                 Id = l.Id,
                                 UserId = l.UserId,
                                 Title = l.Title,
                                 Category = l.Category,
                                 Quantity = l.Quantity,
                                 Unit = l.Unit,
                                 PricePerUnit = l.PricePerUnit,
                                 Location = l.Location,
                                 ProducerName = l.ProducerName,
                                 Status = l.Status,
                                 Description = l.Description,
                                 ImageUrl = l.ImageUrl,
                                 ImagePath = l.ImagePath
                             })
                             .ToList();

            ViewBag.DisplayName = !string.IsNullOrEmpty(user.FullName) ? user.FullName : user.Email;
            ViewBag.ProfileUserId = id;
            ViewBag.Role = user.Role;
            ViewBag.Phone = user.PhoneNumber;
            ViewBag.Email = user.Email;
            ViewBag.BusinessName = profile != null ? profile.BusinessName : null;
            ViewBag.City = profile != null ? profile.City : null;
            ViewBag.Region = profile != null ? profile.Region : null;
            ViewBag.MemberSince = user.CreatedDate;
            ViewBag.Rating = AverageRating(id);
            ViewBag.ListingCount = listings.Sum(l => (int?)l.Quantity) ?? 0;
            ViewBag.ProfileImage = profile != null ? profile.ProfileImagePath : null;

            // Company verification badge (admins review companies in Admin > Company Verification).
            var verification = db.CompanyVerifications.FirstOrDefault(v => v.UserId == id);
            ViewBag.VerificationStatus = verification != null ? verification.VerificationStatus : null;
            ViewBag.DicaStatus = verification != null ? verification.DicaStatus : null;

            string location = null;
            if (profile != null)
            {
                location = string.Join(", ", new[] { profile.Region, profile.City }.Where(s => !string.IsNullOrWhiteSpace(s)));
            }
            if (string.IsNullOrEmpty(location))
            {
                location = listings.Select(l => l.Location).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            }
            ViewBag.Location = location;

            return View("Profile", listings);
        }

        // ------- Recent searches (account-saved) -------
        private int? CurrentUserId
        {
            get { return Session["UserId"] as int?; }
        }

        private List<RecentSearch> GetRecentSearches()
        {
            int? userId = CurrentUserId;
            if (userId == null) return new List<RecentSearch>();

            try
            {
                return db.RecentSearches
                         .Where(r => r.UserId == userId.Value)
                         .OrderByDescending(r => r.LastUsedAt)
                         .Take(5)
                         .ToList();
            }
            catch
            {
                return new List<RecentSearch>();
            }
        }

        // Shared JSON shape for the recent-search chips.
        private List<object> GetRecentSearchItems()
        {
            return GetRecentSearches()
                .Select(r => (object)new
                {
                    query = r.Query ?? "",
                    category = r.Category ?? "",
                    label = !string.IsNullOrEmpty(r.Query) ? r.Query : Localization.L(r.Category ?? "")
                })
                .ToList();
        }

        private void SaveRecentSearch(string searchQuery, string selectedCategory)
        {
            int? userId = CurrentUserId;
            if (userId == null) return;

            try
            {
                string query = (searchQuery ?? "").Trim();
                string category = (selectedCategory ?? "").Trim();

                if (string.Equals(category, "All Categories", StringComparison.OrdinalIgnoreCase))
                {
                    category = "";
                }

                // Nothing meaningful to save.
                if (query.Length == 0 && category.Length == 0) return;

                if (query.Length > 200) query = query.Substring(0, 200);
                if (category.Length > 100) category = category.Substring(0, 100);

                var rows = db.RecentSearches.Where(r => r.UserId == userId.Value).ToList();

                var existing = rows.FirstOrDefault(r =>
                    string.Equals(r.Query ?? "", query, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(r.Category ?? "", category, StringComparison.OrdinalIgnoreCase));

                if (existing != null)
                {
                    existing.Query = query;
                    existing.Category = category;
                    existing.LastUsedAt = DateTime.Now;
                }
                else
                {
                    db.RecentSearches.Add(new RecentSearch
                    {
                        UserId = userId.Value,
                        Query = query,
                        Category = category,
                        LastUsedAt = DateTime.Now
                    });
                }

                db.SaveChanges();

                // Keep only the 5 most recent searches for this user.
                var extra = db.RecentSearches
                              .Where(r => r.UserId == userId.Value)
                              .OrderByDescending(r => r.LastUsedAt)
                              .Skip(5)
                              .ToList();

                if (extra.Count > 0)
                {
                    db.RecentSearches.RemoveRange(extra);
                    db.SaveChanges();
                }
            }
            catch
            {
                // Search history must never break the marketplace.
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult RecordSearch(string searchQuery, string selectedCategory)
        {
            SaveRecentSearch(searchQuery, selectedCategory);
            return Json(new { ok = true, items = GetRecentSearchItems() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult ClearRecentSearches()
        {
            int? userId = CurrentUserId;
            if (userId != null)
            {
                try
                {
                    var rows = db.RecentSearches.Where(r => r.UserId == userId.Value).ToList();
                    if (rows.Count > 0)
                    {
                        db.RecentSearches.RemoveRange(rows);
                        db.SaveChanges();
                    }
                }
                catch
                {
                }
            }

            return Json(new { ok = true });
        }

        // Renders notification badges for the sidebar based on the current user's role
        [ChildActionOnly]
        public ActionResult SidebarNotifications()
        {
            var model = new ViewModels.SidebarNotifBags();

            if (Session["UserId"] != null)
            {
                string role = Session["Role"] != null ? Session["Role"].ToString() : "";
                int currentUserId = Convert.ToInt32(Session["UserId"]);
                model = Helpers.DashboardNotificationHelper.Build(db, currentUserId, role);
            }

            return PartialView("_SidebarNotifications", model);
        }

        /// <summary>
        /// Lightweight JSON feed used by _LiveUpdates.cshtml so the bell, the sidebar
        /// badges and the mobile tab badges stay current without reloading the page.
        /// </summary>
        [HttpGet]
        public JsonResult LiveCounts()
        {
            Response.Cache.SetCacheability(System.Web.HttpCacheability.NoCache);
            Response.Cache.SetNoStore();

            var model = new ViewModels.SidebarNotifBags();
            string role = Session["Role"] != null ? Session["Role"].ToString() : "";

            if (Session["UserId"] != null)
            {
                int currentUserId = Convert.ToInt32(Session["UserId"]);
                model = Helpers.DashboardNotificationHelper.Build(db, currentUserId, role);
            }

            var counts = new
            {
                listings = Helpers.DashboardNotificationHelper.ListingsBadge(model, role),
                messages = model.UnreadMessages,
                conversations = model.UnreadConversations,
                requests = model.PendingRequests,
                // Producers see every order needing them: not-yet-accepted orders plus
                // paid receipts waiting for confirmation.
                producerorders = model.PendingRequests + model.PaymentReceipts,
                myrequests = model.MyRequests,
                users = model.Users,
                escrow = model.Escrow,
                more = Helpers.DashboardNotificationHelper.Total(model, role)
            };

            return Json(new { ok = true, counts }, JsonRequestBehavior.AllowGet);
        }
    }
}