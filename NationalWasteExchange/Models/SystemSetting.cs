using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NationalWasteExchange.Models
{
    /// <summary>
    /// Stores configurable environmental conversion factors (admin-managed,
    /// NOT hard-coded scientific values).
    /// </summary>
    [Table("SystemSettings")]
    public class SystemSetting
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Key { get; set; }

        public string Value { get; set; }

        [StringLength(250)]
        public string Description { get; set; }

        [StringLength(20)]
        public string DataType { get; set; } // decimal | int | string | bool

        public DateTime UpdatedAt { get; set; }
    }
}
