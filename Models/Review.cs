using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RideSharingApp.Models
{
    public class Review
    {
        [Key]
        public int ReviewId { get; set; }

        [ForeignKey("Ride")]
        public int RideId { get; set; }

        [ForeignKey("Customer")]
        public int CustomerId { get; set; }

        [ForeignKey("Driver")]
        public int DriverId { get; set; }

        [Range(1, 5)]
        public int Rating { get; set; }

        [StringLength(500)]
        public string Comment { get; set; }

        [StringLength(500)]
        public string ReplyComment { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public virtual Ride Ride { get; set; }
        public virtual User Customer { get; set; }
        public virtual User Driver { get; set; }
    }
}