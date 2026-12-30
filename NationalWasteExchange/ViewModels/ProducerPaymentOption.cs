namespace NationalWasteExchange.ViewModels
{
    /// <summary>
    /// A producer payment option as shown on the recycler checkout page.
    /// Only enabled methods with the producer's own QR code are listed.
    /// </summary>
    public class ProducerPaymentOption
    {
        public string Method { get; set; }
        public string AccountName { get; set; }
        public string AccountNumber { get; set; }
        public string QrImageUrl { get; set; }
    }
}
