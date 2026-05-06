using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RideSharingApp.Hubs;
using RideSharingApp.Models;
using System.Data;
using System.Security.Claims;


namespace RideSharingApp.Controllers
{
    [Authorize(Roles = "Driver")]
    public class DriverController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;
        private readonly IHubContext<RideHub> _hubContext;

        public DriverController(IConfiguration configuration, IHubContext<RideHub> hubContext)
        {
            _configuration = configuration;
            _connectionString = _configuration.GetConnectionString("DefaultConnection");
            _hubContext = hubContext;
        }

        public async Task<IActionResult> Dashboard()
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            var model = new DriverDashboardViewModel
            {
                TodayRides = await GetTodayRides(driverId),
                UpcomingScheduledRides = await GetUpcomingScheduledRides(driverId),
                ActiveBookings = await GetActiveBookingsList(driverId),
                CompletedBookings = await GetCompletedBookingsList(driverId),
                TotalEarnings = await GetTotalEarnings(driverId),
                Vehicle = await GetDriverVehicle(driverId),
                Notifications = await GetNotificationsList(driverId)
            };

            return View(model);
        }
        [HttpGet]
        public IActionResult AddVehicle()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddVehicle(AddVehicleViewModel model)
        {
            if (ModelState.IsValid)
            {
                var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

                using (SqlConnection conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();
                    string query = @"INSERT INTO Vehicles (DriverId, CarModel, CarNumber, CarColor, TotalSeats)
                                    VALUES (@DriverId, @CarModel, @CarNumber, @CarColor, @TotalSeats)";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@DriverId", driverId);
                        cmd.Parameters.AddWithValue("@CarModel", model.CarModel);
                        cmd.Parameters.AddWithValue("@CarNumber", model.CarNumber);
                        cmd.Parameters.AddWithValue("@CarColor", (object)model.CarColor ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@TotalSeats", model.TotalSeats);

                        await cmd.ExecuteNonQueryAsync();
                        TempData["Success"] = "Vehicle added successfully!";
                        return RedirectToAction("Dashboard");
                    }
                }
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ScheduleRide(ScheduleRideViewModel model)
        {
            if (ModelState.IsValid)
            {
                var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

                if (model.Source == model.Destination)
                {
                    ModelState.AddModelError("Destination", "Pickup and destination cannot be the same");
                    return View(model);
                }

                if (model.DepartureTime <= DateTime.Now)
                {
                    ModelState.AddModelError("DepartureTime", "Departure time must be in the future");
                    return View(model);
                }

                if (model.DepartureTime < DateTime.Now.AddMinutes(30))
                {
                    ModelState.AddModelError("DepartureTime", "Departure time must be at least 30 minutes from now");
                    return View(model);
                }

                if (model.Price <= 0)
                {
                    ModelState.AddModelError("Price", "Price must be greater than 0");
                    return View(model);
                }

                using (SqlConnection conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    string checkVehicle = "SELECT COUNT(*) FROM Vehicles WHERE DriverId = @DriverId AND IsActive = 1";
                    using (SqlCommand checkCmd = new SqlCommand(checkVehicle, conn))
                    {
                        checkCmd.Parameters.AddWithValue("@DriverId", driverId);
                        int vehicleCount = (int)await checkCmd.ExecuteScalarAsync();

                        if (vehicleCount == 0)
                        {
                            TempData["Error"] = "Please add a vehicle before scheduling a ride";
                            return RedirectToAction("AddVehicle");
                        }
                    }

                    string query = @"
                        INSERT INTO Rides (DriverId, Source, Destination, DepartureTime, 
                                        Price, TotalSeats, AvailableSeats, Status, CreatedAt)
                        VALUES (@DriverId, @Source, @Destination, @DepartureTime, 
                                @Price, @TotalSeats, @TotalSeats, 'Scheduled', @CreatedAt);
                        SELECT SCOPE_IDENTITY();";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@DriverId", driverId);
                        cmd.Parameters.AddWithValue("@Source", model.Source);
                        cmd.Parameters.AddWithValue("@Destination", model.Destination);
                        cmd.Parameters.AddWithValue("@DepartureTime", model.DepartureTime);
                        cmd.Parameters.AddWithValue("@Price", model.Price);
                        cmd.Parameters.AddWithValue("@TotalSeats", model.TotalSeats);
                        cmd.Parameters.AddWithValue("@CreatedAt", DateTime.Now);

                        int rideId = Convert.ToInt32(await cmd.ExecuteScalarAsync());

                        if (rideId > 0)
                        {
                            TempData["Success"] = $"Ride scheduled successfully from {model.Source} to {model.Destination}!";
                            return RedirectToAction("Dashboard");
                        }
                        else
                        {
                            TempData["Error"] = "Failed to schedule ride";
                        }
                    }
                }
            }
            return View(model);
        }

        [HttpGet]
        public IActionResult ScheduleRide(string source, string destination, string price)
        {
            ViewBag.PrefillSource = source ?? "";
            ViewBag.PrefillDestination = destination ?? "";
            ViewBag.PrefillPrice = price ?? "";
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> DeleteRide(int rideId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string checkQuery = "SELECT COUNT(*) FROM Bookings WHERE RideId = @RideId AND BookingStatus != 'Cancelled'";
                using (SqlCommand checkCmd = new SqlCommand(checkQuery, conn))
                {
                    checkCmd.Parameters.AddWithValue("@RideId", rideId);
                    int bookingCount = (int)await checkCmd.ExecuteScalarAsync();

                    if (bookingCount > 0)
                    {
                        return Json(new { success = false, message = "Cannot delete ride with active bookings" });
                    }
                }

                string deleteQuery = "DELETE FROM Rides WHERE RideId = @RideId AND DriverId = @DriverId";
                using (SqlCommand deleteCmd = new SqlCommand(deleteQuery, conn))
                {
                    deleteCmd.Parameters.AddWithValue("@RideId", rideId);
                    deleteCmd.Parameters.AddWithValue("@DriverId", driverId);
                    int rowsAffected = await deleteCmd.ExecuteNonQueryAsync();

                    if (rowsAffected > 0)
                    {
                        return Json(new { success = true, message = "Ride deleted successfully" });
                    }
                }
            }
            return Json(new { success = false, message = "Failed to delete ride" });
        }

        [HttpGet]
        public async Task<IActionResult> RideBookings(int rideId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var bookings = new List<BookingDetailsViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT b.BookingId, ISNULL(u.Name, '') as CustomerName, ISNULL(u.Phone, '') as CustomerPhone,
                                b.SeatsBooked, ISNULL(b.PickupLocation, '') as PickupLocation, 
                                ISNULL(b.DropLocation, '') as DropLocation, b.BookingTime, 
                                ISNULL(b.Fare, 0) as Fare, ISNULL(b.BookingStatus, '') as Status
                         FROM Bookings b
                         INNER JOIN Users u ON b.CustomerId = u.UserId
                         WHERE b.RideId = @RideId
                         ORDER BY b.BookingTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@RideId", rideId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            bookings.Add(new BookingDetailsViewModel
                            {
                                BookingId = reader.GetInt32(0),
                                CustomerName = reader.IsDBNull(1) ? "" : reader.GetString(1),
                                CustomerPhone = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                SeatsBooked = reader.GetInt32(3),
                                PickupLocation = reader.IsDBNull(4) ? "" : reader.GetString(4),
                                DropLocation = reader.IsDBNull(5) ? "" : reader.GetString(5),
                                BookingTime = reader.GetDateTime(6),
                                Fare = reader.GetDecimal(7),
                                Status = reader.IsDBNull(8) ? "" : reader.GetString(8)
                            });
                        }
                    }
                }
            }
            return Json(bookings);
        }

        [HttpPost]
        public async Task<IActionResult> StartRide(int bookingId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string updateQuery = "UPDATE Bookings SET BookingStatus = 'InProgress', StartTime = @StartTime WHERE BookingId = @BookingId";
                using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn))
                {
                    updateCmd.Parameters.AddWithValue("@StartTime", DateTime.Now);
                    updateCmd.Parameters.AddWithValue("@BookingId", bookingId);
                    await updateCmd.ExecuteNonQueryAsync();
                }

                string getCustomerQuery = "SELECT CustomerId FROM Bookings WHERE BookingId = @BookingId";
                int customerId = 0;
                using (SqlCommand getCmd = new SqlCommand(getCustomerQuery, conn))
                {
                    getCmd.Parameters.AddWithValue("@BookingId", bookingId);
                    var result = await getCmd.ExecuteScalarAsync();
                    if (result != null && result != DBNull.Value)
                    {
                        customerId = Convert.ToInt32(result);
                    }
                }

                if (customerId > 0)
                {
                    await CreateNotification(customerId, "Ride Started",
                        "Your driver has started the ride. You're on your way!", "Ride");
                }

                return Json(new { success = true, message = "Ride started successfully" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> CancelBookingByDriver(int bookingId, string reason)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        string getQuery = @"SELECT b.RideId, b.SeatsBooked, b.CustomerId
                                           FROM Bookings b
                                           INNER JOIN Rides r ON b.RideId = r.RideId
                                           WHERE b.BookingId = @BookingId AND r.DriverId = @DriverId";

                        int rideId = 0, seatsBooked = 0, customerId = 0;
                        using (SqlCommand getCmd = new SqlCommand(getQuery, conn, transaction))
                        {
                            getCmd.Parameters.AddWithValue("@BookingId", bookingId);
                            getCmd.Parameters.AddWithValue("@DriverId", driverId);
                            using (var reader = await getCmd.ExecuteReaderAsync())
                            {
                                if (await reader.ReadAsync())
                                {
                                    rideId = reader.GetInt32(0);
                                    seatsBooked = reader.GetInt32(1);
                                    customerId = reader.GetInt32(2);
                                }
                                else
                                {
                                    return Json(new { success = false, message = "Booking not found" });
                                }
                            }
                        }

                        string cancelQuery = @"UPDATE Bookings SET BookingStatus = 'Cancelled', 
                                              CancellationReason = @Reason, CancelledAt = @CancelledAt 
                                              WHERE BookingId = @BookingId";
                        using (SqlCommand cancelCmd = new SqlCommand(cancelQuery, conn, transaction))
                        {
                            cancelCmd.Parameters.AddWithValue("@Reason", reason ?? "Cancelled by driver");
                            cancelCmd.Parameters.AddWithValue("@CancelledAt", DateTime.Now);
                            cancelCmd.Parameters.AddWithValue("@BookingId", bookingId);
                            await cancelCmd.ExecuteNonQueryAsync();
                        }

                        string returnQuery = "UPDATE Rides SET AvailableSeats = AvailableSeats + @Seats WHERE RideId = @RideId";
                        using (SqlCommand returnCmd = new SqlCommand(returnQuery, conn, transaction))
                        {
                            returnCmd.Parameters.AddWithValue("@Seats", seatsBooked);
                            returnCmd.Parameters.AddWithValue("@RideId", rideId);
                            await returnCmd.ExecuteNonQueryAsync();
                        }

                        if (customerId > 0)
                        {
                            await CreateNotification(customerId, "Booking Cancelled",
                                $"Your booking has been cancelled by the driver. Reason: {reason}",
                                "Cancellation");
                        }

                        transaction.Commit();
                        return Json(new { success = true, message = "Booking cancelled successfully" });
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
        public async Task<IActionResult> GetQRCode(int bookingId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string checkQuery = @"
                    SELECT b.BookingId, b.QRCode 
                    FROM Bookings b
                    INNER JOIN Rides r ON b.RideId = r.RideId
                    WHERE b.BookingId = @BookingId AND r.DriverId = @DriverId";

                using (SqlCommand checkCmd = new SqlCommand(checkQuery, conn))
                {
                    checkCmd.Parameters.AddWithValue("@BookingId", bookingId);
                    checkCmd.Parameters.AddWithValue("@DriverId", driverId);

                    using (var reader = await checkCmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            string existingQR = reader.IsDBNull(1) ? null : reader.GetString(1);
                            if (!string.IsNullOrEmpty(existingQR))
                            {
                                return Json(new { success = true, qrData = existingQR });
                            }
                        }
                        else
                        {
                            return Json(new { success = false, message = "Booking not found" });
                        }
                    }
                }

                string qrData = $"RIDE:{bookingId}:{DateTime.Now.Ticks}";

                string updateQuery = "UPDATE Bookings SET QRCode = @QRCode, QRCodeGeneratedAt = GETDATE() WHERE BookingId = @BookingId";
                using (SqlCommand updateCmd = new SqlCommand(updateQuery, conn))
                {
                    updateCmd.Parameters.AddWithValue("@QRCode", qrData);
                    updateCmd.Parameters.AddWithValue("@BookingId", bookingId);
                    await updateCmd.ExecuteNonQueryAsync();
                }

                return Json(new { success = true, qrData = qrData });
            }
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
        [HttpPost]
        public async Task<IActionResult> ConfirmPayment([FromBody] PaymentConfirmationViewModel model)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var driverName = User.FindFirst(ClaimTypes.Name)?.Value ?? "Driver";

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        // Verify booking belongs to driver and get details
                        string verifyQuery = @"
                    SELECT b.CustomerId, b.SeatsBooked, b.Fare, r.Source, r.Destination, 
                           r.DepartureTime, b.RideId, r.DriverId, u.Name as CustomerName, 
                           u.Phone as CustomerPhone, v.CarModel, v.CarNumber, v.CarColor,
                           ISNULL(b.PaymentMethod, 'Cash') as PaymentMethod,
                           b.PickupLocation, b.DropLocation
                    FROM Bookings b
                    INNER JOIN Rides r ON b.RideId = r.RideId
                    INNER JOIN Users u ON b.CustomerId = u.UserId
                    INNER JOIN Vehicles v ON r.DriverId = v.DriverId
                    WHERE b.BookingId = @BookingId AND r.DriverId = @DriverId";

                        int customerId = 0, seatsBooked = 0, rideId = 0;
                        decimal fare = 0;
                        string source = "", destination = "", customerName = "", customerPhone = "";
                        string carModel = "", carNumber = "", carColor = "", paymentMethod = "";
                        string pickupLocation = "", dropLocation = "";
                        DateTime departureTime;

                        using (SqlCommand verifyCmd = new SqlCommand(verifyQuery, conn, transaction))
                        {
                            verifyCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            verifyCmd.Parameters.AddWithValue("@DriverId", driverId);

                            using (var reader = await verifyCmd.ExecuteReaderAsync())
                            {
                                if (await reader.ReadAsync())
                                {
                                    customerId = reader.GetInt32(0);
                                    seatsBooked = reader.GetInt32(1);
                                    fare = reader.GetDecimal(2);
                                    source = reader.GetString(3);
                                    destination = reader.GetString(4);
                                    departureTime = reader.GetDateTime(5);
                                    rideId = reader.GetInt32(6);
                                    customerName = reader.GetString(8);
                                    customerPhone = reader.IsDBNull(9) ? "" : reader.GetString(9);
                                    carModel = reader.GetString(10);
                                    carNumber = reader.GetString(11);
                                    carColor = reader.IsDBNull(12) ? "" : reader.GetString(12);
                                    paymentMethod = reader.GetString(13);
                                    pickupLocation = reader.IsDBNull(14) ? source : reader.GetString(14);
                                    dropLocation = reader.IsDBNull(15) ? destination : reader.GetString(15);
                                }
                                else
                                {
                                    return Json(new { success = false, message = "Booking not found" });
                                }
                            }
                        }

                        // Generate unique receipt number
                        string receiptNumber = $"RCP-{DateTime.Now:yyyyMMddHHmmss}-{model.BookingId}";

                        // Insert receipt - REMOVED PickupLocation and DropLocation columns
                        string receiptQuery = @"
                    INSERT INTO Receipts (BookingId, RideId, CustomerId, DriverId, ReceiptNumber, 
                                        Source, Destination, RideDate, SeatsBooked, Fare, 
                                        PaymentMethod, PaymentStatus, PaymentDate)
                    OUTPUT INSERTED.ReceiptId
                    VALUES (@BookingId, @RideId, @CustomerId, @DriverId, @ReceiptNumber,
                            @Source, @Destination, @RideDate, @SeatsBooked, @Fare,
                            @PaymentMethod, 'Completed', @PaymentDate)";

                        int receiptId = 0;
                        using (SqlCommand receiptCmd = new SqlCommand(receiptQuery, conn, transaction))
                        {
                            receiptCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            receiptCmd.Parameters.AddWithValue("@RideId", rideId);
                            receiptCmd.Parameters.AddWithValue("@CustomerId", customerId);
                            receiptCmd.Parameters.AddWithValue("@DriverId", driverId);
                            receiptCmd.Parameters.AddWithValue("@ReceiptNumber", receiptNumber);
                            receiptCmd.Parameters.AddWithValue("@Source", source);
                            receiptCmd.Parameters.AddWithValue("@Destination", destination);
                            receiptCmd.Parameters.AddWithValue("@RideDate", departureTime);
                            receiptCmd.Parameters.AddWithValue("@SeatsBooked", seatsBooked);
                            receiptCmd.Parameters.AddWithValue("@Fare", fare);
                            receiptCmd.Parameters.AddWithValue("@PaymentMethod", paymentMethod);
                            receiptCmd.Parameters.AddWithValue("@PaymentDate", DateTime.Now);
                            receiptId = (int)await receiptCmd.ExecuteScalarAsync();
                        }

                        // Update booking - Set IsPaid = 1 and BookingStatus = 'Completed'
                        string updateBooking = @"
                    UPDATE Bookings 
                    SET IsPaid = 1,
                        PaymentMethod = @PaymentMethod,
                        BookingStatus = 'Completed'
                    WHERE BookingId = @BookingId";

                        using (SqlCommand updateCmd = new SqlCommand(updateBooking, conn, transaction))
                        {
                            updateCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            updateCmd.Parameters.AddWithValue("@PaymentMethod", paymentMethod);
                            await updateCmd.ExecuteNonQueryAsync();
                        }

                        // Insert into RideHistory if not already there
                        string checkHistory = "SELECT COUNT(*) FROM RideHistory WHERE BookingId = @BookingId";
                        using (SqlCommand checkCmd = new SqlCommand(checkHistory, conn, transaction))
                        {
                            checkCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                            int count = (int)await checkCmd.ExecuteScalarAsync();

                            if (count == 0)
                            {
                                string historyQuery = @"
                            INSERT INTO RideHistory (BookingId, RideId, CustomerId, DriverId, Source, Destination, 
                                                    Fare, SeatsBooked, CompletedAt)
                            VALUES (@BookingId, @RideId, @CustomerId, @DriverId, @Source, @Destination,
                                    @Fare, @SeatsBooked, @CompletedAt)";

                                using (SqlCommand historyCmd = new SqlCommand(historyQuery, conn, transaction))
                                {
                                    historyCmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                                    historyCmd.Parameters.AddWithValue("@RideId", rideId);
                                    historyCmd.Parameters.AddWithValue("@CustomerId", customerId);
                                    historyCmd.Parameters.AddWithValue("@DriverId", driverId);
                                    historyCmd.Parameters.AddWithValue("@Source", source);
                                    historyCmd.Parameters.AddWithValue("@Destination", destination);
                                    historyCmd.Parameters.AddWithValue("@Fare", fare);
                                    historyCmd.Parameters.AddWithValue("@SeatsBooked", seatsBooked);
                                    historyCmd.Parameters.AddWithValue("@CompletedAt", DateTime.Now);
                                    await historyCmd.ExecuteNonQueryAsync();
                                }
                            }
                        }

                        transaction.Commit();

                        // Send real-time notification to customer
                        try
                        {
                            if (_hubContext != null)
                            {
                                await _hubContext.Clients.User(customerId.ToString())
                                    .SendAsync("PaymentConfirmed", model.BookingId, receiptNumber);
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"SignalR error: {ex.Message}");
                        }

                        // Create notification for customer
                        await CreateNotification(customerId, "Payment Confirmed",
                            $"Your payment of Rs. {fare} via {paymentMethod} has been confirmed. Receipt: {receiptNumber}", "Payment");

                        return Json(new
                        {
                            success = true,
                            message = $"Payment of Rs. {fare} confirmed for customer {customerName}",
                            receiptNumber = receiptNumber
                        });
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
        public async Task<IActionResult> GetReceiptByBooking(int bookingId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
            SELECT r.ReceiptNumber, r.Source, r.Destination, r.RideDate, r.SeatsBooked, 
                   r.Fare, r.PaymentMethod, r.PaymentDate, 
                   u.Name as CustomerName, u.Phone as CustomerPhone,
                   v.CarModel, v.CarNumber, v.CarColor
            FROM Receipts r
            INNER JOIN Users u ON r.CustomerId = u.UserId
            INNER JOIN Vehicles v ON r.DriverId = v.DriverId
            WHERE r.BookingId = @BookingId AND r.DriverId = @DriverId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", bookingId);
                    cmd.Parameters.AddWithValue("@DriverId", driverId);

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
                                customerName = reader.GetString(8),
                                customerPhone = reader.IsDBNull(9) ? "" : reader.GetString(9),
                                carModel = reader.GetString(10),
                                carNumber = reader.GetString(11),
                                carColor = reader.IsDBNull(12) ? "" : reader.GetString(12)
                            });
                        }
                    }
                }
            }
            return Json(new { success = false, message = "Receipt not found" });
        }
        private async Task<List<ScheduledRideViewModel>> GetTodayRides(int driverId)
        {
            var rides = new List<ScheduledRideViewModel>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT RideId, Source, Destination, DepartureTime, 
                                        TotalSeats, AvailableSeats, Price
                                 FROM Rides
                                 WHERE DriverId = @DriverId 
                                 AND CAST(DepartureTime AS DATE) = CAST(GETDATE() AS DATE)
                                 AND Status = 'Scheduled'
                                 ORDER BY DepartureTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            rides.Add(new ScheduledRideViewModel
                            {
                                RideId = reader.GetInt32(0),
                                Source = reader.GetString(1),
                                Destination = reader.GetString(2),
                                DepartureTime = reader.GetDateTime(3),
                                TotalSeats = reader.GetInt32(4),
                                AvailableSeats = reader.GetInt32(5),
                                Price = reader.GetDecimal(6)
                            });
                        }
                    }
                }
            }
            return rides;
        }

        private async Task<List<ScheduledRideViewModel>> GetUpcomingScheduledRides(int driverId)
        {
            var rides = new List<ScheduledRideViewModel>();
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT RideId, Source, Destination, DepartureTime, 
                                        TotalSeats, AvailableSeats, Price
                                 FROM Rides
                                 WHERE DriverId = @DriverId 
                                 AND DepartureTime > GETDATE()
                                 AND Status = 'Scheduled'
                                 ORDER BY DepartureTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            rides.Add(new ScheduledRideViewModel
                            {
                                RideId = reader.GetInt32(0),
                                Source = reader.GetString(1),
                                Destination = reader.GetString(2),
                                DepartureTime = reader.GetDateTime(3),
                                TotalSeats = reader.GetInt32(4),
                                AvailableSeats = reader.GetInt32(5),
                                Price = reader.GetDecimal(6)
                            });
                        }
                    }
                }
            }
            return rides;
        }

        private async Task<List<BookingDetailsViewModel>> GetActiveBookingsList(int driverId)
        {
            var bookings = new List<BookingDetailsViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT b.BookingId, u.Name as CustomerName, u.Phone as CustomerPhone,
                                b.SeatsBooked, b.PickupLocation, b.DropLocation, 
                                b.BookingTime, b.Fare, b.BookingStatus, 
                                ISNULL(b.PaymentMethod, 'Cash') as PaymentMethod,
                                CASE WHEN b.IsPaid = 1 THEN 'Paid' ELSE 'Pending' END as PaymentStatus
                         FROM Bookings b
                         INNER JOIN Users u ON b.CustomerId = u.UserId
                         INNER JOIN Rides r ON b.RideId = r.RideId
                         WHERE r.DriverId = @DriverId AND b.BookingStatus IN ('Confirmed', 'InProgress')
                         ORDER BY b.BookingTime ASC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            bookings.Add(new BookingDetailsViewModel
                            {
                                BookingId = reader.GetInt32(0),
                                CustomerName = reader.GetString(1),
                                CustomerPhone = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                SeatsBooked = reader.GetInt32(3),
                                PickupLocation = reader.GetString(4),
                                DropLocation = reader.GetString(5),
                                BookingTime = reader.GetDateTime(6),
                                Fare = reader.GetDecimal(7),
                                Status = reader.GetString(8),
                                PaymentMethod = reader.IsDBNull(9) ? "Cash" : reader.GetString(9),
                                PaymentStatus = reader.IsDBNull(10) ? "Pending" : reader.GetString(10)
                            });
                        }
                    }
                }
            }
            return bookings;
        }

        private async Task<List<BookingDetailsViewModel>> GetCompletedBookingsList(int driverId)
        {
            var bookings = new List<BookingDetailsViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT TOP 20 b.BookingId, u.Name as CustomerName, u.Phone as CustomerPhone,
                                b.SeatsBooked, b.PickupLocation, b.DropLocation, 
                                b.BookingTime, b.Fare, b.BookingStatus, 
                                ISNULL(b.PaymentMethod, 'Cash') as PaymentMethod,
                                CASE WHEN b.IsPaid = 1 THEN 'Paid' ELSE 'Pending' END as PaymentStatus
                         FROM Bookings b
                         INNER JOIN Users u ON b.CustomerId = u.UserId
                         INNER JOIN Rides r ON b.RideId = r.RideId
                         WHERE r.DriverId = @DriverId AND b.IsPaid = 1 AND b.BookingStatus = 'Completed'
                         ORDER BY b.BookingTime DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            bookings.Add(new BookingDetailsViewModel
                            {
                                BookingId = reader.GetInt32(0),
                                CustomerName = reader.GetString(1),
                                CustomerPhone = reader.IsDBNull(2) ? "" : reader.GetString(2),
                                SeatsBooked = reader.GetInt32(3),
                                PickupLocation = reader.GetString(4),
                                DropLocation = reader.GetString(5),
                                BookingTime = reader.GetDateTime(6),
                                Fare = reader.GetDecimal(7),
                                Status = reader.GetString(8),
                                PaymentMethod = reader.IsDBNull(9) ? "Cash" : reader.GetString(9),
                                PaymentStatus = reader.IsDBNull(10) ? "Pending" : reader.GetString(10)
                            });
                        }
                    }
                }
            }
            return bookings;
        }

        private async Task<decimal> GetTotalEarnings(int driverId)
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT ISNULL(SUM(Fare), 0) FROM RideHistory WHERE DriverId = @DriverId";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    var result = await cmd.ExecuteScalarAsync();
                    return result != null && result != DBNull.Value ? Convert.ToDecimal(result) : 0;
                }
            }
        }

        private async Task<VehicleViewModel> GetDriverVehicle(int driverId)
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT VehicleId, CarModel, CarNumber, ISNULL(CarColor, '') as CarColor, TotalSeats 
                                FROM Vehicles WHERE DriverId = @DriverId AND IsActive = 1";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return new VehicleViewModel
                            {
                                VehicleId = reader.GetInt32(0),
                                CarModel = reader.GetString(1),
                                CarNumber = reader.GetString(2),
                                CarColor = reader.GetString(3),
                                TotalSeats = reader.GetInt32(4)
                            };
                        }
                    }
                }
            }
            return null;
        }

        private async Task<List<NotificationViewModel>> GetNotificationsList(int driverId)
        {
            var notifications = new List<NotificationViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT NotificationId, Title, Message, Type, CreatedAt, IsRead
                                FROM Notifications
                                WHERE UserId = @UserId
                                ORDER BY CreatedAt DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@UserId", driverId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            notifications.Add(new NotificationViewModel
                            {
                                NotificationId = reader.GetInt32(0),
                                Title = reader.GetString(1),
                                Message = reader.GetString(2),
                                Type = reader.GetString(3),
                                CreatedAt = reader.GetDateTime(4),
                                IsRead = reader.GetBoolean(5)
                            });
                        }
                    }
                }
            }
            return notifications;
        }

        [HttpGet]
        public async Task<IActionResult> GetNotifications()
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var notifications = await GetNotificationsList(driverId);
            return Json(notifications);
        }

        [HttpPost]
        public async Task<IActionResult> MarkNotificationRead(int notificationId)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Notifications SET IsRead = 1 WHERE NotificationId = @NotificationId AND UserId = @UserId";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@NotificationId", notificationId);
                    cmd.Parameters.AddWithValue("@UserId", driverId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteAllNotifications()
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "DELETE FROM Notifications WHERE UserId = @UserId";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@UserId", driverId);
                    int rowsAffected = await cmd.ExecuteNonQueryAsync();
                    return Json(new { success = true, message = $"{rowsAffected} notification(s) deleted" });
                }
            }
        }

        private async Task CreateNotification(int userId, string title, string message, string type)
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"INSERT INTO Notifications (UserId, Title, Message, Type, CreatedAt) 
                                VALUES (@UserId, @Title, @Message, @Type, @CreatedAt)";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.Parameters.AddWithValue("@Title", title);
                    cmd.Parameters.AddWithValue("@Message", message);
                    cmd.Parameters.AddWithValue("@Type", type);
                    cmd.Parameters.AddWithValue("@CreatedAt", DateTime.Now);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetActiveBookings()
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
            var bookings = await GetActiveBookingsList(driverId);
            return Json(bookings);
        }

        [HttpPost]
        public async Task<IActionResult> CompleteRide([FromBody] CompleteRideViewModel model)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"
                    UPDATE Bookings 
                    SET BookingStatus = 'Completed', 
                        ActualDistance = @ActualDistance,
                        FinalFare = @FinalFare
                    WHERE BookingId = @BookingId AND EXISTS(
                        SELECT 1 FROM Rides WHERE RideId = Bookings.RideId AND DriverId = @DriverId
                    )";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", model.BookingId);
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    cmd.Parameters.AddWithValue("@ActualDistance", model.ActualDistance);
                    cmd.Parameters.AddWithValue("@FinalFare", model.FinalFare);
                    int rows = await cmd.ExecuteNonQueryAsync();

                    if (rows > 0)
                    {
                        return Json(new { success = true, message = "Ride completed successfully" });
                    }
                }
            }
            return Json(new { success = false, message = "Failed to complete ride" });
        }
    }

    // Supporting ViewModels
    public class CompleteRideViewModel
    {
        public int BookingId { get; set; }
        public decimal ActualDistance { get; set; }
        public decimal FinalFare { get; set; }
    }
    public class PaymentConfirmationViewModel
    {
        public int BookingId { get; set; }
        public bool PaymentReceived { get; set; }
        public string PaymentMethod { get; set; }  // Add this property
    }
}