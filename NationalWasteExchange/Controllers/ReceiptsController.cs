using System;
using System.IO;
using System.Linq;
using System.Web.Mvc;
using NationalWasteExchange.Data;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;
using NationalWasteExchange.Models;

namespace NationalWasteExchange.Controllers
{
    /// <summary>
    /// Serves payment receipts through an authorisation check instead of exposing
    /// the upload folder as public static content. New receipts are stored in
    /// App_Data/Receipts (outside the web root); old /Content/Receipts files are
    /// still served to their owners for backwards compatibility.
    /// </summary>
    [Authorize]
    public class ReceiptsController : Controller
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

        private bool IsAdmin
        {
            get { return string.Equals(Session["Role"] as string, "Admin", StringComparison.OrdinalIgnoreCase); }
        }

        public ActionResult Order(int id)
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = db.Orders.FirstOrDefault(o => o.OrderID == id);
            if (order == null || string.IsNullOrEmpty(order.ReceiptImagePath)) return HttpNotFound();

            var listing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
            bool allowed = IsAdmin || order.UserId == userId.Value || (listing != null && listing.UserId == userId.Value);
            if (!allowed) return new HttpUnauthorizedResult();

            return ServeFile(order.ReceiptImagePath);
        }

        // Named after the legacy exchange-request receipt. Declared with "new"
        // because Controller already exposes a Request property; the route name
        // must stay Receipts/Request for existing links.
        public new ActionResult Request(int id)
        {
            int? userId = CurrentUserId;
            if (userId == null) return RedirectToAction("Login", "Account");

            var request = db.ExchangeRequests.FirstOrDefault(r => r.Id == id);
            if (request == null || string.IsNullOrEmpty(request.ReceiptImagePath)) return HttpNotFound();

            var listing = db.WasteListings.FirstOrDefault(l => l.Id == request.ListingId);
            bool allowed = IsAdmin
                           || string.Equals(request.BuyerName, userId.Value.ToString(), StringComparison.Ordinal)
                           || (listing != null && listing.UserId == userId.Value);
            if (!allowed) return new HttpUnauthorizedResult();

            return ServeFile(request.ReceiptImagePath);
        }

        private ActionResult ServeFile(string storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath)) return HttpNotFound();

            string fileName = Path.GetFileName(storedPath);
            if (string.IsNullOrEmpty(fileName)) return HttpNotFound();

            string physical;
            if (storedPath.IndexOf("/Content/Receipts/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                physical = Server.MapPath("~/Content/Receipts/" + fileName);
            }
            else
            {
                physical = Server.MapPath("~/App_Data/Receipts/" + fileName);
            }

            if (!System.IO.File.Exists(physical)) return HttpNotFound();

            return File(physical, ContentType(fileName));
        }

        private static string ContentType(string fileName)
        {
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            switch (ext)
            {
                case ".png": return "image/png";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".bmp": return "image/bmp";
                default: return "image/jpeg";
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}
