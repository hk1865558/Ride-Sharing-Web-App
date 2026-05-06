using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using RideSharingApp.Models;
//hi

namespace RideSharingApp.Controllers
{
    public class AccountController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;

        public AccountController(IConfiguration configuration)
        {
            _configuration = configuration;
            _connectionString = _configuration.GetConnectionString("DefaultConnection");
        }

        public IActionResult Login()
        {
            if (User.Identity.IsAuthenticated)
            {
                var role = User.FindFirst(ClaimTypes.Role)?.Value;
                if (role == "Driver")
                    return RedirectToAction("Dashboard", "Driver");
                return RedirectToAction("Dashboard", "Customer");
            }
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                using (SqlConnection conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();
                    string query = "SELECT UserId, Name, Email, Role, PasswordHash FROM Users WHERE Email = @Email AND IsActive = 1";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@Email", model.Email);

                        using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                        {
                            if (await reader.ReadAsync())
                            {
                                string storedHash = reader["PasswordHash"].ToString();
                                if (VerifyPassword(model.Password, storedHash))
                                {
                                    await UpdateLastLogin(reader.GetInt32(0));

                                    var claims = new List<Claim>
                                    {
                                        new Claim(ClaimTypes.NameIdentifier, reader["UserId"].ToString()),
                                        new Claim(ClaimTypes.Name, reader["Name"].ToString()),
                                        new Claim(ClaimTypes.Email, reader["Email"].ToString()),
                                        new Claim(ClaimTypes.Role, reader["Role"].ToString())
                                    };

                                    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                                    var principal = new ClaimsPrincipal(identity);

                                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
                                        new AuthenticationProperties { IsPersistent = model.RememberMe });

                                    if (reader["Role"].ToString() == "Driver")
                                        return RedirectToAction("Dashboard", "Driver");
                                    else
                                        return RedirectToAction("Dashboard", "Customer");
                                }
                            }
                        }
                    }
                }
                ModelState.AddModelError("", "Invalid email or password");
            }
            return View(model);
        }

        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                using (SqlConnection conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    string checkQuery = "SELECT COUNT(*) FROM Users WHERE Email = @Email";
                    using (SqlCommand checkCmd = new SqlCommand(checkQuery, conn))
                    {
                        checkCmd.Parameters.AddWithValue("@Email", model.Email);
                        int count = (int)await checkCmd.ExecuteScalarAsync();
                        if (count > 0)
                        {
                            ModelState.AddModelError("Email", "Email already exists");
                            return View(model);
                        }
                    }

                    string insertQuery = @"INSERT INTO Users (Name, Email, Phone, PasswordHash, Role, CreatedAt) 
                                          VALUES (@Name, @Email, @Phone, @PasswordHash, @Role, @CreatedAt);
                                          SELECT SCOPE_IDENTITY();";

                    using (SqlCommand cmd = new SqlCommand(insertQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("@Name", model.Name);
                        cmd.Parameters.AddWithValue("@Email", model.Email);
                        cmd.Parameters.AddWithValue("@Phone", model.Phone);
                        cmd.Parameters.AddWithValue("@PasswordHash", HashPassword(model.Password));
                        cmd.Parameters.AddWithValue("@Role", model.Role);
                        cmd.Parameters.AddWithValue("@CreatedAt", DateTime.Now);

                        int userId = Convert.ToInt32(await cmd.ExecuteScalarAsync());

                        var claims = new List<Claim>
                        {
                            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                            new Claim(ClaimTypes.Name, model.Name),
                            new Claim(ClaimTypes.Email, model.Email),
                            new Claim(ClaimTypes.Role, model.Role)
                        };

                        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                        var principal = new ClaimsPrincipal(identity);

                        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

                        if (model.Role == "Driver")
                            return RedirectToAction("AddVehicle", "Driver");
                        else
                            return RedirectToAction("Dashboard", "Customer");
                    }
                }
            }
            return View(model);
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        private string HashPassword(string password)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(hashedBytes);
            }
        }

        private bool VerifyPassword(string password, string storedHash)
        {
            string hashOfInput = HashPassword(password);
            return hashOfInput == storedHash;
        }

        private async Task UpdateLastLogin(int userId)
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Users SET LastLogin = @LastLogin WHERE UserId = @UserId";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@LastLogin", DateTime.Now);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }
    }
}