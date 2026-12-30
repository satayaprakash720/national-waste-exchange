using System;

namespace NationalWasteExchange.Helpers
{
    public static class QrHelper
    {
        private static string ConfigKey(string paymentMethod)
        {
            if (string.IsNullOrWhiteSpace(paymentMethod))
            {
                return null;
            }

            string m = paymentMethod.Trim().ToLowerInvariant();
            if (m.Contains("kbz")) return "KbzPay";
            if (m.Contains("wave")) return "WaveMoney";
            if (m.Contains("cb")) return "CBPay";
            if (m.Contains("aya")) return "AyaPay";
            if (m.Contains("bank")) return "BankTransfer";
            return null;
        }

        public static string GetQrContent(string paymentMethod)
        {
            string key = ConfigKey(paymentMethod);
            if (key == null)
            {
                return null;
            }

            string value = System.Web.Configuration.WebConfigurationManager.AppSettings["QrContent:" + key];
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public static bool HasQr(string paymentMethod)
        {
            return GetQrContent(paymentMethod) != null;
        }

        public static string GetQrImageUrl(string paymentMethod, int size = 220)
        {
            string content = GetQrContent(paymentMethod);
            if (content == null)
            {
                return null;
            }

            string data = Uri.EscapeDataString(content);
            return "https://api.qrserver.com/v1/create-qr-code/?size=" + size + "x" + size + "&qzone=2&margin=10&data=" + data;
        }
    }
}