using System.Linq;
using NationalWasteExchange.Data;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Decides whether a producer has completed the mandatory payment setup.
    /// A producer is considered ready when at least one payment method is
    /// enabled and it has either an uploaded QR code or account details.
    /// </summary>
    public static class PaymentSetupHelper
    {
        /// <summary>
        /// Message shown when a producer tries to add a product before completing
        /// their payment setup.
        /// </summary>
        public const string RequiredMessage =
            "Please set up and enable at least one payment method with your account details or QR code before adding new products.";

        // The six payment methods a producer is allowed to offer.
        private static readonly string[] ValidMethodNames =
            PaymentMethodCatalog.All.Select(d => d.Name).ToArray();

        public static bool HasValidPaymentSetup(ApplicationDbContext db, int producerUserId)
        {
            if (db == null)
            {
                return false;
            }

            return db.ProducerPaymentMethods.Any(p =>
                p.ProducerUserId == producerUserId &&
                p.IsEnabled &&
                ValidMethodNames.Contains(p.Method) &&
                ((p.QrImagePath != null && p.QrImagePath != string.Empty)
                 || ((p.AccountName != null && p.AccountName != string.Empty)
                     && (p.AccountNumber != null && p.AccountNumber != string.Empty))));
        }
    }
}
