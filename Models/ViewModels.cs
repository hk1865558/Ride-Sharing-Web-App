using System;
using System.Collections.Generic;

namespace RideSharingApp.Models
{

    public class LoginViewModel
    {
        public string Email { get; set; }
        public string Password { get; set; }
        public bool RememberMe { get; set; }
    }

    public class RegisterViewModel
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Password { get; set; }
        public string ConfirmPassword { get; set; }
        public string Role { get; set; }
    }

    // Customer ViewModels
    public class CustomerDashboardViewModel
    {
        public List<UpcomingRideViewModel> UpcomingRides { get; set; }
        public List<ReviewViewModel> RecentReviews { get; set; }
        public List<NotificationViewModel> Notifications { get; set; }
        public List<RideHistoryViewModel> RideHistory { get; set; } = new List<RideHistoryViewModel>();
    }

    public class UpcomingRideViewModel
    {
        public int BookingId { get; set; }
        public string Source { get; set; }
        public string Destination { get; set; }
        public DateTime DepartureTime { get; set; }
        public int SeatsBooked { get; set; }
        public decimal Fare { get; set; }
        public string DriverName { get; set; }
        public string Status { get; set; }
    }

    public class RideHistoryViewModel
    {
        public int BookingId { get; set; }
        public string Source { get; set; }
        public string Destination { get; set; }
        public decimal Fare { get; set; }
        public DateTime CompletedAt { get; set; }
        public string DriverName { get; set; }
        public string PaymentMethod { get; set; }
        public int SeatsBooked { get; set; }
    }
    public class ReviewViewModel
    {
        public int ReviewId { get; set; }
        public int Rating { get; set; }
        public string Comment { get; set; }
        public string DriverName { get; set; }
        public string CustomerName { get; set; }
        public DateTime CreatedAt { get; set; }
        public string ReplyComment { get; set; }
    }

    public class AvailableRideViewModel
    {
        public int RideId { get; set; }
        public string Source { get; set; }
        public string Destination { get; set; }
        public DateTime DepartureTime { get; set; }
        public decimal Price { get; set; }
        public int AvailableSeats { get; set; }
        public string DriverName { get; set; }
        public string CarModel { get; set; }
        public string CarNumber { get; set; }
        public string DriverPhone { get; set; }
    }

    public class BookingRequest
    {
        public int RideId { get; set; }
        public int Seats { get; set; }
        public string PickupLocation { get; set; }
        public string DropLocation { get; set; }
    }

    // Driver ViewModels
    public class DriverDashboardViewModel
    {
        public List<ScheduledRideViewModel> TodayRides { get; set; } = new List<ScheduledRideViewModel>();  // Changed from List<Ride>
        public List<ScheduledRideViewModel> UpcomingScheduledRides { get; set; } = new List<ScheduledRideViewModel>();  // Changed from List<Ride>
        public List<BookingDetailsViewModel> ActiveBookings { get; set; } = new List<BookingDetailsViewModel>();  // Changed from List<Booking>
        public List<BookingDetailsViewModel> CompletedBookings { get; set; } = new List<BookingDetailsViewModel>();  // Changed from List<Booking>
        public decimal TotalEarnings { get; set; }
        public VehicleViewModel Vehicle { get; set; }  // Changed from Vehicle
        public List<NotificationViewModel> Notifications { get; set; } = new List<NotificationViewModel>();  // Changed from List<Notification>
    }
    public class ScheduledRideViewModel
    {
        public int RideId { get; set; }
        public string Source { get; set; }
        public string Destination { get; set; }
        public DateTime DepartureTime { get; set; }
        public int TotalSeats { get; set; }
        public int AvailableSeats { get; set; }
        public decimal Price { get; set; }
    }

    public class ScheduleRideViewModel
    {
        public string Source { get; set; }
        public string Destination { get; set; }
        public DateTime DepartureTime { get; set; }
        public decimal Price { get; set; }
        public int TotalSeats { get; set; }
    }

    public class AddVehicleViewModel
    {
        public string CarModel { get; set; }
        public string CarNumber { get; set; }
        public string CarColor { get; set; }
        public int TotalSeats { get; set; }
    }

    public class VehicleViewModel
    {
        public int VehicleId { get; set; }
        public string CarModel { get; set; }
        public string CarNumber { get; set; }
        public string CarColor { get; set; }
        public int TotalSeats { get; set; }
    }

    public class BookingDetailsViewModel
    {
        public int BookingId { get; set; }
        public string CustomerName { get; set; }
        public string CustomerPhone { get; set; }
        public int SeatsBooked { get; set; }
        public string PickupLocation { get; set; }
        public string DropLocation { get; set; }
        public DateTime BookingTime { get; set; }
        public decimal Fare { get; set; }
        public string Status { get; set; }
        public string PaymentMethod { get; set; }
        public string PaymentStatus { get; set; }
    }   // Review ViewModel
    public class SubmitReviewViewModel
    {
        public int RideId { get; set; }
        public int Rating { get; set; }
        public string Comment { get; set; }
    }
    // Add these to existing ViewModels.cs

    public class CancelRideViewModel
    {
        public int BookingId { get; set; }
        public string CancellationReason { get; set; }
    }

    public class PickupConfirmationViewModel
    {
        public int BookingId { get; set; }
        public string OtpCode { get; set; }
    }

    public class CompleteRideViewModel
    {
        public int BookingId { get; set; }
        public decimal ActualDistance { get; set; }
        public decimal FinalFare { get; set; }
    }

    public class NotificationViewModel
    {
        public int NotificationId { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public string Type { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsRead { get; set; }
    }

    public class RideStatusViewModel
    {
        public int BookingId { get; set; }
        public string Status { get; set; } // Confirmed, PickedUp, Completed, Cancelled
        public string DriverName { get; set; }
        public string DriverPhone { get; set; }
        public string PickupLocation { get; set; }
        public string DropLocation { get; set; }
        public DateTime EstimatedArrival { get; set; }
        public string OtpCode { get; set; }
    }
    public class ActiveRideViewModel
    {
        public int BookingId { get; set; }
        public int RideId { get; set; }
        public string DriverName { get; set; }
        public string DriverPhone { get; set; }
        public string CarModel { get; set; }
        public string CarNumber { get; set; }
        public string CarColor { get; set; }
        public string Source { get; set; }
        public string Destination { get; set; }
        public DateTime DepartureTime { get; set; }
        public int CurrentStopIndex { get; set; }
        public int? EstimatedTimeRemaining { get; set; }
        public decimal? DistanceRemaining { get; set; }
        public string RideStatus { get; set; }
        public int TotalSeats { get; set; }
        public int AvailableSeats { get; set; }
        public List<RideStop> Stops { get; set; }
        public List<PassengerInfo> Passengers { get; set; }
        public List<RideRequest> PendingRequests { get; set; }
    }

    public class RideStop
    {
        public int StopId { get; set; }
        public int StopOrder { get; set; }
        public string StopLocation { get; set; }
        public DateTime? EstimatedArrivalTime { get; set; }
        public DateTime? ActualArrivalTime { get; set; }
        public string StopStatus { get; set; }
        public bool IsCurrentStop { get; set; }
    }

    public class PassengerInfo
    {
        public int BookingId { get; set; }
        public string PassengerName { get; set; }
        public string PassengerPhone { get; set; }
        public string PickupLocation { get; set; }
        public string DropLocation { get; set; }
        public int SeatsBooked { get; set; }
        public bool IsOnboard { get; set; }
        public bool IsCompleted { get; set; }
    }

    public class RideRequest
    {
        public int RequestId { get; set; }
        public int BookingId { get; set; }
        public string CustomerName { get; set; }
        public string PickupLocation { get; set; }
        public string DropLocation { get; set; }
        public int SeatsRequested { get; set; }
        public DateTime RequestedAt { get; set; }
    }

    public class LocationUpdate
    {
        public int BookingId { get; set; }
        public decimal Latitude { get; set; }
        public decimal Longitude { get; set; }
    }

    public class StopArrivalViewModel
    {
        public int BookingId { get; set; }
        public int StopOrder { get; set; }
        public string StopLocation { get; set; }
    }
    public class FamousRouteViewModel
    {
        public int Id { get; set; }
        public string RouteName { get; set; }
        public string StartLocation { get; set; }
        public string EndLocation { get; set; }
        public decimal DistanceKm { get; set; }
        public int EstimatedTimeMinutes { get; set; }
        public decimal EstimatedPrice { get; set; }
        public string RouteImage { get; set; }
        public int PopularityScore { get; set; } // 1-100
    }

    public class RoutesListViewModel
    {
        public List<FamousRouteViewModel> TopRoutes { get; set; }
        public string SelectedRoute { get; set; }
    }
    // Notification Delete Request Models
    public class DeleteNotificationRequest
    {
        public int NotificationId { get; set; }
    }

    public class DeleteMultipleNotificationsRequest
    {
        public List<int> NotificationIds { get; set; }
    }
    // QR Code Payment ViewModels
    public class QRCodeViewModel
    {
        public int BookingId { get; set; }
        public string QRCodeData { get; set; }
        public string PaymentMethod { get; set; }
    }

    public class PaymentConfirmationViewModel
    {
        public int BookingId { get; set; }
        public string PaymentMethod { get; set; }
        public bool PaymentReceived { get; set; }
    }

    public class RideReceiptViewModel
    {
        public int ReceiptId { get; set; }
        public int BookingId { get; set; }
        public int RideId { get; set; }
        public string CustomerName { get; set; }
        public string DriverName { get; set; }
        public string Source { get; set; }
        public string Destination { get; set; }
        public DateTime RideDate { get; set; }
        public int SeatsBooked { get; set; }
        public decimal Fare { get; set; }
        public string PaymentMethod { get; set; }
        public string PaymentStatus { get; set; }
        public DateTime PaymentDate { get; set; }
        public string ReceiptNumber { get; set; }
    }
}