namespace NationalWasteExchange.ViewModels
{
    public class SidebarNotifBags
    {
        public int PendingRequests { get; set; }
        // Orders the recycler has paid (receipt uploaded) that the producer
        // still has to confirm. These are actionable and were previously invisible.
        public int PaymentReceipts { get; set; }
        public int PendingListings { get; set; }
        public int UnreadMessages { get; set; }
        // Unread real conversations (producer <-> recycler, member <-> admin).
        // Kept separate from UnreadMessages because the admin sidebar shows the
        // conversation inbox and the contact-message inbox as two menu items.
        public int UnreadConversations { get; set; }
        public int MyRequests { get; set; }
        public int Users { get; set; }
        public int Escrow { get; set; }
        public int Listings { get; set; }
        public int OutOfStock { get; set; }
    }
}