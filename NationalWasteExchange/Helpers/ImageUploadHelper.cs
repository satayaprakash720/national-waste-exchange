using System;
using System.Collections.Generic;
using System.IO;
using System.Web;

namespace NationalWasteExchange.Helpers
{
    public static class ImageUploadHelper
    {
        // image/* content types mapped to a safe, server-controlled extension.
        // The extension is derived from the declared content type, never from the
        // uploaded file name, so script/executable uploads cannot reach the disk.
        private static readonly Dictionary<string, string> AllowedTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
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

            // Reject anything that does not start with the GIF/JPEG/PNG magic
            // bytes so a malicious file re-labelled as image/* is also caught.
            byte[] header = new byte[8];
            int read = 0;
            try
            {
                read = file.InputStream.Read(header, 0, header.Length);
            }
            catch (HttpException)
            {
                return false;
            }

            if (!HasImageSignature(header, read))
            {
                return false;
            }

            file.InputStream.Position = 0;
            extension = AllowedTypes[contentType];
            return true;
        }

        public static string SaveSafe(HttpPostedFileBase file, string folder, string prefix)
        {
            string extension;
            if (!IsAllowed(file, out extension))
            {
                return null;
            }

            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string fileName = prefix + "_" + Guid.NewGuid().ToString("N").Substring(0, 8) + extension;
            string savePath = Path.Combine(folder, fileName);
            file.SaveAs(savePath);
            return savePath;
        }

        private static bool HasImageSignature(byte[] header, int length)
        {
            if (length < 3)
            {
                return false;
            }

            // PNG: 89 50 4E 47
            if (length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
            {
                return true;
            }

            // JPEG: FF D8 FF
            if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            {
                return true;
            }

            // GIF: "GIF87a" / "GIF89a"
            if (length >= 4 && header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46
                && (header[3] == 0x38))
            {
                return true;
            }

            // WEBP: "RIFF" .... "WEBP" (8 bytes)
            if (length >= 8 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                && header[8 - 4] == 0x57 && header[8 - 3] == 0x45 && header[8 - 2] == 0x42 && header[8 - 1] == 0x50)
            {
                return true;
            }

            // BMP: "BM"
            if (header[0] == 0x42 && header[1] == 0x4D)
            {
                return true;
            }

            return false;
        }
    }
}