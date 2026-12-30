using System;
using System.Collections.Generic;
using System.Text;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Tiny CSV builder for report exports. Uses CRLF line endings and escapes
    /// quotes so the output opens cleanly in Excel.
    /// </summary>
    public static class CsvExportHelper
    {
        public static string Build(IEnumerable<string[]> rows)
        {
            var sb = new StringBuilder();
            if (rows != null)
            {
                foreach (var row in rows)
                {
                    if (row == null) continue;
                    for (int i = 0; i < row.Length; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(Escape(row[i]));
                    }
                    sb.Append("\r\n");
                }
            }
            return sb.ToString();
        }

        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            bool needsQuotes = value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0;
            string escaped = value.Replace("\"", "\"\"");
            return needsQuotes ? "\"" + escaped + "\"" : escaped;
        }

        public static string FileName(string prefix)
        {
            return prefix + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv";
        }
    }
}
