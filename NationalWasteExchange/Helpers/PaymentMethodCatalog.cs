using System;
using System.Collections.Generic;

namespace NationalWasteExchange.Helpers
{
    public sealed class PaymentMethodDefinition
    {
        public string Name { get; private set; }
        public string Slug { get; private set; }
        public string Icon { get; private set; }

        public PaymentMethodDefinition(string name, string slug, string icon)
        {
            Name = name;
            Slug = slug;
            Icon = icon;
        }
    }

    /// <summary>
    /// The payment methods a producer may offer. The slug is used for form field
    /// names and uploaded file prefixes, so it never changes once released.
    /// </summary>
    public static class PaymentMethodCatalog
    {
        public static readonly PaymentMethodDefinition[] All = new[]
        {
            new PaymentMethodDefinition("KBZ Pay",       "KbzPay",       "bi-phone"),
            new PaymentMethodDefinition("CB Pay",        "CbPay",        "bi-credit-card"),
            new PaymentMethodDefinition("Wave Money",    "WaveMoney",    "bi-wallet2"),
            new PaymentMethodDefinition("AYA Pay",       "AyaPay",       "bi-credit-card-2-front"),
            new PaymentMethodDefinition("MMQR",          "Mmqr",         "bi-qr-code"),
            new PaymentMethodDefinition("Bank Transfer", "BankTransfer", "bi-bank")
        };

        /// <summary>
        /// Maps a stored payment method (or a legacy label such as "KBZ") to the
        /// canonical catalog name. Unknown values are returned trimmed.
        /// </summary>
        public static string Normalize(string method)
        {
            if (string.IsNullOrWhiteSpace(method))
            {
                return null;
            }

            string key = method.Trim().ToLowerInvariant()
                .Replace(" ", string.Empty)
                .Replace("-", string.Empty);

            switch (key)
            {
                case "kbzpay":
                case "kbz":
                    return "KBZ Pay";
                case "cbpay":
                case "cb":
                    return "CB Pay";
                case "wavemoney":
                case "wave":
                    return "Wave Money";
                case "ayapay":
                case "aya":
                    return "AYA Pay";
                case "mmqr":
                    return "MMQR";
                case "banktransfer":
                case "bank":
                    return "Bank Transfer";
                default:
                    return method.Trim();
            }
        }

        public static bool SameMethod(string left, string right)
        {
            string a = Normalize(left);
            string b = Normalize(right);
            return a != null && b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
