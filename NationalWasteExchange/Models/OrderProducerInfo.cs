namespace NationalWasteExchange.Models
{
    /// <summary>
    /// Lightweight producer/seller card used on the recycler's My Orders table,
    /// so the buyer can see who owns the listing they ordered from.
    /// </summary>
    public class OrderProducerInfo
    {
        public int UserId { get; set; }
        public string DisplayName { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string Location { get; set; }
        public bool IsVerified { get; set; }
    }
}
