using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BIKE.Data;
using BIKE.Models;
using BIKE.Models.ViewModels;
using BIKE.Services;
using System.Security.Claims;

namespace BIKE.Controllers;

public class AccountController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<AccountController> _logger;

    public AccountController(ApplicationDbContext context, ILogger<AccountController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // POST: Account/Login (AJAX)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login([FromForm] LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var errors = string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return Json(new { success = false, message = string.IsNullOrEmpty(errors) ? "Vui lòng điền đầy đủ thông tin." : errors });
        }

        // Additional validation
        if (string.IsNullOrWhiteSpace(model.EmailOrPhone))
        {
            return Json(new { success = false, message = "Vui lòng nhập email hoặc số điện thoại." });
        }

        if (string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 6)
        {
            return Json(new { success = false, message = "Mật khẩu phải có ít nhất 6 ký tự." });
        }

        try
        {
            // Tìm Account theo email, số điện thoại hoặc username
            var account = await _context.Accounts
                .Include(a => a.Role)
                .FirstOrDefaultAsync(a => 
                    (a.Email != null && a.Email == model.EmailOrPhone) ||
                    a.Phone == model.EmailOrPhone ||
                    a.Username == model.EmailOrPhone);

            if (account == null)
            {
                return Json(new { success = false, message = "Email/Số điện thoại hoặc mật khẩu không đúng." });
            }

            // Kiểm tra tài khoản có bị khóa không
            if (account.IsActive == false)
            {
                return Json(new { success = false, message = "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ quản trị viên." });
            }

            // Kiểm tra password - hỗ trợ cả plain text và hashed password
            bool isPasswordValid = false;
            if (!string.IsNullOrEmpty(account.PasswordHash))
            {
                // Kiểm tra xem password trong DB có phải là BCrypt hash không (bắt đầu bằng $2a$, $2b$, hoặc $2y$)
                bool isHashed = account.PasswordHash.StartsWith("$2a$") || 
                               account.PasswordHash.StartsWith("$2b$") || 
                               account.PasswordHash.StartsWith("$2y$");
                
                if (isHashed)
                {
                    // Password đã được hash, verify bằng BCrypt
                    isPasswordValid = PasswordHasher.VerifyPassword(model.Password, account.PasswordHash);
                }
                else
                {
                    // Password là plain text, so sánh trực tiếp
                    isPasswordValid = account.PasswordHash == model.Password;
                    
                    // Nếu match, hash password và update vào database
                    if (isPasswordValid)
                    {
                        account.PasswordHash = PasswordHasher.HashPassword(model.Password);
                        _context.Update(account);
                        await _context.SaveChangesAsync();
                        _logger.LogInformation("Password hashed and updated for AccountID={AccountID}, Username={Username}", 
                            account.AccountID, account.Username);
                    }
                }
            }

            if (!isPasswordValid)
            {
                return Json(new { success = false, message = "Email/Số điện thoại hoặc mật khẩu không đúng." });
            }

            // LastLogin column doesn't exist in database, skip updating

            // Tạo claims
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, account.AccountID.ToString()),
                new Claim(ClaimTypes.Role, account.Role.RoleName),
                new Claim("AccountID", account.AccountID.ToString()),
                new Claim("Role", account.Role.RoleName)
            };

            // Nếu là Customer, tìm Customer theo Username/Phone/Email từ Account
            if (account.Role != null && account.Role.RoleName == "Customer")
            {
                var customer = await _context.Customers
                    .FirstOrDefaultAsync(c => c.Username == account.Username || 
                                             c.Phone == account.Phone || 
                                             (account.Email != null && c.Email == account.Email));

                if (customer != null)
                {
                    claims.Add(new Claim(ClaimTypes.Name, customer.FullName));
                    claims.Add(new Claim("CustomerID", customer.CustomerID.ToString()));
                    HttpContext.Session.SetInt32("CustomerID", customer.CustomerID);

                    if (!string.IsNullOrEmpty(customer.Email))
                    {
                        claims.Add(new Claim(ClaimTypes.Email, customer.Email));
                    }
                }
            }
            else if (account.Role.RoleName == "Admin")
            {
                claims.Add(new Claim(ClaimTypes.Name, account.Username));
                if (!string.IsNullOrEmpty(account.Email))
                {
                    claims.Add(new Claim(ClaimTypes.Email, account.Email));
                }
            }

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = model.RememberMe,
                ExpiresUtc = model.RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : DateTimeOffset.UtcNow.AddDays(7)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);

            string welcomeMessage = account.Role.RoleName == "Customer" 
                ? $"Chào mừng {claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value}! Đăng nhập thành công."
                : $"Chào mừng {account.Username}! Đăng nhập thành công.";

            var roleName = account.Role?.RoleName ?? "";
            _logger.LogInformation("Login successful: AccountID={AccountID}, Username={Username}, RoleName={RoleName}", 
                account.AccountID, account.Username, roleName);

            return Json(new { success = true, message = welcomeMessage, role = roleName });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login");
            return Json(new { success = false, message = "Đã xảy ra lỗi khi đăng nhập. Vui lòng thử lại." });
        }
    }

    // POST: Account/Register (AJAX)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register([FromForm] RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var errors = string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return Json(new { success = false, message = errors });
        }

        // Additional validation
        if (string.IsNullOrWhiteSpace(model.FullName) || model.FullName.Length < 2)
        {
            return Json(new { success = false, message = "Họ và tên phải có ít nhất 2 ký tự." });
        }

        if (string.IsNullOrWhiteSpace(model.Phone))
        {
            return Json(new { success = false, message = "Số điện thoại là bắt buộc." });
        }

        // Validate phone format (10-11 digits)
        if (!System.Text.RegularExpressions.Regex.IsMatch(model.Phone, @"^[0-9]{10,11}$"))
        {
            return Json(new { success = false, message = "Số điện thoại không hợp lệ. Vui lòng nhập 10-11 chữ số." });
        }

        // Validate email format if provided
        if (!string.IsNullOrWhiteSpace(model.Email))
        {
            try
            {
                var emailAddress = new System.Net.Mail.MailAddress(model.Email);
                if (emailAddress.Address != model.Email)
                {
                    return Json(new { success = false, message = "Email không hợp lệ." });
                }
            }
            catch
            {
                return Json(new { success = false, message = "Email không hợp lệ." });
            }
        }

        // Validate password strength
        if (string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 6)
        {
            return Json(new { success = false, message = "Mật khẩu phải có ít nhất 6 ký tự." });
        }

        // Check password confirmation
        if (model.Password != model.ConfirmPassword)
        {
            return Json(new { success = false, message = "Mật khẩu và xác nhận mật khẩu không khớp." });
        }

        try
        {
            // Kiểm tra Username đã tồn tại chưa
            var existingUsername = await _context.Accounts
                .AnyAsync(a => a.Username == model.Phone || (!string.IsNullOrEmpty(model.Email) && a.Username == model.Email));
            if (existingUsername)
            {
                return Json(new { success = false, message = "Tên đăng nhập này đã được sử dụng." });
            }

            // Kiểm tra số điện thoại đã tồn tại chưa
            var existingPhone = await _context.Accounts
                .AnyAsync(a => a.Phone == model.Phone);
            if (existingPhone)
            {
                return Json(new { success = false, message = "Số điện thoại này đã được sử dụng." });
            }

            // Kiểm tra email đã tồn tại chưa (nếu có)
            if (!string.IsNullOrEmpty(model.Email))
            {
                var existingEmail = await _context.Accounts
                    .AnyAsync(a => a.Email == model.Email);
                if (existingEmail)
                {
                    return Json(new { success = false, message = "Email này đã được sử dụng." });
                }
            }

            // Lấy RoleID cho Customer, nếu chưa có thì tạo mới
            var customerRole = await _context.Roles
                .FirstOrDefaultAsync(r => r.RoleName == "Customer");
            
            if (customerRole == null)
            {
                // Tạo Role Customer nếu chưa có
                customerRole = new Role
                {
                    RoleName = "Customer",
                    Description = "Khách hàng"
                };
                _context.Roles.Add(customerRole);
                await _context.SaveChangesAsync();
            }

            // Tạo Account mới (cho admin/system use)
            var account = new Account
            {
                Username = model.Phone, // Dùng phone làm username
                PasswordHash = PasswordHasher.HashPassword(model.Password),
                FullName = model.FullName,
                Email = model.Email,
                Phone = model.Phone,
                RoleID = customerRole.RoleID,
                IsActive = true
            };

            _context.Accounts.Add(account);
            await _context.SaveChangesAsync();

            // Tạo Customer record (standalone, không liên kết với Account)
            var customer = new Customer
            {
                FullName = model.FullName,
                Phone = model.Phone,
                Email = model.Email,
                Username = model.Phone, // Dùng phone làm username
                Password = PasswordHasher.HashPassword(model.Password),
                Address = model.Address,
                RegisterDate = DateTime.Now,
                IsActive = true
            };

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Đăng ký thành công! Vui lòng đăng nhập để tiếp tục." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration");
            return Json(new { success = false, message = "Đã xảy ra lỗi khi đăng ký. Vui lòng thử lại." });
        }
    }

    // POST: Account/Logout
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    // GET: Account/AccessDenied
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    // GET: Account/Profile
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Thông tin đăng nhập không hợp lệ.";
            return RedirectToAction("Index", "Home");
        }

        var customer = await _context.Customers.FindAsync(customerId);

        if (customer == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy thông tin khách hàng.";
            return RedirectToAction("Index", "Home");
        }

        if (customer.IsActive == false)
        {
            TempData["ErrorMessage"] = "Tài khoản của bạn đã bị khóa.";
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        var viewModel = new ProfileViewModel
        {
            CustomerId = customer.CustomerID,
            FullName = customer.FullName,
            Phone = customer.Phone,
            Email = customer.Email,
            Address = customer.Address
        };

        return View(viewModel);
    }

    // POST: Account/Profile
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Thông tin đăng nhập không hợp lệ.";
            return RedirectToAction("Index", "Home");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var customer = await _context.Customers.FindAsync(customerId);

        if (customer == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy thông tin khách hàng.";
            return RedirectToAction("Index", "Home");
        }

        if (customer.CustomerID != model.CustomerId)
        {
            TempData["ErrorMessage"] = "Bạn không có quyền sửa thông tin này.";
            return RedirectToAction("Index", "Home");
        }

        // Check if phone is already used by another customer
        if (customer.Phone != model.Phone)
        {
            var existingPhone = await _context.Customers
                .AnyAsync(c => c.Phone == model.Phone && c.CustomerID != customerId);
            if (existingPhone)
            {
                ModelState.AddModelError("Phone", "Số điện thoại này đã được sử dụng.");
                return View(model);
            }
        }

        // Check if email is already used by another customer
        if (!string.IsNullOrEmpty(model.Email) && customer.Email != model.Email)
        {
            var existingEmail = await _context.Customers
                .AnyAsync(c => c.Email == model.Email && c.CustomerID != customerId);
            if (existingEmail)
            {
                ModelState.AddModelError("Email", "Email này đã được sử dụng.");
                return View(model);
            }
        }

        // Update Customer
        customer.FullName = model.FullName;
        customer.Phone = model.Phone;
        customer.Email = model.Email;
        customer.Address = model.Address;

        _context.Update(customer);
        await _context.SaveChangesAsync();

        // Update claims
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, customer.CustomerID.ToString()),
            new Claim(ClaimTypes.Role, "Customer"),
            new Claim("CustomerID", customer.CustomerID.ToString()),
            new Claim(ClaimTypes.Name, customer.FullName)
        };

        if (!string.IsNullOrEmpty(customer.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, customer.Email));
        }

        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(claimsIdentity));

        TempData["SuccessMessage"] = "Cập nhật thông tin thành công!";
        return RedirectToAction(nameof(Profile));
    }

    // GET: Account/ChangePassword
    [Authorize]
    [HttpGet]
    public IActionResult ChangePassword()
    {
        return View();
    }

    // POST: Account/ChangePassword
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Thông tin đăng nhập không hợp lệ.";
            return RedirectToAction("Index", "Home");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var customer = await _context.Customers.FindAsync(customerId);

        if (customer == null || string.IsNullOrEmpty(customer.Password))
        {
            TempData["ErrorMessage"] = "Không tìm thấy thông tin khách hàng.";
            return RedirectToAction("Index", "Home");
        }

        // Check if new password is same as current
        if (PasswordHasher.VerifyPassword(model.NewPassword, customer.Password))
        {
            ModelState.AddModelError("NewPassword", "Mật khẩu mới phải khác mật khẩu hiện tại.");
            return View(model);
        }

        // Verify current password (check both Customer and Account)
        bool isCurrentPasswordValid = PasswordHasher.VerifyPassword(model.CurrentPassword, customer.Password);
        
        // Also check Account if exists
        var account = await _context.Accounts
            .FirstOrDefaultAsync(a => 
                (a.Username == customer.Username || a.Phone == customer.Phone) ||
                (customer.Email != null && a.Email == customer.Email));
        
        if (account != null)
        {
            // Verify against Account password as well (for login consistency)
            if (!PasswordHasher.VerifyPassword(model.CurrentPassword, account.PasswordHash))
            {
                ModelState.AddModelError("CurrentPassword", "Mật khẩu hiện tại không đúng.");
                return View(model);
            }
        }
        else if (!isCurrentPasswordValid)
        {
            ModelState.AddModelError("CurrentPassword", "Mật khẩu hiện tại không đúng.");
            return View(model);
        }

        // Hash new password
        var newPasswordHash = PasswordHasher.HashPassword(model.NewPassword);

        // Update password in Customer table
        customer.Password = newPasswordHash;
        _context.Update(customer);

        // Also update password in Account table (for login)
        if (account != null)
        {
            account.PasswordHash = newPasswordHash;
            _context.Update(account);
        }

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đổi mật khẩu thành công!";
        return RedirectToAction(nameof(Profile));
    }
}
