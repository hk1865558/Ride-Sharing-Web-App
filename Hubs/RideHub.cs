using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.Data.SqlClient;

namespace RideSharingApp.Hubs
{
    [Authorize]
    public class RideHub : Hub
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;

        public RideHub(IConfiguration configuration)
        {
            _configuration = configuration;
            _connectionString = _configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        public override async Task OnConnectedAsync()
        {
            var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(userId))
            {
                Console.WriteLine($"User {userId} connected. ConnectionId: {Context.ConnectionId}");
            }
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception exception)
        {
            var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(userId))
            {
                Console.WriteLine($"User {userId} disconnected. Reason: {exception?.Message}");
            }
            await base.OnDisconnectedAsync(exception);
        }

        public async Task JoinRideGroup(int rideId)
        {
            var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var groupName = $"ride_{rideId}";
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            Console.WriteLine($"User {userId} joined ride group: {groupName}");
        }

        public async Task LeaveRideGroup(int rideId)
        {
            var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var groupName = $"ride_{rideId}";
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
            Console.WriteLine($"User {userId} left ride group: {groupName}");
        }

        public async Task UpdateDriverLocation(int rideId, decimal latitude, decimal longitude)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("DriverLocationUpdated", latitude, longitude);
        }

        public async Task NotifyStopArrival(int rideId, int stopOrder, string stopLocation)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("StopArrival", stopOrder, stopLocation);
        }

        public async Task NotifyPassengerCompleted(int rideId, int bookingId, int availableSeats)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("PassengerCompleted", bookingId, availableSeats);
        }

        public async Task NotifyNewRideRequest(int rideId, object requestData)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("NewRideRequest", requestData);
        }

        public async Task NotifyRideCancelled(int rideId, string cancelledBy)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("RideCancelled", cancelledBy);
        }

        public async Task UpdateSeatAvailability(int rideId, int availableSeats)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("SeatsUpdated", availableSeats);
        }

        public async Task UpdateETA(int rideId, int minutesRemaining, decimal distanceRemaining)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("ETAUpdated", minutesRemaining, distanceRemaining);
        }

        public async Task SendNotificationToUser(int userId, string title, string message)
        {
            await Clients.User(userId.ToString()).SendAsync("ReceiveNotification", title, message);
        }

        public async Task SendMessageToRide(int rideId, string user, string message)
        {
            await Clients.Group($"ride_{rideId}").SendAsync("ReceiveMessage", user, message);
        }

        
    }
}