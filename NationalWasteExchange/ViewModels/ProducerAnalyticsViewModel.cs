using System.Collections.Generic;

namespace NationalWasteExchange.ViewModels
{
    /// <summary>
    /// Payload for the producer "Sales & Income Analytics" chart.
    /// One instance represents a single chart type over a single time range.
    /// </summary>
    public class ProducerAnalyticsViewModel
    {
        // orders | income | daily | monthly
        public string Type { get; set; }

        // 7d | monthly | yearly
        public string Range { get; set; }

        public string Title { get; set; }
        public string Subtitle { get; set; }

        // "MMK" for money series, "orders" for counts.
        public string Unit { get; set; }

        // bar | line
        public string ChartStyle { get; set; }

        public bool IsCurrency { get; set; }

        public decimal Total { get; set; }
        public decimal Peak { get; set; }

        public List<string> Labels { get; set; }
        public List<decimal> Values { get; set; }

        public ProducerAnalyticsViewModel()
        {
            Labels = new List<string>();
            Values = new List<decimal>();
        }
    }
}
