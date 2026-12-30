using System;
using System.Linq;
using System.Web.Mvc;
using NationalWasteExchange.Data;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
using NationalWasteExchange.Helpers;
using NationalWasteExchange.Models;
using NationalWasteExchange.ViewModels;

namespace NationalWasteExchange.Controllers
{
    [Authorize]
    public class FavoritesController : Controller
    {
        private readonly ApplicationDbContext db = new ApplicationDbContext();

        private int? CurrentUserId
        {
            get
            {
                if (Session["UserId"] == null) return null;
                int id;
                return int.TryParse(Session["UserId"].ToString(), out id) ? (int?)id : null;
            }
        }

        public ActionResult Index()
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var favoriteIds = db.Favorites
                .Where(f => f.UserId == userId.Value)
                .Select(f => f.ListingId)
                .ToList();

            var listings = db.WasteListings
                .Where(l => favoriteIds.Contains(l.Id))
                .OrderByDescending(l => l.Id)
                .ToList();

            var userIds = listings.Select(l => l.UserId).Distinct().ToList();
            var profiles = db.BusinessProfiles.Where(p => userIds.Contains(p.UserId)).ToDictionary(p => p.UserId, p => p);
            var users = db.Users.Where(u => userIds.Contains(u.UserId)).ToDictionary(u => u.UserId, u => u);

            var model = listings.Select(l =>
            {
                BusinessProfile profile;
                profiles.TryGetValue(l.UserId, out profile);
                User producer;
                users.TryGetValue(l.UserId, out producer);

                return new WasteListingItem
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
                    ImagePath = l.ImagePath,
                    BusinessName = profile != null ? profile.BusinessName : null,
                    BusinessCity = profile != null ? profile.City : null,
                    BusinessRegion = profile != null ? profile.Region : null,
                    ProducerEmail = producer != null ? producer.Email : null,
                    Latitude = profile != null ? profile.Latitude : 0,
                    Longitude = profile != null ? profile.Longitude : 0,
                    IsFavorite = true
                };
            }).ToList();

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Toggle(int listingId, string returnUrl)
        {
            // Save / remove happens in place: the card asks for JSON so the page
            // never reloads and the visitor keeps their scroll position.
            bool isAjax = Request.IsAjaxRequest()
                || string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

            int? userId = CurrentUserId;
            if (userId == null)
            {
                if (isAjax)
                {
                    return Json(new
                    {
                        ok = false,
                        message = "Please sign in to save materials.",
                        messageMy = Localization.ToMyanmar("Please sign in to save materials.")
                    });
                }
                return RedirectToAction("Login", "Account");
            }

            bool saved;
            string message;

            var existing = db.Favorites.FirstOrDefault(f => f.UserId == userId.Value && f.ListingId == listingId);
            if (existing != null)
            {
                db.Favorites.Remove(existing);
                saved = false;
                message = "Removed from your saved materials.";
            }
            else if (db.WasteListings.Any(l => l.Id == listingId))
            {
                db.Favorites.Add(new Favorite { UserId = userId.Value, ListingId = listingId, CreatedAt = DateTime.Now });
                saved = true;
                message = "Saved to your saved materials.";
            }
            else
            {
                message = "Listing not found or no longer available.";
                if (isAjax)
                {
                    return Json(new
                    {
                        ok = false,
                        message = message,
                        messageMy = Localization.ToMyanmar(message)
                    });
                }
                TempData["ErrorMessage"] = message;
                return RedirectToAction("Index", "Home");
            }

            db.SaveChanges();

            if (isAjax)
            {
                return Json(new
                {
                    ok = true,
                    saved = saved,
                    message = message,
                    messageMy = Localization.ToMyanmar(message)
                });
            }

            // Normal form post (JavaScript disabled): keep the original behaviour.
            TempData["SuccessMessage"] = message;
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction("Index", "Home");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
