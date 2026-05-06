using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RideSharingApp.Models
{
    public class Vehicle
    {
        [Key]
        public int VehicleId { get; set; }

        [ForeignKey("Driver")]
        public int DriverId { get; set; }

        [Required]
        [StringLength(100)]
        public string CarModel { get; set; }

        [Required]
        [StringLength(50)]
        public string CarNumber { get; set; }

        [StringLength(50)]
        public string CarColor { get; set; }

        [Range(1, 8)]
        public int TotalSeats { get; set; }

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public virtual User Driver { get; set; }
    }
}