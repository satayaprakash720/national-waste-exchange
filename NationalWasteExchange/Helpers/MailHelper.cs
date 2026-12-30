using System;
using System.Configuration;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Web.Hosting;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Minimal SMTP mail sender for password reset and account messages.
    ///
    /// If SMTP is not configured (the normal case in local development), the
    /// message is written to App_Data/Mail instead of being sent, and
    /// <see cref="IsConfigured"/> returns false so the UI can show the reset link
    /// directly. This keeps the feature usable on a demo machine without a mail
    /// server while remaining production-ready once appSettings are filled in.
    /// </summary>
    public static class MailHelper
    {
        public static bool IsConfigured
        {
            get { return !string.IsNullOrWhiteSpace(Setting("SmtpHost")); }
        }

        public static string BaseUrl
        {
            get
            {
                string configured = Setting("SiteBaseUrl");
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    return configured.TrimEnd('/');
                }

                var request = System.Web.HttpContext.Current != null
                    ? System.Web.HttpContext.Current.Request
                    : null;
                if (request != null && request.Url != null)
                {
                    return request.Url.GetLeftPart(UriPartial.Authority);
                }
                return "https://localhost:44399";
            }
        }

        /// <summary>
        /// Sends an HTML email. Returns true when the message was sent OR written
        /// to the local outbox (development fallback).
        /// </summary>
        public static bool Send(string to, string subject, string htmlBody, out string error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(to))
            {
                error = "No recipient address.";
                return false;
            }

            if (!IsConfigured)
            {
                return WriteToOutbox(to, subject, htmlBody, out error);
            }

            try
            {
                string host = Setting("SmtpHost");
                int port = ParseInt(Setting("SmtpPort"), 587);
                bool enableSsl = !string.Equals(Setting("SmtpEnableSsl"), "false", StringComparison.OrdinalIgnoreCase);
                string from = Setting("SmtpFrom");
                if (string.IsNullOrWhiteSpace(from))
                {
                    from = Setting("SmtpUser");
                }
                if (string.IsNullOrWhiteSpace(from))
                {
                    from = "no-reply@nationalwasteexchange.local";
                }

                using (var message = new MailMessage())
                using (var client = new SmtpClient(host, port))
                {
                    message.From = new MailAddress(from, "National Waste Exchange");
                    message.To.Add(to);
                    message.Subject = subject;
                    message.Body = htmlBody;
                    message.IsBodyHtml = true;

                    string user = Setting("SmtpUser");
                    string password = Setting("SmtpPassword");
                    if (!string.IsNullOrWhiteSpace(user))
                    {
                        client.Credentials = new NetworkCredential(user, password);
                    }
                    client.EnableSsl = enableSsl;
                    client.Timeout = 15000;
                    client.Send(message);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                // Never lose the message: keep a copy in the outbox for diagnosis.
                string outboxError;
                WriteToOutbox(to, subject, htmlBody, out outboxError);
                return false;
            }
        }

        private static bool WriteToOutbox(string to, string subject, string htmlBody, out string error)
        {
            error = null;
            try
            {
                string folder = HostingEnvironment.MapPath("~/App_Data/Mail");
                if (string.IsNullOrEmpty(folder))
                {
                    folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Mail");
                }
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                string safeSubject = MakeSafe(subject);
                string file = Path.Combine(folder,
                    DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + safeSubject + ".html");

                var sb = new StringBuilder();
                sb.AppendLine("<!-- To: " + to + " -->");
                sb.AppendLine("<!-- Subject: " + subject + " -->");
                sb.AppendLine(htmlBody);
                File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static string MakeSafe(string value)
        {
            if (string.IsNullOrEmpty(value)) return "mail";
            var sb = new StringBuilder();
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == ' ' || c == '-' || c == '_') sb.Append('_');
            }
            string result = sb.ToString();
            return result.Length > 60 ? result.Substring(0, 60) : result;
        }

        private static string Setting(string key)
        {
            return ConfigurationManager.AppSettings[key];
        }

        private static int ParseInt(string value, int fallback)
        {
            int parsed;
            return int.TryParse(value, out parsed) ? parsed : fallback;
        }
    }
}
