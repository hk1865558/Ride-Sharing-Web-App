using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RideSharingApp.Models
{
    public class RideHistory
    {
        [Key]
        public int HistoryId { get; set; }

        [ForeignKey("Booking")]
        public int BookingId { get; set; }

        [ForeignKey("Ride")]
        public int RideId { get; set; }

        [ForeignKey("Customer")]
        public int CustomerId { get; set; }

        [ForeignKey("Driver")]
        public int DriverId { get; set; }

        [StringLength(200)]
        public string Source { get; set; }

        [StringLength(200)]
        public string Destination { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal DistanceKM { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal Fare { get; set; }

        public int SeatsBooked { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public DateTime CompletedAt { get; set; } = DateTime.Now;

        public virtual Booking Booking { get; set; }
        public virtual Ride Ride { get; set; }
        public virtual User Customer { get; set; }
        public virtual User Driver { get; set; }
    }
}