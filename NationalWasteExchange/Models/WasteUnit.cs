using System.ComponentModel.DataAnnotations;

namespace NationalWasteExchange.Models
{
    public class WasteUnit
    {
        public WasteUnit()
        {
            IsActive = true;
        }

        [Key]
        public int WasteUnitId { get; set; }

        [Required]
        [StringLength(50)]
        public string UnitName { get; set; }

        public bool IsActive { get; set; }
    }
}