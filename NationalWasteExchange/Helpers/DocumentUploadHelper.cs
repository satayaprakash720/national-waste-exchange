using System;
using System.Collections.Generic;
using System.IO;
using System.Web;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Safe uploader for verification documents. Accepts PDF and the image
    /// formats used by ImageUploadHelper, derives the extension from the declared
    /// content type, and stores the file under a server-generated name.
    /// </summary>
    public static class DocumentUploadHelper
    {
        private static readonly Dictionary<string, string> AllowedTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "application/pdf", ".pdf" },
                { "image/jpeg", ".jpg" },
                { "image/png", ".png" },
                { "image/gif", ".gif" },
                { "image/webp", ".webp" },
                { "image/bmp", ".bmp" }
            };

        public const long MaxBytes = 5L * 1024 * 1024;

        public static bool IsAllowed(HttpPostedFileBase file, out string extension)
        {
            extension = "";
            if (file == null || file.ContentLength <= 0 || file.ContentLength > MaxBytes)
            {
                return false;
            }

            string contentType = string.IsNullOrEmpty(file.ContentType)
                ? "" : file.ContentType.ToLowerInvariant();
            if (!AllowedTypes.ContainsKey(contentType))
            {
                return false;
            }

            // Sniff the header for PDF / image signatures so a renamed executable
            // cannot slip through with a forged content type.
            byte[] header = new byte[8];
            int read;
            try
            {
                read = file.InputStream.Read(header, 0, header.Length);
            }
            catch (HttpException)
            {
                return false;
            }

            bool valid = false;
            if (contentType == "application/pdf")
            {
                valid = read >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46;
            }
            else
            {
                valid = LooksLikeImage(header, read);
            }

            file.InputStream.Position = 0;
            if (!valid) return false;
            extension = AllowedTypes[contentType];
            return true;
        }

        public static string SaveSafe(HttpPostedFileBase file, string folder, string prefix)
        {
            string extension;
            if (!IsAllowed(file, out extension)) return null;

            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            string fileName = prefix + "_" + Guid.NewGuid().ToString("N").Substring(0, 10) + extension;
            string path = Path.Combine(folder, fileName);
            file.SaveAs(path);
            return fileName;
        }

        private static bool LooksLikeImage(byte[] h, int length)
        {
            if (length < 3) return false;
            if (length >= 4 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return true;
            if (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return true;
            if (length >= 4 && h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x38) return true;
            if (length >= 8 && h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46
                && h[4] == 0x57 && h[5] == 0x45 && h[6] == 0x42 && h[7] == 0x50) return true;
            if (h[0] == 0x42 && h[1] == 0x4D) return true;
            return false;
        }
    }
}
