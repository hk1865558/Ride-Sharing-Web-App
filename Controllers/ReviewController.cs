using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using RideSharingApp.Models;
using System.Security.Claims;

namespace RideSharingApp.Controllers
{
    [Authorize]
    public class ReviewController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;

        public ReviewController(IConfiguration configuration)
        {
            _configuration = configuration;
            _connectionString = _configuration.GetConnectionString("DefaultConnection");
        }

        [HttpPost]
        public async Task<IActionResult> SubmitReview(SubmitReviewViewModel model)
        {
            var customerId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                string checkQuery = "SELECT COUNT(*) FROM Reviews WHERE RideId = @RideId AND CustomerId = @CustomerId";
                using (SqlCommand checkCmd = new SqlCommand(checkQuery, conn))
                {
                    checkCmd.Parameters.AddWithValue("@RideId", model.RideId);
                    checkCmd.Parameters.AddWithValue("@CustomerId", customerId);
                    int count = (int)await checkCmd.ExecuteScalarAsync();

                    if (count > 0)
                    {
                        TempData["Error"] = "You have already reviewed this ride";
                        return RedirectToAction("Dashboard", "Customer");
                    }
                }

                string getDriverQuery = "SELECT DriverId FROM Rides WHERE RideId = @RideId";
                int driverId;
                using (SqlCommand getCmd = new SqlCommand(getDriverQuery, conn))
                {
                    getCmd.Parameters.AddWithValue("@RideId", model.RideId);
                    driverId = (int)await getCmd.ExecuteScalarAsync();
                }

                string insertQuery = @"INSERT INTO Reviews (RideId, CustomerId, DriverId, Rating, Comment, CreatedAt)
                                      VALUES (@RideId, @CustomerId, @DriverId, @Rating, @Comment, @CreatedAt)";

                using (SqlCommand cmd = new SqlCommand(insertQuery, conn))
                {
                    cmd.Parameters.AddWithValue("@RideId", model.RideId);
                    cmd.Parameters.AddWithValue("@CustomerId", customerId);
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    cmd.Parameters.AddWithValue("@Rating", model.Rating);
                    cmd.Parameters.AddWithValue("@Comment", model.Comment);
                    cmd.Parameters.AddWithValue("@CreatedAt", DateTime.Now);

                    await cmd.ExecuteNonQueryAsync();
                }
            }

            TempData["Success"] = "Review submitted successfully!";
            return RedirectToAction("Dashboard", "Customer");
        }

        [HttpPost]
        [Authorize(Roles = "Driver")]
        public async Task<IActionResult> ReplyToReview(int reviewId, string reply)
        {
            var driverId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"UPDATE Reviews SET ReplyComment = @Reply 
                                WHERE ReviewId = @ReviewId AND DriverId = @DriverId";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Reply", reply);
                    cmd.Parameters.AddWithValue("@ReviewId", reviewId);
                    cmd.Parameters.AddWithValue("@DriverId", driverId);

                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return Json(new { success = true });
        }

        [HttpGet]
        public async Task<IActionResult> GetDriverReviews(int driverId)
        {
            var reviews = new List<ReviewViewModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT r.ReviewId, r.Rating, r.Comment, u.Name as CustomerName, 
                                        r.CreatedAt, r.ReplyComment
                                 FROM Reviews r
                                 INNER JOIN Users u ON r.CustomerId = u.UserId
                                 WHERE r.DriverId = @DriverId
                                 ORDER BY r.CreatedAt DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@DriverId", driverId);
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            reviews.Add(new ReviewViewModel
                            {
                                ReviewId = reader.GetInt32(0),
                                Rating = reader.GetInt32(1),
                                Comment = reader.GetString(2),
                                CustomerName = reader.GetString(3),
                                CreatedAt = reader.GetDateTime(4),
                                ReplyComment = reader.IsDBNull(5) ? null : reader.GetString(5)
                            });
                        }
                    }
                }
            }

            return Json(reviews);
        }
    }
}