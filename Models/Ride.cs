using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RideSharingApp.Models
{
    public class Ride
    {
        [Key]
        public int RideId { get; set; }

        [ForeignKey("Driver")]
        public int DriverId { get; set; }

        [Required]
        [StringLength(200)]
        public string Source { get; set; }

        [Required]
        [StringLength(200)]
        public string Destination { get; set; }

        public decimal? SourceLatitude { get; set; }
        public decimal? SourceLongitude { get; set; }
        public decimal? DestLatitude { get; set; }
        public decimal? DestLongitude { get; set; }

        [Required]
        public DateTime DepartureTime { get; set; }

        public DateTime? ArrivalTime { get; set; }

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        public decimal Price { get; set; }

        [Required]
        public int TotalSeats { get; set; }

        public int AvailableSeats { get; set; }

        public string Status { get; set; } = "Scheduled";
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public virtual User Driver { get; set; }
    }
}