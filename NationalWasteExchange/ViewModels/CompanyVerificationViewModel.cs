using System;
using System.Collections.Generic;

namespace NationalWasteExchange.ViewModels
{
    /// <summary>One row on the Company Verification list.</summary>
    public class CompanyVerificationRow
    {
        public int UserId { get; set; }
        public string CompanyName { get; set; }
        public string RegistrationNumber { get; set; }
        public string ContactPerson { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public string City { get; set; }
        public string Region { get; set; }
        public string Role { get; set; }
        public string Description { get; set; }
        public string ProfileImagePath { get; set; }
        public bool IsActive { get; set; }

        public string DicaStatus { get; set; }
        public string VerificationStatus { get; set; }
        public string DicaReference { get; set; }
        public string RejectionReason { get; set; }
        public string Notes { get; set; }
        public DateTime? DicaCheckedAt { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public string VerifiedByName { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime UpdatedAt { get; set; }

        public int ListingsCount { get; set; }
        public int OrdersCount { get; set; }

        public CompanyVerificationRow()
        {
            DicaStatus = "Not Submitted";
            VerificationStatus = "Pending";
        }
    }

    /// <summary>List page model: summary counters, filters and the filtered rows.</summary>
    public class CompanyVerificationViewModel
    {
        public List<CompanyVerificationRow> Companies { get; set; }
        public int TotalCompanies { get; set; }
        public int PendingCount { get; set; }
        public int VerifiedCount { get; set; }
        public int SuspendedCount { get; set; }
        public int FilteredCount { get; set; }

        public string Query { get; set; }
        public string DicaFilter { get; set; }
        public string StatusFilter { get; set; }

        public CompanyVerificationViewModel()
        {
            Companies = new List<CompanyVerificationRow>();
        }
    }

    /// <summary>One entry in a company's verification timeline.</summary>
    public class CompanyVerificationHistoryItem
    {
        public int Id { get; set; }
        public string Action { get; set; }
        public string PreviousStatus { get; set; }
        public string NewStatus { get; set; }
        public string DicaStatus { get; set; }
        public string Note { get; set; }
        public string PerformedByName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>Detail page model for a single company.</summary>
    public class CompanyVerificationDetailsViewModel
    {
        public CompanyVerificationRow Company { get; set; }
        public List<CompanyVerificationHistoryItem> History { get; set; }

        public CompanyVerificationDetailsViewModel()
        {
            History = new List<CompanyVerificationHistoryItem>();
        }
    }
}
