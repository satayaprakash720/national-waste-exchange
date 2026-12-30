using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// Admin-side company verification state for a business profile. One row per
    /// company (user). DICA is the Myanmar company-registry authority; the
    /// status values are stored in English and translated at display time.
    /// </summary>
    [Table("CompanyVerifications")]
    public class CompanyVerification
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        /// <summary>Not Submitted, Submitted, Verified or Mismatch.</summary>
        [StringLength(30)]
        public string DicaStatus { get; set; }

        /// <summary>Pending, Verified, Rejected or Suspended.</summary>
        [StringLength(20)]
        public string VerificationStatus { get; set; }

        [StringLength(60)]
        public string DicaReference { get; set; }

        [StringLength(500)]
        public string RejectionReason { get; set; }

        [StringLength(500)]
        public string Notes { get; set; }

        public DateTime? DicaCheckedAt { get; set; }

        public DateTime? VerifiedAt { get; set; }

        public int? VerifiedByUserId { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        public CompanyVerification()
        {
            DicaStatus = "Not Submitted";
            VerificationStatus = "Pending";
            CreatedAt = DateTime.Now;
            UpdatedAt = DateTime.Now;
        }
    }

    /// <summary>Audit trail for every verification decision an admin makes.</summary>
    [Table("CompanyVerificationHistories")]
    public class CompanyVerificationHistory
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        [StringLength(50)]
        public string Action { get; set; }

        [StringLength(20)]
        public string PreviousStatus { get; set; }

        [StringLength(20)]
        public string NewStatus { get; set; }

        [StringLength(30)]
        public string DicaStatus { get; set; }

        [StringLength(500)]
        public string Note { get; set; }

        public int? PerformedByUserId { get; set; }

        public DateTime CreatedAt { get; set; }

        public CompanyVerificationHistory()
        {
            CreatedAt = DateTime.Now;
        }
    }
}
