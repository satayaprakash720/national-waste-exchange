using System;
using System.Linq;
using System.Web.Mvc;
using NationalWasteExchange.Data;
using NationalWasteExchange.Models;
using NationalWasteExchange.Helpers;

namespace NationalWasteExchange.Controllers
{
    public class ListingsController : Controller
    {
        private NationalWasteExchange.Data.ApplicationDbContext db = new NationalWasteExchange.Data.ApplicationDbContext();

        /// <summary>
        /// Returns a redirect when the signed-in producer has not completed the
        /// mandatory payment setup. Recyclers and admins are not producers, so
        /// their existing behaviour is unchanged.
        /// </summary>
        private ActionResult PaymentSetupRedirect()
        {
            if (Session["UserId"] == null)
            {
                return null;
            }

            string role = Convert.ToString(Session["Role"]);
            if (string.Equals(role, "Recycler", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            int userId;
            if (!int.TryParse(Convert.ToString(Session["UserId"]), out userId))
            {
                return null;
            }

            if (PaymentSetupHelper.HasValidPaymentSetup(db, userId))
            {
                return null;
            }

            TempData["ErrorMessage"] = PaymentSetupHelper.RequiredMessage;
            return RedirectToAction("PaymentSettings", "WasteProducer");
        }

        // GET: Listings/Create
        [HttpGet]
        public ActionResult Create()
        {
            if (Session["UserId"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var gate = PaymentSetupRedirect();
            if (gate != null)
            {
                return gate;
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
                "Text"
            );

            ViewBag.UnitList = new SelectList(
                new[] { "kg", "tons", "lbs", "cubic meters", "pieces", "liters" }
            );

            return View("~/Views/Listings/Create.cshtml", new WasteListing());
        }

        // POST: Listings/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(WasteListing model)
        {
            if (Session["UserId"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var gate = PaymentSetupRedirect();
            if (gate != null)
            {
                return gate;
            }

            int? userId = Session["UserId"] as int?;
            if (userId != null)
            {
                model.UserId = userId.Value;
            }

            if (ModelState.IsValid)
            {
                try
                {
                    model.ProducerName = Session["UserId"] != null ? Session["UserId"].ToString() : "Anonymous";
                    model.Status = "Pending";
                    model.CreatedAt = DateTime.Now;

                    var category = db.WasteCategories.Find(model.WasteCategoryId);
                    if (category != null)
                    {
                        model.Category = category.CategoryName;
                    }

                    db.WasteListings.Add(model);
                    db.SaveChanges();

                    TempData["SuccessMessage"] = "Listing created successfully!";
                    return RedirectToAction("Index", "Home");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", "Unable to create listing: " + ex.Message);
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
                model.WasteCategoryId.ToString()
            );

            ViewBag.UnitList = new SelectList(
                new[] { "kg", "tons", "lbs", "cubic meters", "pieces", "liters" },
                model.Unit
            );

            return View("~/Views/Listings/Create.cshtml", model);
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