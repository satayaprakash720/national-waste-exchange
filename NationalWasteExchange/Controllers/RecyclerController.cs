using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using NationalWasteExchange.Data;
using NationalWasteExchange.Helpers;
using NationalWasteExchange.Models;
using NationalWasteExchange.ViewModels;
using ApplicationDbContext = NationalWasteExchange.Data.ApplicationDbContext;

namespace NationalWasteExchange.Controllers
{
    [Authorize]
    public class RecyclerController : Controller
    {
        private ApplicationDbContext db = new ApplicationDbContext();

        /// <summary>
        /// The recycler area is only for recycler accounts. Producers, home waste
        /// producers and admins are sent back to their own dashboards if they open
        /// a recycler page (for example from a stale link or bookmark).
        /// </summary>
        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            base.OnActionExecuting(filterContext);

            if (Session["UserId"] == null)
            {
                return;
            }

            string role = Session["Role"] as string ?? string.Empty;

            if (string.Equals(role, "Producer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "WasteProducer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Home", StringComparison.OrdinalIgnoreCase))
            {
                string action = filterContext.ActionDescriptor.ActionName;

                if (string.Equals(action, "BusinessProfile", StringComparison.OrdinalIgnoreCase))
                {
                    filterContext.Result = RedirectToAction("BusinessProfile", "WasteProducer");
                }
                else
                {
                    filterContext.Result = RedirectToAction("Index", "WasteProducer");
                }
            }
            else if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                filterContext.Result = RedirectToAction("Dashboard", "Admin");
            }
        }

        // GET: Recycler/Dashboard
        public ActionResult Dashboard()
        {
            return RedirectToAction("Index");
        }

        // GET: Recycler/Index
        public ActionResult Index()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            string currentUser = Session["UserId"] != null ? Session["UserId"].ToString() : "";

            var profile = db.BusinessProfiles.FirstOrDefault(p => p.UserId == userId.Value);

            string businessName = "Recycler";
            if (profile != null && !string.IsNullOrEmpty(profile.BusinessName))
            {
                businessName = profile.BusinessName;
            }
            else if (!string.IsNullOrEmpty(currentUser))
            {
                businessName = currentUser;
            }

            int availableCount = db.WasteListings.Count(l => l.Status == "Approved");

            // Recycler's own orders from the marketplace. A "Pending" order is one
            // that the producer has not yet accepted/rejected.
            int pendingRequestsCount = db.Orders.Count(o => o.UserId == userId.Value && o.Status == "Pending");

            // Completed orders = deliveries the recycler has finished.
            int completedOrdersCount = db.Orders.Count(o => o.UserId == userId.Value && o.Status == "Completed");

            // Awaiting producer confirmation of payment (recycler paid, not yet confirmed).
            int paidPendingCount = db.Orders.Count(o => o.UserId == userId.Value && o.PaymentStatus == "Paid");

            // Lifetime totals for every order this recycler has ever placed.
            var myOrders = db.Orders.Where(o => o.UserId == userId.Value).ToList();
            int totalOrdersCount = myOrders.Count;
            decimal totalSpent = myOrders
                .Where(o => string.Equals(o.PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase))
                .Sum(o => (decimal?)o.TotalAmount) ?? 0m;
            decimal totalQuantityPurchased = myOrders
                .Where(o => string.Equals(o.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                .Sum(o => (decimal?)o.RequestedQuantity) ?? 0m;

            // Units come from the listing, not the order, so quantities read "100 kg" not "100 units".
            var orderListingIds = myOrders.Select(o => o.ProductID).Distinct().ToList();
            var listingUnitById = db.WasteListings
                .Where(l => orderListingIds.Contains(l.Id))
                .ToDictionary(l => l.Id, l => l.Unit);

            var recentOrders = myOrders
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderID)
                .Take(5)
                .Select(o => new RecyclerDashboardOrder
                {
                    OrderID = o.OrderID,
                    ProductName = o.ProductName,
                    RequestedQuantity = o.RequestedQuantity,
                    Unit = !string.IsNullOrEmpty(o.Unit) ? o.Unit : (listingUnitById.ContainsKey(o.ProductID) ? listingUnitById[o.ProductID] : "units"),
                    TotalAmount = o.TotalAmount,
                    Status = string.IsNullOrEmpty(o.Status) ? "Pending" : o.Status,
                    PaymentStatus = string.IsNullOrEmpty(o.PaymentStatus) ? "Unpaid" : o.PaymentStatus,
                    OrderDate = o.OrderDate
                })
                .ToList();

            // Accepted by the producer but the recycler has not paid yet. These block progress.
            var awaitingPayment = myOrders
                .Where(o => string.Equals(o.Status, "Approved", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(o.PaymentStatus, "Unpaid", StringComparison.OrdinalIgnoreCase))
                .OrderBy(o => o.OrderDate)
                .Take(5)
                .Select(o => new RecyclerDashboardOrder
                {
                    OrderID = o.OrderID,
                    ProductName = o.ProductName,
                    RequestedQuantity = o.RequestedQuantity,
                    Unit = !string.IsNullOrEmpty(o.Unit) ? o.Unit : (listingUnitById.ContainsKey(o.ProductID) ? listingUnitById[o.ProductID] : "units"),
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    PaymentStatus = o.PaymentStatus,
                    OrderDate = o.OrderDate
                })
                .ToList();

            // Still with the producer. Nothing is committed yet, so the recycler can cancel these.
            var cancellable = myOrders
                .Where(o => string.Equals(o.Status, "Pending", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(o.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(o.PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase))
                .OrderBy(o => o.OrderDate)
                .Take(5)
                .Select(o => new RecyclerDashboardOrder
                {
                    OrderID = o.OrderID,
                    ProductName = o.ProductName,
                    RequestedQuantity = o.RequestedQuantity,
                    Unit = !string.IsNullOrEmpty(o.Unit) ? o.Unit : (listingUnitById.ContainsKey(o.ProductID) ? listingUnitById[o.ProductID] : "units"),
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    PaymentStatus = o.PaymentStatus,
                    OrderDate = o.OrderDate
                })
                .ToList();

            // Handed over by the producer. The recycler has to confirm receipt to close it.
            var ordersToConfirm = myOrders
                .Where(o => string.Equals(o.Status, "Delivered", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(o => o.OrderDate)
                .Take(5)
                .Select(o => new RecyclerDashboardOrder
                {
                    OrderID = o.OrderID,
                    ProductName = o.ProductName,
                    RequestedQuantity = o.RequestedQuantity,
                    Unit = !string.IsNullOrEmpty(o.Unit) ? o.Unit : (listingUnitById.ContainsKey(o.ProductID) ? listingUnitById[o.ProductID] : "units"),
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    PaymentStatus = o.PaymentStatus,
                    OrderDate = o.OrderDate
                })
                .ToList();

            var viewModel = new RecyclerDashboardViewModel
            {
                BusinessName = businessName,
                AvailableListingsCount = availableCount,
                PendingRequestsCount = pendingRequestsCount,
                CompletedOrdersCount = completedOrdersCount,
                PaidPendingCount = paidPendingCount,
                AwaitingPaymentCount = awaitingPayment.Count,
                CancellableCount = cancellable.Count,
                ConfirmReceiptCount = ordersToConfirm.Count,
                TotalOrdersCount = totalOrdersCount,
                TotalSpent = totalSpent,
                TotalQuantityPurchased = totalQuantityPurchased,
                RecentOrders = recentOrders,
                OrdersAwaitingPayment = awaitingPayment,
                CancellableOrders = cancellable,
                OrdersToConfirm = ordersToConfirm
            };

            return View(viewModel);
        }

        // GET: Recycler/Browse   -> redirect to the public marketplace (main home page)
        public ActionResult Browse()
        {
            if (Session["UserId"] == null)
            {
                return RedirectToAction("Login", "Account");
            }
            return RedirectToAction("Index", "Home", new { browse = true });
        }

        // GET: Recycler/MyOrders
        public ActionResult MyOrders()
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Expire pending orders the producer never answered, and release stock.
            OrderLifecycleHelper.ExpireStalePendingOrders(db);

            var orders = db.Orders
                           .Where(o => o.UserId == userId.Value)
                           .OrderByDescending(o => o.OrderDate)
                           .ToList();

            var orderIds = orders.Select(o => o.OrderID).ToList();
            ViewBag.OrderHistory = db.OrderStatusHistories
                .Where(h => orderIds.Contains(h.OrderId))
                .OrderBy(h => h.CreatedAt)
                .ToList()
                .GroupBy(h => h.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Producer/seller details for each ordered listing, shown in the Producer column.
            var productIds = orders.Select(o => o.ProductID).Distinct().ToList();
            var orderedListings = db.WasteListings
                .Where(l => productIds.Contains(l.Id))
                .Select(l => new { l.Id, l.UserId, l.ProducerName, l.Location })
                .ToList();

            var producerIds = orderedListings.Select(l => l.UserId).Distinct().ToList();
            var producerUsers = db.Users
                .Where(u => producerIds.Contains(u.UserId))
                .ToList()
                .ToDictionary(u => u.UserId);
            var producerProfiles = db.BusinessProfiles
                .Where(b => producerIds.Contains(b.UserId))
                .ToList()
                .ToDictionary(b => b.UserId);

            var producers = new Dictionary<int, OrderProducerInfo>();
            foreach (var listing in orderedListings)
            {
                User producerUser;
                producerUsers.TryGetValue(listing.UserId, out producerUser);

                BusinessProfile producerProfile;
                producerProfiles.TryGetValue(listing.UserId, out producerProfile);

                var displayName = FirstNonEmpty(
                    producerProfile != null ? producerProfile.BusinessName : null,
                    producerUser != null ? producerUser.CompanyName : null,
                    producerUser != null ? producerUser.FullName : null,
                    listing.ProducerName,
                    producerUser != null ? producerUser.Email : null);

                var location = producerProfile != null
                    ? string.Join(", ", new[] { producerProfile.Region, producerProfile.City }
                        .Where(s => !string.IsNullOrWhiteSpace(s)))
                    : null;
                if (string.IsNullOrWhiteSpace(location))
                {
                    location = listing.Location;
                }

                producers[listing.Id] = new OrderProducerInfo
                {
                    UserId = listing.UserId,
                    DisplayName = displayName,
                    Phone = producerUser != null ? producerUser.PhoneNumber : null,
                    Email = producerUser != null ? producerUser.Email : null,
                    Location = location
                };
            }
            ViewBag.OrderProducers = producers;

            return View("~/Views/Recycler/Orders.cshtml", orders);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            return values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
        }

        // POST: Recycler/PayOrder - buyer uploads proof of payment (receipt/transfer picture)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PayOrder(int orderId, HttpPostedFileBase receiptFile, string paymentMethod)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = db.Orders.FirstOrDefault(o => o.OrderID == orderId && o.UserId == userId.Value);
            if (order == null)
            {
                TempData["SuccessMessage"] = "Order not found.";
                return RedirectToAction("MyOrders");
            }

            if (!string.Equals(order.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            {
                TempData["SuccessMessage"] = "You can only pay after the producer accepts your order.";
                return RedirectToAction("MyOrders");
            }

            // A payment method must be chosen.
            if (string.IsNullOrWhiteSpace(paymentMethod))
            {
                TempData["SuccessMessage"] = "Please choose a payment method.";
                return RedirectToAction("MyOrders");
            }

            // The chosen method must be one the producer actually enabled. This
            // stops a tampered form from saving a method the producer does not offer.
            var paymentListing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
            if (paymentListing != null)
            {
                var enabledMethods = db.ProducerPaymentMethods
                    .Where(p => p.ProducerUserId == paymentListing.UserId && p.IsEnabled)
                    .ToList();

                if (enabledMethods.Count == 0)
                {
                    TempData["SuccessMessage"] = "This producer has not set up any payment methods yet.";
                    return RedirectToAction("MyOrders");
                }

                var chosenMethod = enabledMethods.FirstOrDefault(p =>
                    PaymentMethodCatalog.SameMethod(p.Method, paymentMethod));

                if (chosenMethod == null)
                {
                    TempData["SuccessMessage"] = "Please choose one of the payment methods offered by this producer.";
                    return RedirectToAction("MyOrders");
                }

                paymentMethod = chosenMethod.Method;
            }
            else
            {
                paymentMethod = PaymentMethodCatalog.Normalize(paymentMethod) ?? paymentMethod;
            }

            // Every payment method requires a receipt / transfer screenshot.
            if (receiptFile == null || receiptFile.ContentLength <= 0)
            {
                TempData["SuccessMessage"] = "Please attach a payment receipt / transfer screenshot.";
                return RedirectToAction("MyOrders");
            }

            if (receiptFile.ContentLength > Helpers.ImageUploadHelper.MaxBytes)
            {
                TempData["SuccessMessage"] = "Receipt image must be smaller than 5 MB.";
                return RedirectToAction("MyOrders");
            }

            string extension = "";
            if (!Helpers.ImageUploadHelper.IsAllowed(receiptFile, out extension))
            {
                TempData["SuccessMessage"] = "Only real image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.";
                return RedirectToAction("MyOrders");
            }

            var fileName = "pay_" + order.OrderID + "_" + Guid.NewGuid().ToString("N").Substring(0, 8) + extension;
            // Receipts are private: stored outside the web root and served through
            // ReceiptsController with an ownership/admin check.
            var folder = Server.MapPath("~/App_Data/Receipts");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            var savePath = System.IO.Path.Combine(folder, fileName);

            string savedReceiptPath = null;
            try
            {
                // Online payment: save the uploaded receipt screenshot.
                if (receiptFile != null && receiptFile.ContentLength > 0)
                {
                    receiptFile.SaveAs(savePath);
                    savedReceiptPath = fileName;
                }

                order.PaymentMethod = paymentMethod.Trim();
                order.PaymentStatus = "Paid";
                order.ReceiptImagePath = savedReceiptPath;
                db.Entry(order).State = EntityState.Modified;
                OrderLifecycleHelper.AddHistory(db, order.OrderID, "PaymentUploaded",
                    "Buyer uploaded a payment receipt (" + order.PaymentMethod + ").", userId.Value);
                db.SaveChanges();

                var producerListing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
                if (producerListing != null)
                {
                    NotificationHelper.Notify(db, producerListing.UserId, "Payment",
                        "Payment receipt uploaded",
                        "The buyer uploaded a receipt for order #" + order.OrderID + " (" + order.ProductName + "). Review and confirm it.",
                        "/WasteProducer/Orders");
                }
            }
            catch
            {
                // Do not leave a half-saved receipt if the database update fails.
                if (savedReceiptPath != null && System.IO.File.Exists(savePath))
                {
                    System.IO.File.Delete(savePath);
                }
                throw;
            }

            TempData["SuccessMessage"] = "Payment recorded. The producer will confirm after reviewing your receipt.";
            return RedirectToAction("MyOrders");
        }

        // POST: Recycler/CancelOrder/8 - recycler cancels an order before the producer accepts it
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CancelOrder(int id)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = db.Orders.FirstOrDefault(o => o.OrderID == id && o.UserId == userId.Value);
            if (order == null) return HttpNotFound();

            // Cancellation is only allowed while the order is untouched: the producer
            // has not accepted it and no money has changed hands.
            bool stillPending = string.Equals(order.Status, "Pending", StringComparison.OrdinalIgnoreCase);
            bool unpaid = !string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase)
                       && !string.Equals(order.PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase);

            if (!stillPending || !unpaid)
            {
                TempData["SuccessMessage"] = "This order can no longer be cancelled. Only orders the producer has not accepted yet can be cancelled.";
                return RedirectToAction("MyOrders");
            }

            order.Status = "Cancelled";
            order.PaymentStatus = "Cancelled";
            order.CancelledAt = DateTime.Now;

            // Give the reserved stock back to the listing, same as a producer rejection.
            OrderLifecycleHelper.ReturnReservedStock(db, order);
            OrderLifecycleHelper.AddHistory(db, order.OrderID, "Cancelled",
                "Buyer cancelled the order before it was accepted.", userId.Value);

            db.SaveChanges();

            var cancelListing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
            if (cancelListing != null)
            {
                NotificationHelper.Notify(db, cancelListing.UserId, "Order",
                    "Order cancelled",
                    "The buyer cancelled order #" + order.OrderID + " (" + order.ProductName + "). The reserved stock is available again.",
                    "/WasteProducer/Orders");
            }

            TempData["SuccessMessage"] = "Order cancelled. The reserved stock has been returned to the listing.";
            return RedirectToAction("MyOrders");
        }

        // POST: Recycler/ConfirmReceived/8 - recycler confirms the waste actually arrived.
        // This is the only path to "Completed", so an order can never close without
        // the buyer agreeing they got the waste. Money must already be confirmed.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ConfirmReceived(int id)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = db.Orders.FirstOrDefault(o => o.OrderID == id && o.UserId == userId.Value);
            if (order == null) return HttpNotFound();

            bool delivered = string.Equals(order.Status, "Delivered", StringComparison.OrdinalIgnoreCase);
            bool paid = string.Equals(order.PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase);

            if (delivered && paid)
            {
                order.Status = "Completed";
                OrderLifecycleHelper.AddHistory(db, order.OrderID, "Completed",
                    "Buyer confirmed the waste arrived and receipt matched.", userId.Value);
                db.SaveChanges();

                var completedListing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
                if (completedListing != null)
                {
                    NotificationHelper.Notify(db, completedListing.UserId, "Order",
                        "Order completed",
                        "Order #" + order.OrderID + " (" + order.ProductName + ") was completed. The buyer confirmed delivery.",
                        "/WasteProducer/Orders");
                }

                TempData["SuccessMessage"] = "Receipt confirmed. This order is now complete.";
            }
            else if (delivered && !paid)
            {
                TempData["SuccessMessage"] = "Payment has not been confirmed yet, so this order cannot be closed.";
            }
            else
            {
                TempData["SuccessMessage"] = "Nothing to confirm yet. This order is still waiting on the seller.";
            }
            return RedirectToAction("MyOrders");
        }

        // POST: Recycler/OpenDispute/8 - buyer flags a problem with a paid order
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OpenDispute(int id, string reason)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = db.Orders.FirstOrDefault(o => o.OrderID == id && o.UserId == userId.Value);
            if (order == null) return HttpNotFound();

            bool closed = string.Equals(order.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(order.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(order.Status, "Expired", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(order.Status, "Rejected", StringComparison.OrdinalIgnoreCase);
            if (closed)
            {
                TempData["SuccessMessage"] = "This order is already closed and cannot be disputed.";
                return RedirectToAction("MyOrders");
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["SuccessMessage"] = "Please describe the problem so the producer and admin can help.";
                return RedirectToAction("MyOrders");
            }

            order.DisputeStatus = "Open";
            order.DisputeReason = reason.Trim();
            OrderLifecycleHelper.AddHistory(db, order.OrderID, "Disputed",
                "Buyer opened a dispute: " + reason.Trim(), userId.Value);
            db.SaveChanges();

            var listing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
            if (listing != null)
            {
                NotificationHelper.Notify(db, listing.UserId, "Order",
                    "Order disputed",
                    "The buyer opened a dispute on order #" + order.OrderID + " (" + order.ProductName + "): " + reason.Trim(),
                    "/WasteProducer/Orders");
            }
            NotificationHelper.NotifyAdmins(db, "Order",
                "Dispute opened",
                "Buyer opened a dispute on order #" + order.OrderID + " (" + order.ProductName + "): " + reason.Trim(),
                "/Admin/ManageRequests");

            TempData["SuccessMessage"] = "Your dispute was recorded. The producer and an administrator have been notified.";
            return RedirectToAction("MyOrders");
        }

        // GET: Recycler/PayOrder/5 - shows the payment form for an order.
        // Only the payment methods the order's producer enabled are shown, each
        // with the QR code that producer uploaded.
        public ActionResult PayOrder(int id)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");

            var order = db.Orders.FirstOrDefault(o => o.OrderID == id && o.UserId == userId.Value);
            if (order == null) return HttpNotFound();

            if (!string.Equals(order.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            {
                TempData["SuccessMessage"] = "You can only pay after the producer accepts your order.";
                return RedirectToAction("MyOrders");
            }

            var listing = db.WasteListings.FirstOrDefault(l => l.Id == order.ProductID);
            var options = new List<ProducerPaymentOption>();
            string producerName = null;

            if (listing != null)
            {
                producerName = db.BusinessProfiles
                    .Where(b => b.UserId == listing.UserId)
                    .Select(b => b.BusinessName)
                    .FirstOrDefault();

                var configured = db.ProducerPaymentMethods
                    .Where(p => p.ProducerUserId == listing.UserId && p.IsEnabled)
                    .ToList();

                // Keep the producer's chosen order (catalog order) and include only
                // their enabled methods, so a recycler never sees anything else.
                foreach (var definition in PaymentMethodCatalog.All)
                {
                    var method = configured.FirstOrDefault(p =>
                        PaymentMethodCatalog.SameMethod(p.Method, definition.Name));

                    if (method == null) continue;

                    options.Add(new ProducerPaymentOption
                    {
                        Method = method.Method,
                        AccountName = method.AccountName,
                        AccountNumber = method.AccountNumber,
                        QrImageUrl = method.QrImagePath
                    });
                }
            }

            ViewBag.PaymentMethods = options;
            ViewBag.ProducerName = producerName;
            ViewBag.NoPaymentMethods = options.Count == 0;

            return View("~/Views/Recycler/Pay.cshtml", order);
        }

        // POST: Recycler/PlaceRequest
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PlaceRequest(int listingId, double requestedQuantity)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var listing = db.WasteListings.FirstOrDefault(l => l.Id == listingId && l.Status == "Approved");
            if (listing == null)
            {
                TempData["SuccessMessage"] = "Listing not found or no longer available.";
                return RedirectToAction("Browse");
            }

            if (requestedQuantity < 1)
            {
                TempData["SuccessMessage"] = "Quantity must be at least 1.";
                return RedirectToAction("Browse");
            }

            // Ensure the requested quantity does not exceed what is available.
            if ((decimal)requestedQuantity > listing.Quantity)
            {
                TempData["SuccessMessage"] = "Requested quantity exceeds available stock.";
                return RedirectToAction("Browse");
            }

            string currentUser = Session["UserId"] != null ? Session["UserId"].ToString() : "Recycler";

            var request = new ExchangeRequestItem
            {
                ListingId = listing.Id,
                ListingTitle = listing.Title,
                BuyerName = currentUser,
                RequestedQuantity = requestedQuantity,
                OfferedPricePerUnit = listing.PricePerUnit,
                Notes = string.Format("Requested {0} {1} for recycling by {2}", requestedQuantity, listing.Unit, currentUser),
                Status = "Pending",
                PaymentStatus = "Requested",
                DeliveryStatus = "Pending",
                LastUpdated = DateTime.Now,
                RequestDate = DateTime.Now
            };

            db.ExchangeRequests.Add(request);

            // Reduce available stock immediately when a request is placed, flooring a
            // sold-out listing at 0.01 (the model minimum) and hiding it from the
            // marketplace by flipping its Status away from "Approved".
            decimal remaining = listing.Quantity - (decimal)requestedQuantity;
            if (remaining <= 0)
            {
                listing.Quantity = 0.01m;
                listing.Status = "Completed";
            }
            else
            {
                listing.Quantity = remaining;
            }

            db.SaveChanges();

            TempData["SuccessMessage"] = "Your recycling request has been submitted!";
            return RedirectToAction("Index");
        }

        // POST: Recycler/PayRequest - recycler simulates paying into escrow
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PayRequest(int requestId)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");
            string currentUser = Session["UserId"] != null ? Session["UserId"].ToString() : "";

            var request = db.ExchangeRequests.FirstOrDefault(r => r.Id == requestId && r.BuyerName == currentUser);
            if (request != null && string.Equals(request.Status, "Accepted", StringComparison.OrdinalIgnoreCase))
            {
                request.PaymentStatus = "Paid";
                request.LastUpdated = DateTime.Now;
                db.Entry(request).State = EntityState.Modified;
                db.SaveChanges();
                TempData["SuccessMessage"] = "Payment secured in escrow. The producer can now release the waste.";
            }
            return RedirectToAction("Index");
        }

        // POST: Recycler/ConfirmReceipt - recycler confirms waste received, releasing escrow
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ConfirmReceipt(int requestId, HttpPostedFileBase imageFile)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");
            string currentUser = Session["UserId"] != null ? Session["UserId"].ToString() : "";

            var request = db.ExchangeRequests.FirstOrDefault(r => r.Id == requestId && r.BuyerName == currentUser);
            if (request != null)
            {
                request.DeliveryStatus = "Confirmed";
                request.PaymentStatus = "Released";
                request.Status = "Completed";
                request.LastUpdated = DateTime.Now;

                if (imageFile != null && imageFile.ContentLength > 0)
                {
                    // Private storage: served through ReceiptsController (ownership
                    // checked) rather than exposed as public static content.
                    string uploadPath = Helpers.ImageUploadHelper.SaveSafe(
                        imageFile,
                        Server.MapPath("~/App_Data/Receipts"),
                        "receipt");

                    if (uploadPath == null)
                    {
                        TempData["SuccessMessage"] = "Only image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.";
                        return RedirectToAction("Index");
                    }

                    request.ReceiptImagePath = Path.GetFileName(uploadPath);
                }

                var listing = db.WasteListings.FirstOrDefault(l => l.Id == request.ListingId);
                if (listing != null) listing.Status = "Completed";

                db.Entry(request).State = EntityState.Modified;
                if (listing != null) db.Entry(listing).State = EntityState.Modified;
                db.SaveChanges();

                TempData["SuccessMessage"] = "Receipt confirmed. Transaction completed and escrow released!";
            }
            return RedirectToAction("Index");
        }

        // POST: Recycler/RateRequest - recycler rates the completed transaction
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RateRequest(int requestId, int rating, string comment)
        {
            int? userId = Session["UserId"] as int?;
            if (userId == null) return RedirectToAction("Login", "Account");
            string currentUser = Session["UserId"] != null ? Session["UserId"].ToString() : "";

            var request = db.ExchangeRequests.FirstOrDefault(r => r.Id == requestId && r.BuyerName == currentUser);
            if (request != null)
            {
                request.Rating = Math.Max(1, Math.Min(5, rating));
                request.RatingComment = comment;
                request.LastUpdated = DateTime.Now;
                db.Entry(request).State = EntityState.Modified;
                db.SaveChanges();
                TempData["SuccessMessage"] = "Thank you for your rating!";
            }
            return RedirectToAction("Index");
        }

        // GET: Recycler/BusinessProfile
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

            return View("~/Views/Recycler/BusinessProfile.cshtml", profile);
        }

        // POST: Recycler/BusinessProfile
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
                ModelState.AddModelError("Latitude", "Please pin your location on the map. Latitude and Longitude are required.");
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
                        "recycler");

                    if (uploadPath == null)
                    {
                        ModelState.AddModelError("", "Only image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.");
                        model.UserId = userId.Value;
                        return View("~/Views/Recycler/BusinessProfile.cshtml", model);
                    }

                    profile.ProfileImagePath = "/Uploads/Profiles/" + System.IO.Path.GetFileName(uploadPath);
                }

                db.SaveChanges();
                TempData["SuccessMessage"] = "Business profile updated successfully!";
                return RedirectToAction("BusinessProfile");
            }

            model.UserId = userId.Value;
            return View("~/Views/Recycler/BusinessProfile.cshtml", model);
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