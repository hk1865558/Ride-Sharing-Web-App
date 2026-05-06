using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using RideSharingApp.Hubs;
using RideSharingApp.Models;
using System.Security.Claims;

namespace RideSharingApp.Controllers
{
    [Authorize]
    public class RideTrackingController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;
        private readonly IHubContext<RideHub> _hubContext;

        public RideTrackingController(IConfiguration configuration, IHubContext<RideHub> hubContext)
        {
            _configuration = configuration;
            _connectionString = _configuration.GetConnectionString("DefaultConnection");
            _hubContext = hubContext;
        }

        [Authorize(Roles = "Driver")]
        [HttpGet]
        public async Task<IActionResult> ActiveRide(int bookingId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                // Get ride details
                string query = @"
                    SELECT b.BookingId, b.RideId, u.Name as DriverName, u.Phone as DriverPhone,
                           v.CarModel, v.CarNumber, v.CarColor, r.DepartureTime,
                           b.CurrentStopIndex, b.EstimatedTimeRemaining, b.DistanceRemaining,
                           r.TotalSeats, r.AvailableSeats, r.Source, r.Destination
                    FROM Bookings b
                    INNER JOIN Rides r ON b.RideId = r.RideId
                    INNER JOIN Users u ON r.DriverId = u.UserId
                    INNER JOIN Vehicles v ON u.UserId = v.DriverId
                    WHERE b.BookingId = @BookingId AND r.DriverId = @DriverId";

                var model = new ActiveRideViewModel();

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    cmd.Parameters.AddWithValue("@DriverId", driverId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            model.BookingId = reader.GetInt32(0);
                            model.RideId = reader.GetInt32(1);
                            model.DriverName = reader.GetString(2);
                            model.DriverPhone = reader.GetString(3);
                            model.CarModel = reader.GetString(4);
                            model.CarNumber = reader.GetString(5);
                            model.CarColor = reader.GetString(6);
                            model.DepartureTime = reader.GetDateTime(7);
                            model.CurrentStopIndex = reader.GetInt32(8);
                            model.EstimatedTimeRemaining = reader.IsDBNull(9) ? null : reader.GetInt32(9);
                            model.DistanceRemaining = reader.IsDBNull(10) ? null : reader.GetDecimal(10);
                            model.TotalSeats = reader.GetInt32(11);
                            model.AvailableSeats = reader.GetInt32(12);
                            model.Source = reader.GetString(13);
                            model.Destination = reader.GetString(14);
                        }
                    }
                }

                model.Stops = await GetRideStops(bookingId);
                model.Passengers = await GetPassengersOnBoard(bookingId);
                model.PendingRequests = await GetPendingRequests(bookingId);

                return View(model);
            }
        }

        [Authorize(Roles = "Customer")]
        [HttpGet]
        public async Task<IActionResult> TrackRide(int bookingId)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string query = @"
                    SELECT b.BookingId, b.RideId, u.Name as DriverName, u.Phone as DriverPhone,
                           v.CarModel, v.CarNumber, v.CarColor, r.DepartureTime,
                           b.CurrentStopIndex, b.EstimatedTimeRemaining, b.DistanceRemaining,
                           b.PickupLocation, b.DropLocation, r.TotalSeats, r.AvailableSeats,
                           r.Source, r.Destination
                    FROM Bookings b
                    INNER JOIN Rides r ON b.RideId = r.RideId
                    INNER JOIN Users u ON r.DriverId = u.UserId
                    INNER JOIN Vehicles v ON u.UserId = v.DriverId
                    WHERE b.BookingId = @BookingId AND b.CustomerId = @CustomerId";

                var model = new ActiveRideViewModel();

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            model.BookingId = reader.GetInt32(0);
                            model.RideId = reader.GetInt32(1);
                            model.DriverName = reader.GetString(2);
                            model.DriverPhone = reader.GetString(3);
                            model.CarModel = reader.GetString(4);
                            model.CarNumber = reader.GetString(5);
                            model.CarColor = reader.GetString(6);
                            model.DepartureTime = reader.GetDateTime(7);
                            model.CurrentStopIndex = reader.GetInt32(8);
                            model.EstimatedTimeRemaining = reader.IsDBNull(9) ? null : reader.GetInt32(9);
                            model.DistanceRemaining = reader.IsDBNull(10) ? null : reader.GetDecimal(10);
                            model.TotalSeats = reader.GetInt32(13);
                            model.AvailableSeats = reader.GetInt32(14);
                            model.Source = reader.GetString(15);
                            model.Destination = reader.GetString(16);
                        }
                    }
                }

                model.Stops = await GetRideStops(bookingId);

                return View(model);
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateLocation([FromBody] LocationUpdate model)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string query = @"
                    UPDATE ActiveRides 
                    SET DriverLatitude = @Latitude, DriverLongitude = @Longitude, LastUpdated = GETDATE()
                    WHERE BookingId = @BookingId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Latitude", model.Latitude);
                    cmd.Parameters.AddWithValue("@Longitude", model.Longitude);
                    cmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            // Broadcast to all users in the ride
            await _hubContext.Clients.Group($"ride_{model.BookingId}").SendAsync("DriverLocationUpdated", model.Latitude, model.Longitude);

            return Json(new { success = true });
        }

        [HttpPost]
        [Authorize(Roles = "Driver")]
        public async Task<IActionResult> ArriveAtStop([FromBody] StopArrivalViewModel model)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        // Update stop as reached
                        string updateStop = @"
                            UPDATE RideStops 
                            SET ActualArrivalTime = GETDATE(), StopStatus = 'Reached'
                            WHERE BookingId = @BookingId AND StopOrder = @StopOrder";

                        using (SqlCommand cmd = new SqlCommand(updateStop, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            cmd.Parameters.AddWithValue("@StopOrder", model.StopOrder);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // Update current stop index
                        string updateBooking = @"
                            UPDATE Bookings 
                            SET CurrentStopIndex = @StopOrder, LastLocationUpdate = GETDATE()
                            WHERE BookingId = @BookingId";

                        using (SqlCommand cmd = new SqlCommand(updateBooking, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@StopOrder", model.StopOrder);
                            cmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        transaction.Commit();

                        // Broadcast stop arrival to all users
                        await _hubContext.Clients.Group($"ride_{model.BookingId}").SendAsync("StopArrival", model.StopOrder, model.StopLocation);

                        return Json(new { success = true, message = $"Arrived at {model.StopLocation}" });
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        return Json(new { success = false, message = ex.Message });
                    }
                }
            }
        }

        [HttpPost]
        [Authorize(Roles = "Driver")]
        public async Task<IActionResult> CompletePassengerRide(int bookingId, int passengerBookingId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        // Get seats count before completing
                        int seatsBooked = 0;
                        int rideId = 0;

                        string getSeats = "SELECT SeatsBooked, RideId FROM Bookings WHERE BookingId = @BookingId";
                        using (SqlCommand cmd = new SqlCommand(getSeats, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@BookingId", passengerBookingId);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                if (await reader.ReadAsync())
                                {
                                    seatsBooked = reader.GetInt32(0);
                                    rideId = reader.GetInt32(1);
                                }
                            }
                        }

                        // Mark passenger ride as completed
                        string completeQuery = @"
                            UPDATE Bookings 
                            SET BookingStatus = 'Completed', CompletedAt = GETDATE()
                            WHERE BookingId = @BookingId";

                        using (SqlCommand cmd = new SqlCommand(completeQuery, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@BookingId", passengerBookingId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // Add to ride history
                        string historyQuery = @"
                            INSERT INTO RideHistory (BookingId, RideId, CustomerId, DriverId, Source, Destination, Fare, SeatsBooked, CompletedAt)
                            SELECT BookingId, RideId, CustomerId, @DriverId, PickupLocation, DropLocation, Fare, SeatsBooked, GETDATE()
                            FROM Bookings WHERE BookingId = @BookingId";

                        using (SqlCommand cmd = new SqlCommand(historyQuery, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@BookingId", passengerBookingId);
                            cmd.Parameters.AddWithValue("@DriverId", driverId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // Update available seats in main ride
                        string updateSeats = @"
                            UPDATE Rides 
                            SET AvailableSeats = AvailableSeats + @SeatsBooked
                            WHERE RideId = @RideId";

                        using (SqlCommand cmd = new SqlCommand(updateSeats, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@SeatsBooked", seatsBooked);
                            cmd.Parameters.AddWithValue("@RideId", rideId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // Get updated available seats
                        int newAvailableSeats = 0;
                        string getNewSeats = "SELECT AvailableSeats FROM Rides WHERE RideId = @RideId";
                        using (SqlCommand cmd = new SqlCommand(getNewSeats, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@RideId", rideId);
                            newAvailableSeats = (int)await cmd.ExecuteScalarAsync();
                        }

                        transaction.Commit();

                        // Broadcast to all users in the ride
                        await _hubContext.Clients.Group($"ride_{bookingId}").SendAsync("PassengerCompleted", passengerBookingId, newAvailableSeats);

                        return Json(new { success = true, message = "Passenger ride completed!", availableSeats = newAvailableSeats });
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        return Json(new { success = false, message = ex.Message });
                    }
                }
            }
        }

        [HttpPost]
        public async Task<IActionResult> RequestRide(int rideId, int seats, string pickupLocation, string dropLocation)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                // Create booking request
                string insertQuery = @"
                    INSERT INTO Bookings (RideId, CustomerId, SeatsBooked, PickupLocation, DropLocation, BookingStatus)
                    VALUES (@RideId, @CustomerId, @Seats, @Pickup, @Drop, 'Pending');
                    SELECT SCOPE_IDENTITY();";

                int bookingId;
                using (SqlCommand cmd = new SqlCommand(insertQuery, conn))
                {
                    cmd.Parameters.AddWithValue("@RideId", rideId);
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);
                    cmd.Parameters.AddWithValue("@Seats", seats);
                    cmd.Parameters.AddWithValue("@Pickup", pickupLocation);
                    cmd.Parameters.AddWithValue("@Drop", dropLocation);
                    bookingId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                // Create ride request
                string requestQuery = @"
                    INSERT INTO RideRequests (BookingId, RequestStatus, RequestedAt)
                    VALUES (@BookingId, 'Pending', GETDATE())";

                using (SqlCommand cmd = new SqlCommand(requestQuery, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Get customer info for notification
                string customerQuery = "SELECT Name FROM Users WHERE UserId = @CustomerId";
                string customerName = "";
                using (SqlCommand cmd = new SqlCommand(customerQuery, conn))
                {
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);
                    customerName = (string)await cmd.ExecuteScalarAsync();
                }

                // Notify driver via SignalR
                var requestData = new
                {
                    RequestId = bookingId,
                    BookingId = bookingId,
                    CustomerName = customerName,
                    PickupLocation = pickupLocation,
                    DropLocation = dropLocation,
                    SeatsRequested = seats,
                    RequestedAt = DateTime.Now
                };

                await _hubContext.Clients.Group($"ride_{rideId}").SendAsync("NewRideRequest", requestData);

                return Json(new { success = true, message = "Ride request sent to driver!" });
            }
        }

        [HttpPost]
        [Authorize(Roles = "Driver")]
        public async Task<IActionResult> AcceptRideRequest(int requestId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        // Get booking details
                        string getBooking = @"
                            SELECT b.BookingId, b.SeatsBooked, b.PickupLocation, b.DropLocation, b.RideId
                            FROM RideRequests rq
                            INNER JOIN Bookings b ON rq.BookingId = b.BookingId
                            WHERE rq.RequestId = @RequestId";

                        int bookingId = 0, seatsBooked = 0, rideId = 0;
                        string pickup = "", drop = "";

                        using (SqlCommand cmd = new SqlCommand(getBooking, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@RequestId", requestId);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                if (await reader.ReadAsync())
                                {
                                    bookingId = reader.GetInt32(0);
                                    seatsBooked = reader.GetInt32(1);
                                    pickup = reader.GetString(2);
                                    drop = reader.GetString(3);
                                    rideId = reader.GetInt32(4);
                                }
                            }
                        }

                        // Update ride seats
                        string updateSeats = "UPDATE Rides SET AvailableSeats = AvailableSeats - @Seats WHERE RideId = @RideId";
                        using (SqlCommand cmd = new SqlCommand(updateSeats, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@Seats", seatsBooked);
                            cmd.Parameters.AddWithValue("@RideId", rideId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // Update request status
                        string updateRequest = @"
                            UPDATE RideRequests 
                            SET RequestStatus = 'Accepted', RespondedAt = GETDATE()
                            WHERE RequestId = @RequestId";

                        using (SqlCommand cmd = new SqlCommand(updateRequest, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@RequestId", requestId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // Update booking status
                        string updateBooking = @"
                            UPDATE Bookings 
                            SET BookingStatus = 'Confirmed'
                            WHERE BookingId = @BookingId";

                        using (SqlCommand cmd = new SqlCommand(updateBooking, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@BookingId", bookingId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // Add stop to ride
                        string addStop = @"
                            INSERT INTO RideStops (BookingId, StopOrder, StopLocation, EstimatedArrivalTime)
                            SELECT @BookingId, ISNULL(MAX(StopOrder), 0) + 1, @PickupLocation, DATEADD(MINUTE, 10, GETDATE())
                            FROM RideStops WHERE BookingId = (SELECT RideId FROM Bookings WHERE BookingId = @BookingId)";

                        using (SqlCommand cmd = new SqlCommand(addStop, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@BookingId", bookingId);
                            cmd.Parameters.AddWithValue("@PickupLocation", pickup);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        transaction.Commit();

                        // Get updated available seats
                        int availableSeats = 0;
                        string getSeats = "SELECT AvailableSeats FROM Rides WHERE RideId = @RideId";
                        using (SqlCommand cmd = new SqlCommand(getSeats, conn))
                        {
                            cmd.Parameters.AddWithValue("@RideId", rideId);
                            availableSeats = (int)await cmd.ExecuteScalarAsync();
                        }

                        // Broadcast to all users
                        await _hubContext.Clients.Group($"ride_{rideId}").SendAsync("SeatsUpdated", availableSeats);
                        await _hubContext.Clients.Group($"ride_{rideId}").SendAsync("RequestAccepted", requestId);

                        return Json(new { success = true, message = "Ride request accepted!", availableSeats = availableSeats });
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        return Json(new { success = false, message = ex.Message });
                    }
                }
            }
        }

        [HttpPost]
        public async Task<IActionResult> CancelRide(int bookingId, string reason)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var role = User.FindFirst(ClaimTypes.Role).Value;

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                // Get rideId for broadcast
                int rideId = 0;
                string getRide = "SELECT RideId FROM Bookings WHERE BookingId = @BookingId";
                using (SqlCommand cmd = new SqlCommand(getRide, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    rideId = (int)await cmd.ExecuteScalarAsync();
                }

                string query = @"
                    UPDATE Bookings 
                    SET BookingStatus = 'Cancelled', 
                        CancellationReason = @Reason, 
                        CancelledAt = GETDATE()
                    WHERE BookingId = @BookingId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Reason", reason);
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Broadcast cancellation to all users
                await _hubContext.Clients.Group($"ride_{rideId}").SendAsync("RideCancelled", role);

                return Json(new { success = true, message = "Ride cancelled successfully" });
            }
        }

        [HttpPost]
        [Authorize(Roles = "Driver")]
        public async Task<IActionResult> RejectRideRequest(int requestId)
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string query = @"
                    UPDATE RideRequests 
                    SET RequestStatus = 'Rejected', RespondedAt = GETDATE()
                    WHERE RequestId = @RequestId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@RequestId", requestId);
                    await cmd.ExecuteNonQueryAsync();
                }

                return Json(new { success = true, message = "Ride request rejected" });
            }
        }

        // Helper methods
        private async Task<List<RideStop>> GetRideStops(int bookingId)
        {
            var stops = new List<RideStop>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
                    SELECT StopId, StopOrder, StopLocation, EstimatedArrivalTime, 
                           ActualArrivalTime, StopStatus
                    FROM RideStops
                    WHERE BookingId = (SELECT RideId FROM Bookings WHERE BookingId = @BookingId)
                    ORDER BY StopOrder ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        int currentStopIndex = 0;
                        while (await reader.ReadAsync())
                        {
                            stops.Add(new RideStop
                            {
                                StopId = reader.GetInt32(0),
                                StopOrder = reader.GetInt32(1),
                                StopLocation = reader.GetString(2),
                                EstimatedArrivalTime = reader.IsDBNull(3) ? null : reader.GetDateTime(3),
                                ActualArrivalTime = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                                StopStatus = reader.GetString(5),
                                IsCurrentStop = false
                            });
                        }
                    }
                }
            }
            return stops;
        }

        private async Task<List<PassengerInfo>> GetPassengersOnBoard(int bookingId)
        {
            var passengers = new List<PassengerInfo>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
                    SELECT b.BookingId, u.Name, u.Phone, b.PickupLocation, b.DropLocation, 
                           b.SeatsBooked, b.BookingStatus
                    FROM Bookings b
                    INNER JOIN Users u ON b.CustomerId = u.UserId
                    WHERE b.RideId = (SELECT RideId FROM Bookings WHERE BookingId = @BookingId)
                    AND b.BookingStatus IN ('Confirmed', 'PickedUp', 'InProgress')
                    ORDER BY b.BookingTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            passengers.Add(new PassengerInfo
                            {
                                BookingId = reader.GetInt32(0),
                                PassengerName = reader.GetString(1),
                                PassengerPhone = reader.GetString(2),
                                PickupLocation = reader.GetString(3),
                                DropLocation = reader.GetString(4),
                                SeatsBooked = reader.GetInt32(5),
                                IsOnboard = reader.GetString(6) != "Completed",
                                IsCompleted = reader.GetString(6) == "Completed"
                            });
                        }
                    }
                }
            }
            return passengers;
        }

        private async Task<List<RideRequest>> GetPendingRequests(int bookingId)
        {
            var requests = new List<RideRequest>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
                    SELECT rq.RequestId, b.BookingId, u.Name, b.PickupLocation, b.DropLocation, 
                           b.SeatsBooked, rq.RequestedAt
                    FROM RideRequests rq
                    INNER JOIN Bookings b ON rq.BookingId = b.BookingId
                    INNER JOIN Users u ON b.CustomerId = u.UserId
                    WHERE rq.RequestStatus = 'Pending'
                    AND b.RideId = (SELECT RideId FROM Bookings WHERE BookingId = @BookingId)";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            requests.Add(new RideRequest
                            {
                                RequestId = reader.GetInt32(0),
                                BookingId = reader.GetInt32(1),
                                CustomerName = reader.GetString(2),
                                PickupLocation = reader.GetString(3),
                                DropLocation = reader.GetString(4),
                                SeatsRequested = reader.GetInt32(5),
                                RequestedAt = reader.GetDateTime(6)
                            });
                        }
                    }
                }
            }
            return requests;
        }
    }
}