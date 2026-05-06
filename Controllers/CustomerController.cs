using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using RideSharingApp.Models;
using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using RideSharingApp.Hubs;
//hi

namespace RideSharingApp.Controllers
{

    [Authorize(Roles = "Customer")]
    public class CustomerController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;
        private readonly IHubContext<RideHub> _hubContext;

        public CustomerController(IConfiguration configuration, IHubContext<RideHub> hubContext)
        {
            _configuration = configuration;
            _connectionString = _configuration.GetConnectionString("DefaultConnection");
            _hubContext = hubContext;
        }
        public async Task<IActionResult> Dashboard()
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var model = new CustomerDashboardViewModel
            {
                UpcomingRides = await GetUpcomingRides(userId),
                RideHistory = await GetRideHistory(userId),
                RecentReviews = await GetRecentReviews(),
                Notifications = await GetNotifications(userId)
            };
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> SearchRides(string source, string destination, DateTime? date)
        {
            var rides = new List<AvailableRideViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string query = @"
                    SELECT r.RideId, 
                           ISNULL(r.Source, '') as Source, 
                           ISNULL(r.Destination, '') as Destination, 
                           r.DepartureTime, 
                           r.Price, 
                           r.AvailableSeats, 
                           ISNULL(u.Name, 'Unknown Driver') as DriverName, 
                           ISNULL(u.Phone, '') as DriverPhone,
                           ISNULL(v.CarModel, 'Not Specified') as CarModel, 
                           ISNULL(v.CarNumber, 'Not Specified') as CarNumber
                    FROM Rides r
                    INNER JOIN Users u ON r.DriverId = u.UserId
                    LEFT JOIN Vehicles v ON u.UserId = v.DriverId
                    WHERE r.Status = 'Scheduled' 
                    AND CAST(r.DepartureTime AS DATE) >= CAST(GETDATE() AS DATE)
                    AND r.AvailableSeats > 0";

                if (!string.IsNullOrEmpty(source))
                    query += " AND r.Source LIKE @Source";
                if (!string.IsNullOrEmpty(destination))
                    query += " AND r.Destination LIKE @Destination";
                if (date.HasValue)
                    query += " AND CAST(r.DepartureTime AS DATE) = @Date";

                query += " ORDER BY r.DepartureTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    if (!string.IsNullOrEmpty(source))
                        cmd.Parameters.AddWithValue("@Source", $"%{source}%");
                    if (!string.IsNullOrEmpty(destination))
                        cmd.Parameters.AddWithValue("@Destination", $"%{destination}%");
                    if (date.HasValue)
                        cmd.Parameters.AddWithValue("@Date", date.Value.Date);

                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            rides.Add(new AvailableRideViewModel
                            {
                                RideId = reader.GetInt32(0),
                                Source = reader.GetString(1),
                                Destination = reader.GetString(2),
                                DepartureTime = reader.GetDateTime(3),
                                Price = reader.GetDecimal(4),
                                AvailableSeats = reader.GetInt32(5),
                                DriverName = reader.GetString(6),
                                DriverPhone = reader.IsDBNull(7) ? "" : reader.GetString(7),
                                CarModel = reader.IsDBNull(8) ? "" : reader.GetString(8),
                                CarNumber = reader.IsDBNull(9) ? "" : reader.GetString(9)
                            });
                        }
                    }
                }
            }

            return Json(rides);
        }

        [HttpPost]
        public async Task<IActionResult> BookRide([FromBody] BookingRequest model)
        {
            if (model == null || model.RideId <= 0 || model.Seats <= 0)
            {
                return Json(new { success = false, message = "Invalid booking information" });
            }

            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    int driverId = 0;
                    int availableSeats = 0;
                    decimal pricePerSeat = 0;
                    string source = "", destination = "", driverName = "", driverPhone = "";

                    try
                    {
                        string rideQuery = @"SELECT r.DriverId, r.AvailableSeats, r.Price, 
                                           ISNULL(r.Source, '') as Source, ISNULL(r.Destination, '') as Destination, 
                                           ISNULL(u.Name, '') as DriverName, ISNULL(u.Phone, '') as DriverPhone
                                    FROM Rides r
                                    INNER JOIN Users u ON r.DriverId = u.UserId
                                    WHERE r.RideId = @RideId AND r.Status = 'Scheduled' AND r.DepartureTime > GETDATE()";

                        using (SqlCommand rideCmd = new SqlCommand(rideQuery, conn, transaction))
                        {
                            rideCmd.Parameters.AddWithValue("@RideId", model.RideId);
                            using (var reader = await rideCmd.ExecuteReaderAsync())
                            {
                                if (await reader.ReadAsync())
                                {
                                    driverId = reader.GetInt32(0);
                                    availableSeats = reader.GetInt32(1);
                                    pricePerSeat = reader.GetDecimal(2);
                                    source = reader.GetString(3);
                                    destination = reader.GetString(4);
                                    driverName = reader.GetString(5);
                                    driverPhone = reader.GetString(6);
                                }
                                else
                                {
                                    return Json(new { success = false, message = "Ride not available" });
                                }
                            }
                        }

                        if (availableSeats < model.Seats)
                        {
                            return Json(new { success = false, message = $"Only {availableSeats} seats available" });
                        }

                        decimal fare = model.Seats * pricePerSeat;

                        string bookingQuery = @"INSERT INTO Bookings (RideId, CustomerId, SeatsBooked, PickupLocation, 
                                        DropLocation, Fare, BookingStatus) 
                                        VALUES (@RideId, @CustomerId, @Seats, @Pickup, @Drop, @Fare, 'Confirmed');
                                        SELECT SCOPE_IDENTITY();";

                        int bookingId;
                        using (SqlCommand bookingCmd = new SqlCommand(bookingQuery, conn, transaction))
                        {
                            bookingCmd.Parameters.AddWithValue("@RideId", model.RideId);
                            bookingCmd.Parameters.AddWithValue("@CustomerId", customerId);
                            bookingCmd.Parameters.AddWithValue("@Seats", model.Seats);
                            bookingCmd.Parameters.AddWithValue("@Pickup", model.PickupLocation);
                            bookingCmd.Parameters.AddWithValue("@Drop", model.DropLocation);
                            bookingCmd.Parameters.AddWithValue("@Fare", fare);
                            bookingId = Convert.ToInt32(await bookingCmd.ExecuteScalarAsync());
                        }

                        string updateQuery = "UPDATE Rides SET AvailableSeats = AvailableSeats - @Seats WHERE RideId = @RideId";
                        using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn, transaction))
                        {
                            updateCmd.Parameters.AddWithValue("@Seats", model.Seats);
                            updateCmd.Parameters.AddWithValue("@RideId", model.RideId);
                            await updateCmd.ExecuteNonQueryAsync();
                        }

                        transaction.Commit();

                        await CreateNotification(customerId, "Booking Confirmed",
                            $"Your ride has been booked! Driver: {driverName}", "Booking");

                        await CreateNotification(driverId, "New Booking Alert!",
                            $"Your car has been booked! {model.Seats} seat(s) from {model.PickupLocation} to {model.DropLocation}.", "Booking");

                        return Json(new { success = true, message = "Ride booked successfully!", bookingId });
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        return Json(new { success = false, message = $"Booking failed: {ex.Message}" });
                    }
                }
            }
        }
        [HttpPost]
        public async Task<IActionResult> CancelRide([FromBody] CancelRideViewModel model)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        string getQuery = @"SELECT b.RideId, b.SeatsBooked, r.DriverId, r.DepartureTime
                                           FROM Bookings b
                                           INNER JOIN Rides r ON b.RideId = r.RideId
                                           WHERE b.BookingId = @BookingId AND b.CustomerId = @CustomerId 
                                           AND b.BookingStatus = 'Confirmed'";

                        int rideId = 0, seatsBooked = 0, driverId = 0;
                        DateTime departureTime = DateTime.Now;

                        using (SqlCommand getCmd = new SqlCommand(getQuery, conn, transaction))
                        {
                            getCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            getCmd.Parameters.AddWithValue("@CustomerId", customerId);
                            using (var reader = await getCmd.ExecuteReaderAsync())
                            {
                                if (await reader.ReadAsync())
                                {
                                    rideId = reader.GetInt32(0);
                                    seatsBooked = reader.GetInt32(1);
                                    driverId = reader.GetInt32(2);
                                    departureTime = reader.GetDateTime(3);

                                    if (departureTime < DateTime.Now.AddHours(1))
                                    {
                                        return Json(new { success = false, message = "Cannot cancel ride less than 1 hour before departure" });
                                    }
                                }
                                else
                                {
                                    return Json(new { success = false, message = "Booking not found" });
                                }
                            }
                        }

                        string updateQuery = @"UPDATE Bookings SET BookingStatus = 'Cancelled', 
                                              CancellationReason = @Reason, CancelledAt = @CancelledAt 
                                              WHERE BookingId = @BookingId";

                        using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn, transaction))
                        {
                            updateCmd.Parameters.AddWithValue("@Reason", model.CancellationReason ?? "Cancelled by customer");
                            updateCmd.Parameters.AddWithValue("@CancelledAt", DateTime.Now);
                            updateCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            await updateCmd.ExecuteNonQueryAsync();
                        }

                        string returnSeatsQuery = "UPDATE Rides SET AvailableSeats = AvailableSeats + @Seats WHERE RideId = @RideId";
                        using (SqlCommand returnCmd = new SqlCommand(returnSeatsQuery, conn, transaction))
                        {
                            returnCmd.Parameters.AddWithValue("@Seats", seatsBooked);
                            returnCmd.Parameters.AddWithValue("@RideId", rideId);
                            await returnCmd.ExecuteNonQueryAsync();
                        }

                        transaction.Commit();

                        await CreateNotification(driverId, "Ride Cancelled",
                            $"Customer cancelled the ride. Reason: {model.CancellationReason}", "Cancellation");

                        return Json(new { success = true, message = "Ride cancelled successfully" });
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        return Json(new { success = false, message = ex.Message });
                    }
                }
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetRideStatus(int bookingId)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT ISNULL(b.BookingStatus, '') as BookingStatus, 
                                ISNULL(u.Name, '') as DriverName, ISNULL(u.Phone, '') as DriverPhone,
                                ISNULL(b.PickupLocation, '') as PickupLocation, ISNULL(b.DropLocation, '') as DropLocation, 
                                r.DepartureTime, ISNULL(b.Fare, 0) as Fare
                         FROM Bookings b
                         INNER JOIN Rides r ON b.RideId = r.RideId
                         INNER JOIN Users u ON r.DriverId = u.UserId
                         WHERE b.BookingId = @BookingId AND b.CustomerId = @CustomerId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return Json(new
                            {
                                success = true,
                                status = reader.IsDBNull(0) ? "" : reader.GetString(0),
                                driverName = reader.IsDBNull(1) ? "" : reader.GetString(1),
                                driverPhone = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                pickup = reader.IsDBNull(3) ? "" : reader.GetString(3),
                                drop = reader.IsDBNull(4) ? "" : reader.GetString(4),
                                departureTime = reader.GetDateTime(5),
                                fare = reader.GetDecimal(6)
                            });
                        }
                    }
                }
            }
            return Json(new { success = false, message = "Booking not found" });
        }
        [HttpPost]
        public async Task<IActionResult> ConfirmPickup([FromBody] PickupConfirmationViewModel model)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string verifyQuery = @"SELECT b.BookingId, r.DriverId
                                      FROM Bookings b
                                      INNER JOIN Rides r ON b.RideId = r.RideId
                                      WHERE b.BookingId = @BookingId AND b.CustomerId = @CustomerId 
                                      AND b.OtpCode = @OtpCode AND b.BookingStatus = 'Confirmed'";

                int driverId = 0;
                using (SqlCommand verifyCmd = new SqlCommand(verifyQuery, conn))
                {
                    verifyCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                    verifyCmd.Parameters.AddWithValue("@CustomerId", customerId);
                    verifyCmd.Parameters.AddWithValue("@OtpCode", model.OtpCode);

                    using (var reader = await verifyCmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            driverId = reader.GetInt32(1);
                        }
                        else
                        {
                            return Json(new { success = false, message = "Invalid OTP or booking not found" });
                        }
                    }
                }

                string updateQuery = "UPDATE Bookings SET BookingStatus = 'PickedUp', PickupTime = @PickupTime WHERE BookingId = @BookingId";
                using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn))
                {
                    updateCmd.Parameters.AddWithValue("@PickupTime", DateTime.Now);
                    updateCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                    await updateCmd.ExecuteNonQueryAsync();
                }

                await CreateNotification(driverId, "Pickup Confirmed",
                    "Customer has confirmed pickup. Start the ride.", "Pickup");

                return Json(new { success = true, message = "Pickup confirmed! Ride started." });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetNotifications()
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var notifications = new List<NotificationViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT NotificationId, ISNULL(Title, '') as Title, ISNULL(Message, '') as Message, 
                                        ISNULL(Type, '') as Type, CreatedAt, IsRead
                                FROM Notifications
                                WHERE UserId = @UserId
                                ORDER BY CreatedAt DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            notifications.Add(new NotificationViewModel
                            {
                                NotificationId = reader.GetInt32(0),
                                Title = reader.IsDBNull(1) ? "" : reader.GetString(1),
                                Message = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                Type = reader.IsDBNull(3) ? "" : reader.GetString(3),
                                CreatedAt = reader.GetDateTime(4),
                                IsRead = reader.GetBoolean(5)
                            });
                        }
                    }
                }
            }
            return Json(notifications);
        }

        [HttpPost]
        public async Task<IActionResult> MarkNotificationRead(int notificationId)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Notifications SET IsRead = 1 WHERE NotificationId = @NotificationId AND UserId = @UserId";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@NotificationId", notificationId);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            return Json(new { success = true });
        }

        private async Task CreateNotification(int userId, string title, string message, string type)
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    bool hasTypeColumn = false;
                    string checkColumnQuery = @"SELECT COUNT(*) FROM sys.columns 
                                               WHERE object_id = OBJECT_ID('Notifications') AND name = 'Type'";
                    using (SqlCommand checkCmd = new SqlCommand(checkColumnQuery, conn))
                    {
                        int count = (int)await checkCmd.ExecuteScalarAsync();
                        hasTypeColumn = count > 0;
                    }

                    string query;
                    if (hasTypeColumn)
                    {
                        query = @"INSERT INTO Notifications (UserId, Title, Message, Type, CreatedAt) 
                                VALUES (@UserId, @Title, @Message, @Type, @CreatedAt)";
                    }
                    else
                    {
                        query = @"INSERT INTO Notifications (UserId, Title, Message, CreatedAt) 
                                VALUES (@UserId, @Title, @Message, @CreatedAt)";
                    }

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@UserId", userId);
                        cmd.Parameters.AddWithValue("@Title", title);
                        cmd.Parameters.AddWithValue("@Message", message);
                        cmd.Parameters.AddWithValue("@CreatedAt", DateTime.Now);

                        if (hasTypeColumn)
                        {
                            cmd.Parameters.AddWithValue("@Type", type ?? "General");
                        }

                        await cmd.ExecuteNonQueryAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to send notification to user {userId}: {ex.Message}");
            }
        }

        private async Task<List<NotificationViewModel>> GetNotifications(int userId)
        {
            var notifications = new List<NotificationViewModel>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                bool hasTypeColumn = false;
                string checkColumnQuery = @"SELECT COUNT(*) FROM sys.columns 
                                           WHERE object_id = OBJECT_ID('Notifications') AND name = 'Type'";
                using (SqlCommand checkCmd = new SqlCommand(checkColumnQuery, conn))
                {
                    int count = (int)await checkCmd.ExecuteScalarAsync();
                    hasTypeColumn = count > 0;
                }

                string query;
                if (hasTypeColumn)
                {
                    query = @"SELECT TOP 10 NotificationId, ISNULL(Title, '') as Title, ISNULL(Message, '') as Message, 
                                    ISNULL(Type, '') as Type, CreatedAt, IsRead
                            FROM Notifications
                            WHERE UserId = @UserId
                            ORDER BY CreatedAt DESC";
                }
                else
                {
                    query = @"SELECT TOP 10 NotificationId, ISNULL(Title, '') as Title, ISNULL(Message, '') as Message, 
                                    CreatedAt, IsRead
                            FROM Notifications
                            WHERE UserId = @UserId
                            ORDER BY CreatedAt DESC";
                }

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            var notification = new NotificationViewModel
                            {
                                NotificationId = reader.GetInt32(0),
                                Title = reader.IsDBNull(1) ? "" : reader.GetString(1),
                                Message = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                CreatedAt = reader.GetDateTime(hasTypeColumn ? 4 : 3),
                                IsRead = reader.GetBoolean(hasTypeColumn ? 5 : 4)
                            };

                            if (hasTypeColumn)
                            {
                                notification.Type = reader.IsDBNull(3) ? "" : reader.GetString(3);
                            }
                            else
                            {
                                notification.Type = "General";
                            }

                            notifications.Add(notification);
                        }
                    }
                }
            }
            return notifications;
        }
        private async Task<List<RideHistoryViewModel>> GetRideHistory(int userId)
        {
            var history = new List<RideHistoryViewModel>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
            SELECT b.BookingId, 
                   ISNULL(r.Source, '') as Source, 
                   ISNULL(r.Destination, '') as Destination, 
                   ISNULL(b.Fare, 0) as Fare, 
                   b.BookingTime as CompletedAt, 
                   ISNULL(u.Name, '') as DriverName,
                   ISNULL(b.PaymentMethod, 'Cash') as PaymentMethod,
                   b.SeatsBooked
            FROM Bookings b
            INNER JOIN Rides r ON b.RideId = r.RideId
            INNER JOIN Users u ON r.DriverId = u.UserId
            WHERE b.CustomerId = @UserId AND b.IsPaid = 1 AND b.BookingStatus = 'Completed'
            ORDER BY b.BookingTime DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            history.Add(new RideHistoryViewModel
                            {
                                BookingId = reader.GetInt32(0),
                                Source = reader.IsDBNull(1) ? "" : reader.GetString(1),
                                Destination = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                Fare = reader.GetDecimal(3),
                                CompletedAt = reader.GetDateTime(4),
                                DriverName = reader.IsDBNull(5) ? "" : reader.GetString(5),
                                PaymentMethod = reader.IsDBNull(6) ? "Cash" : reader.GetString(6),
                                SeatsBooked = reader.GetInt32(7)
                            });
                        }
                    }
                }
            }
            return history;
        }
        private async Task<List<UpcomingRideViewModel>> GetUpcomingRides(int userId)
        {
            var rides = new List<UpcomingRideViewModel>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT b.BookingId, ISNULL(r.Source, '') as Source, ISNULL(r.Destination, '') as Destination, 
                                        r.DepartureTime, b.SeatsBooked, ISNULL(b.Fare, 0) as Fare, 
                                        ISNULL(u.Name, '') as DriverName, ISNULL(b.BookingStatus, '') as BookingStatus
                                 FROM Bookings b
                                 INNER JOIN Rides r ON b.RideId = r.RideId
                                 INNER JOIN Users u ON r.DriverId = u.UserId
                                 WHERE b.CustomerId = @UserId AND b.BookingStatus IN ('Confirmed', 'PickedUp')
                                 AND r.DepartureTime > DATEADD(hour, -1, GETDATE())
                                 ORDER BY r.DepartureTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            rides.Add(new UpcomingRideViewModel
                            {
                                BookingId = reader.GetInt32(0),
                                Source = reader.IsDBNull(1) ? "" : reader.GetString(1),
                                Destination = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                DepartureTime = reader.GetDateTime(3),
                                SeatsBooked = reader.GetInt32(4),
                                Fare = reader.GetDecimal(5),
                                DriverName = reader.IsDBNull(6) ? "" : reader.GetString(6),
                                Status = reader.IsDBNull(7) ? "" : reader.GetString(7)
                            });
                        }
                    }
                }
            }
            return rides;
        }

        private async Task<List<ReviewViewModel>> GetRecentReviews()
        {
            var reviews = new List<ReviewViewModel>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT TOP 10 r.ReviewId, r.Rating, ISNULL(r.Comment, '') as Comment, 
                                        ISNULL(u.Name, '') as DriverName, r.CreatedAt, ISNULL(r.ReplyComment, '') as ReplyComment
                                 FROM Reviews r
                                 INNER JOIN Users u ON r.DriverId = u.UserId
                                 ORDER BY r.CreatedAt DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            reviews.Add(new ReviewViewModel
                            {
                                ReviewId = reader.GetInt32(0),
                                Rating = reader.GetInt32(1),
                                Comment = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                DriverName = reader.IsDBNull(3) ? "" : reader.GetString(3),
                                CreatedAt = reader.GetDateTime(4),
                                ReplyComment = reader.IsDBNull(5) ? null : reader.GetString(5)
                            });
                        }
                    }
                }
            }
            return reviews;
        }

        [HttpGet]
        public IActionResult GetFamousRoutes()
        {
            var routes = new List<FamousRouteViewModel>
            {
                new FamousRouteViewModel { Id = 1, RouteName = "Saddar → Bahria Town Phase 8", StartLocation = "Saddar Rawalpindi", EndLocation = "Bahria Town Phase 8", DistanceKm = 22, EstimatedTimeMinutes = 45, EstimatedPrice = 350, RouteImage = "saddar_bahria", PopularityScore = 98 },
                new FamousRouteViewModel { Id = 2, RouteName = "Commercial Market → Askari 14", StartLocation = "Commercial Market", EndLocation = "Askari 14", DistanceKm = 18, EstimatedTimeMinutes = 35, EstimatedPrice = 280, RouteImage = "commercial_askari", PopularityScore = 92 },
                new FamousRouteViewModel { Id = 3, RouteName = "RA Bazar → Gulraiz Colony", StartLocation = "RA Bazar", EndLocation = "Gulraiz Colony", DistanceKm = 8, EstimatedTimeMinutes = 20, EstimatedPrice = 150, RouteImage = "ra_gulraiz", PopularityScore = 85 },
                new FamousRouteViewModel { Id = 4, RouteName = "Sixth Road → DHA Phase 1", StartLocation = "Sixth Road", EndLocation = "DHA Phase 1", DistanceKm = 15, EstimatedTimeMinutes = 30, EstimatedPrice = 240, RouteImage = "sixth_dha", PopularityScore = 88 },
                new FamousRouteViewModel { Id = 5, RouteName = "Raja Bazar → Satellite Town", StartLocation = "Raja Bazar", EndLocation = "Satellite Town", DistanceKm = 5, EstimatedTimeMinutes = 15, EstimatedPrice = 100, RouteImage = "raja_satellite", PopularityScore = 90 },
                new FamousRouteViewModel { Id = 6, RouteName = "Tench Bhatta → Westridge", StartLocation = "Tench Bhatta", EndLocation = "Westridge", DistanceKm = 7, EstimatedTimeMinutes = 18, EstimatedPrice = 120, RouteImage = "tench_westridge", PopularityScore = 75 },
                new FamousRouteViewModel { Id = 7, RouteName = "Pir Wadhai → Faizabad", StartLocation = "Pir Wadhai", EndLocation = "Faizabad", DistanceKm = 10, EstimatedTimeMinutes = 25, EstimatedPrice = 180, RouteImage = "pir_faizabad", PopularityScore = 82 },
                new FamousRouteViewModel { Id = 8, RouteName = "Chaklala Scheme 3 → Islamabad Airport", StartLocation = "Chaklala Scheme 3", EndLocation = "Islamabad Airport", DistanceKm = 12, EstimatedTimeMinutes = 28, EstimatedPrice = 200, RouteImage = "chaklala_airport", PopularityScore = 95 },
                new FamousRouteViewModel { Id = 9, RouteName = "New Town → Rawal Dam", StartLocation = "New Town", EndLocation = "Rawal Dam Chowk", DistanceKm = 9, EstimatedTimeMinutes = 22, EstimatedPrice = 160, RouteImage = "newtown_rawal", PopularityScore = 78 },
                new FamousRouteViewModel { Id = 10, RouteName = "Khanna Pul → G-13 Islamabad", StartLocation = "Khanna Pul", EndLocation = "G-13 Islamabad", DistanceKm = 20, EstimatedTimeMinutes = 40, EstimatedPrice = 320, RouteImage = "khanna_g13", PopularityScore = 86 }
            };
            return Json(routes);
        }

        [HttpPost]
        public IActionResult SelectRoute([FromBody] FamousRouteViewModel selectedRoute)
        {
            if (selectedRoute != null)
            {
                TempData["SelectedStart"] = selectedRoute.StartLocation;
                TempData["SelectedEnd"] = selectedRoute.EndLocation;
                TempData["SelectedDistance"] = selectedRoute.DistanceKm;
                TempData["SelectedTime"] = selectedRoute.EstimatedTimeMinutes;
                TempData["EstimatedPrice"] = selectedRoute.EstimatedPrice;

                return Json(new
                {
                    success = true,
                    message = "Route selected!",
                    start = selectedRoute.StartLocation,
                    end = selectedRoute.EndLocation,
                    distance = selectedRoute.DistanceKm,
                    time = selectedRoute.EstimatedTimeMinutes,
                    price = selectedRoute.EstimatedPrice
                });
            }
            return Json(new { success = false, message = "Invalid route selection" });
        }
        [HttpGet]
        public async Task<IActionResult> GetUpcomingBookings()
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var rides = new List<UpcomingRideViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT b.BookingId, ISNULL(r.Source, '') as Source, ISNULL(r.Destination, '') as Destination, 
                                r.DepartureTime, b.SeatsBooked, ISNULL(b.Fare, 0) as Fare, 
                                ISNULL(u.Name, '') as DriverName, ISNULL(b.BookingStatus, '') as BookingStatus
                         FROM Bookings b
                         INNER JOIN Rides r ON b.RideId = r.RideId
                         INNER JOIN Users u ON r.DriverId = u.UserId
                         WHERE b.CustomerId = @CustomerId AND b.BookingStatus IN ('Confirmed', 'PickedUp')
                         AND r.DepartureTime > DATEADD(hour, -1, GETDATE())
                         ORDER BY r.DepartureTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            rides.Add(new UpcomingRideViewModel
                            {
                                BookingId = reader.GetInt32(0),
                                Source = reader.GetString(1),
                                Destination = reader.GetString(2),
                                DepartureTime = reader.GetDateTime(3),
                                SeatsBooked = reader.GetInt32(4),
                                Fare = reader.GetDecimal(5),
                                DriverName = reader.GetString(6),
                                Status = reader.GetString(7)
                            });
                        }
                    }
                }
            }
            return Json(rides);
        }
        [HttpPost]
        public async Task<IActionResult> ConfirmCustomerPayment([FromBody] PaymentConfirmationViewModel model)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                // Verify booking belongs to customer
                string verifyQuery = @"
            SELECT r.DriverId FROM Bookings b
            INNER JOIN Rides r ON b.RideId = r.RideId
            WHERE b.BookingId = @BookingId AND b.CustomerId = @CustomerId";

                int driverId = 0;
                using (SqlCommand verifyCmd = new SqlCommand(verifyQuery, conn))
                {
                    verifyCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                    verifyCmd.Parameters.AddWithValue("@CustomerId", customerId);
                    driverId = (int)await verifyCmd.ExecuteScalarAsync();
                }

                // Create notification for driver
                await CreateNotification(driverId, "Payment Request",
                    $"Customer has requested payment confirmation for ride #{model.BookingId} via {model.PaymentMethod}", "Payment");

                // Store payment method temporarily
                string updateQuery = "UPDATE Bookings SET PaymentMethod = @PaymentMethod WHERE BookingId = @BookingId";
                using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn))
                {
                    updateCmd.Parameters.AddWithValue("@PaymentMethod", model.PaymentMethod);
                    updateCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                    await updateCmd.ExecuteNonQueryAsync();
                }

                return Json(new { success = true, message = "Payment request sent to driver" });
            }
        }
        [HttpPost]
        public async Task<IActionResult> SubmitPayment([FromBody] PaymentRequest request)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                // Get driver ID
                string getDriverQuery = @"
            SELECT r.DriverId FROM Bookings b
            INNER JOIN Rides r ON b.RideId = r.RideId
            WHERE b.BookingId = @BookingId AND b.CustomerId = @CustomerId";

                int driverId = 0;
                using (SqlCommand getCmd = new SqlCommand(getDriverQuery, conn))
                {
                    getCmd.Parameters.AddWithValue("@BookingId", request.BookingId);
                    getCmd.Parameters.AddWithValue("@CustomerId", customerId);
                    driverId = (int)await getCmd.ExecuteScalarAsync();
                }

                // Update payment method
                string updateQuery = "UPDATE Bookings SET PaymentMethod = @PaymentMethod WHERE BookingId = @BookingId";
                using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn))
                {
                    updateCmd.Parameters.AddWithValue("@PaymentMethod", request.PaymentMethod);
                    updateCmd.Parameters.AddWithValue("@BookingId", request.BookingId);
                    await updateCmd.ExecuteNonQueryAsync();
                }

                // Notify driver
                await CreateNotification(driverId, "Payment Request",
                    $"Customer has requested payment confirmation for ride #{request.BookingId}. Amount: Rs. {request.Fare}", "Payment");

                return Json(new { success = true, message = "Payment request sent to driver" });
            }
        }

        public class PaymentRequest
        {
            public int BookingId { get; set; }
            public string PaymentMethod { get; set; }
            public decimal Fare { get; set; }
        }
        [HttpPost]
        public async Task<IActionResult> SendPaymentNotification([FromBody] PaymentNotificationRequest request)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var customerName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Customer";

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                // Get driver ID and check booking exists
                string getDriverQuery = @"
            SELECT r.DriverId, b.BookingStatus, b.Fare
            FROM Bookings b
            INNER JOIN Rides r ON b.RideId = r.RideId
            WHERE b.BookingId = @BookingId AND b.CustomerId = @CustomerId";

                int driverId = 0;
                string bookingStatus = "";
                decimal fare = 0;

                using (SqlCommand getCmd = new SqlCommand(getDriverQuery, conn))
                {
                    getCmd.Parameters.AddWithValue("@BookingId", request.BookingId);
                    getCmd.Parameters.AddWithValue("@CustomerId", customerId);
                    using (var reader = await getCmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            driverId = reader.GetInt32(0);
                            bookingStatus = reader.GetString(1);
                            fare = reader.GetDecimal(2);
                        }
                        else
                        {
                            return Json(new { success = false, message = "Booking not found" });
                        }
                    }
                }

                if (bookingStatus != "Confirmed")
                {
                    return Json(new { success = false, message = "Ride is not in confirmed state" });
                }

                // Update booking - set payment method and notification flag
                string updateQuery = @"UPDATE Bookings 
                              SET PaymentMethod = @PaymentMethod, 
                                  PaymentStatus = 'PaymentPending',
                                  PaymentNotificationSent = 1
                              WHERE BookingId = @BookingId";

                using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn))
                {
                    updateCmd.Parameters.AddWithValue("@PaymentMethod", request.PaymentMethod);
                    updateCmd.Parameters.AddWithValue("@BookingId", request.BookingId);
                    await updateCmd.ExecuteNonQueryAsync();
                }

                // Send real-time notification to driver via SignalR
                try
                {
                    await _hubContext.Clients.User(driverId.ToString())
                        .SendAsync("ReceivePaymentNotification", request.BookingId, customerName, fare, request.PaymentMethod);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"SignalR error: {ex.Message}");
                    await CreateNotification(driverId, "Payment Request",
                        $"{customerName} has requested payment confirmation for ride #{request.BookingId}. Amount: Rs. {fare} via {request.PaymentMethod}", "Payment");
                }

                await CreateNotification(driverId, "Payment Request",
                    $"{customerName} has requested payment confirmation for ride #{request.BookingId}. Amount: Rs. {fare} via {request.PaymentMethod}", "Payment");

                return Json(new { success = true, message = "Payment notification sent to driver" });
            }
        }
        [HttpGet]
        public async Task<IActionResult> GetCustomerReceipts()
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var receipts = new List<object>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
            SELECT r.ReceiptNumber, r.Source, r.Destination, r.RideDate, r.SeatsBooked, 
                   r.Fare, r.PaymentMethod, r.PaymentDate, u.Name as DriverName
            FROM Receipts r
            INNER JOIN Users u ON r.DriverId = u.UserId
            WHERE r.CustomerId = @CustomerId
            ORDER BY r.PaymentDate DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            receipts.Add(new
                            {
                                receiptNumber = reader.GetString(0),
                                source = reader.GetString(1),
                                destination = reader.GetString(2),
                                rideDate = reader.GetDateTime(3),
                                seatsBooked = reader.GetInt32(4),
                                fare = reader.GetDecimal(5),
                                paymentMethod = reader.GetString(6),
                                paymentDate = reader.GetDateTime(7),
                                driverName = reader.GetString(8)
                            });
                        }
                    }
                }
            }
            return Json(receipts);
        }

        public class PaymentNotificationRequest
        {
            public int BookingId { get; set; }
            public string PaymentMethod { get; set; }
            public decimal Fare { get; set; }
        }
        [HttpGet]
        public async Task<IActionResult> GetReceipt(int bookingId)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
            SELECT r.ReceiptNumber, r.Source, r.Destination, r.RideDate, r.SeatsBooked, 
                   r.Fare, r.PaymentMethod, r.PaymentDate, 
                   u.Name as DriverName, v.CarModel, v.CarNumber, v.CarColor
            FROM Receipts r
            INNER JOIN Users u ON r.DriverId = u.UserId
            LEFT JOIN Vehicles v ON u.UserId = v.DriverId
            WHERE r.BookingId = @BookingId AND r.CustomerId = @CustomerId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return Json(new
                            {
                                success = true,
                                receiptNumber = reader.GetString(0),
                                source = reader.GetString(1),
                                destination = reader.GetString(2),
                                rideDate = reader.GetDateTime(3),
                                seatsBooked = reader.GetInt32(4),
                                fare = reader.GetDecimal(5),
                                paymentMethod = reader.GetString(6),
                                paymentDate = reader.GetDateTime(7),
                                driverName = reader.GetString(8),
                                carModel = reader.IsDBNull(9) ? "" : reader.GetString(9),
                                carNumber = reader.IsDBNull(10) ? "" : reader.GetString(10),
                                carColor = reader.IsDBNull(11) ? "" : reader.GetString(11)
                            });
                        }
                    }
                }
            }
            return Json(new { success = false, message = "Receipt not found" });
        }
        [HttpGet]
        public async Task<IActionResult> GetReceiptByBooking(int bookingId)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
            SELECT r.ReceiptNumber, r.Source, r.Destination, r.RideDate, r.SeatsBooked, 
                   r.Fare, r.PaymentMethod, r.PaymentDate, 
                   u.Name as DriverName, u.Phone as DriverPhone,
                   v.CarModel, v.CarNumber, v.CarColor,
                   r.ReceiptId
            FROM Receipts r
            INNER JOIN Users u ON r.DriverId = u.UserId
            INNER JOIN Vehicles v ON r.DriverId = v.DriverId
            WHERE r.BookingId = @BookingId AND r.CustomerId = @CustomerId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return Json(new
                            {
                                success = true,
                                receiptNumber = reader.GetString(0),
                                source = reader.GetString(1),
                                destination = reader.GetString(2),
                                rideDate = reader.GetDateTime(3),
                                seatsBooked = reader.GetInt32(4),
                                fare = reader.GetDecimal(5),
                                paymentMethod = reader.GetString(6),
                                paymentDate = reader.GetDateTime(7),
                                driverName = reader.GetString(8),
                                driverPhone = reader.IsDBNull(9) ? "" : reader.GetString(9),
                                carModel = reader.GetString(10),
                                carNumber = reader.GetString(11),
                                carColor = reader.IsDBNull(12) ? "" : reader.GetString(12),
                                receiptId = reader.GetInt32(13),
                                // Use source/destination as fallback for pickup/drop
                                pickupLocation = reader.GetString(1),
                                dropLocation = reader.GetString(2)
                            });
                        }
                    }
                }
            }
            return Json(new { success = false, message = "Receipt not found" });
        }
        [HttpGet]
public async Task<IActionResult> GetPendingPayments()
{
    var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
    var pendingPayments = new List<object>();

    using (SqlConnection conn = new SqlConnection(_connectionString))
    {
        await conn.OpenAsync();
        string query = @"
            SELECT b.BookingId, 
                   ISNULL(b.PaymentMethod, 'Cash') as PaymentMethod, 
                   b.Fare, 
                   u.Name as CustomerName
            FROM Bookings b
            INNER JOIN Rides r ON b.RideId = r.RideId
            INNER JOIN Users u ON b.CustomerId = u.UserId
            WHERE r.DriverId = @DriverId 
              AND b.IsPaid = 0
              AND b.BookingStatus = 'Confirmed'
              AND b.PaymentNotificationSent = 1";  // Only show if payment request was sent

        using (SqlCommand cmd = new SqlCommand(query, conn))
        {
            cmd.Parameters.AddWithValue("@DriverId", driverId);
            using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    pendingPayments.Add(new
                    {
                        bookingId = reader.GetInt32(0),
                        paymentMethod = reader.IsDBNull(1) ? "Cash" : reader.GetString(1),
                        fare = reader.GetDecimal(2),
                        customerName = reader.GetString(3)
                    });
                }
            }
        }
    }
    return Json(new { pendingPayments = pendingPayments });
}
    }
}