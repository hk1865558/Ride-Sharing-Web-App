using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RideSharingApp.Models
{
    public class Booking
    {
        [Key]
        public int BookingId { get; set; }

        [ForeignKey("Ride")]
        public int RideId { get; set; }

        [ForeignKey("Customer")]
        public int CustomerId { get; set; }

        public int SeatsBooked { get; set; }

        [Required]
        [StringLength(200)]
        public string PickupLocation { get; set; }

        [Required]
        [StringLength(200)]
        public string DropLocation { get; set; }

        public decimal? PickupLatitude { get; set; }
        public decimal? PickupLongitude { get; set; }
        public decimal? DropLatitude { get; set; }
        public decimal? DropLongitude { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal? DistanceKM { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal? Fare { get; set; }

        public string BookingStatus { get; set; } = "Pending";
        public DateTime BookingTime { get; set; } = DateTime.Now;
        public string PaymentMethod { get; set; } = "Cash";
        public bool IsPaid { get; set; } = false;

        public virtual Ride Ride { get; set; }
        public virtual User Customer { get; set; }
    }
}