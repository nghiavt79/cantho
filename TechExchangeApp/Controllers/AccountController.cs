using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TechExchangeApp.Entities;
using TechExchangeApp.Helpers;
using TechExchangeApp.ViewModel;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Localization;

namespace TechExchangeApp.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IAccountService _accountService;
        private readonly IVerificationService _verify;
        private readonly string _domainName;
        private readonly string _mainDomain;
        private readonly int _siteId;

        public AccountController(
            UserManager<ApplicationUser> userManager, 
            SignInManager<ApplicationUser> signInManager,
            IAccountService accountService,
            IVerificationService verify,
            IOptions<AppSettings> appSettings)
        {
            _userManager    = userManager;
            _signInManager  = signInManager;
            _accountService = accountService;
            _verify         = verify;

            // Lấy domain từ AppSettings, fallback về mekongx.vn
            var raw = appSettings?.Value?.MainDomain ?? string.Empty;
            _domainName = string.IsNullOrWhiteSpace(raw) ? "mekongx.vn" : new Uri(raw).Host;
            _mainDomain = raw.TrimEnd('/');
            // CMS Quản lý người dùng lọc theo SiteId → user đăng ký phải có SiteId
            _siteId = appSettings?.Value?.SiteId ?? 1;
        }

        private async Task<string> ConsentVersionAsync()
        {
            var v = await HttpContext.RequestServices.GetRequiredService<ISystemParameterService>().GetAsync("PRIVACY_CONSENT_VERSION");
            return string.IsNullOrWhiteSpace(v) ? "1" : (v.Length > 20 ? v[..20] : v);
        }

        // GET: /Account/RegisterCaptcha — câu kiểm tra người thật cho form đăng ký (L05)
        [HttpGet]
        public IActionResult RegisterCaptcha()
        {
            Response.Headers["Cache-Control"] = "no-store";
            return Json(new { question = TechExchangeApp.Helpers.RegisterCaptcha.NewQuestion(HttpContext) });
        }

        private string CaptchaWrongMessage() => LangHelper.IsEnglish(HttpContext)
            ? "Incorrect verification answer, please try again"
            : "Kết quả câu kiểm tra chưa đúng, vui lòng thử lại";

        // GET: /Account/Register
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        // POST: /dang-ky.html
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> Register(RegisterViewModel model, [FromServices] TechExchangeApp.Data.AppDbContext context)
        {
            // Câu kiểm tra người thật (L05)
            if (!TechExchangeApp.Helpers.RegisterCaptcha.Check(HttpContext, model.CaptchaAnswer))
                ModelState.AddModelError("CaptchaAnswer", CaptchaWrongMessage());

            if (ModelState.IsValid)
            {
                // Manual check because Normalized columns are ignored
                if (context.Users.Any(u => u.UserName == model.UserName))
                {
                     ModelState.AddModelError("UserName", I18n.T(HttpContext, "auth.err.usernameExists"));
                     return View(model);
                }
                // Check Email if needed. IdentityUser allows duplicate emails by default if configured so,
                // but usually we want unique. Note: NormalizedEmail is ignored so checking Email directly.
                if (context.Users.Any(u => u.Email == model.Email))
                {
                     ModelState.AddModelError("Email", I18n.T(HttpContext, "auth.err.emailExists"));
                     return View(model);
                }

                var user = new ApplicationUser
                {
                    UserName = model.UserName, 
                    Email = model.Email,
                    FullName = model.FullName,
                    Created = DateTime.Now,
                    IsActivated = true,
                    Domain = _domainName,
                    SiteId = _siteId,
                    // PhoneNumber maps to Mobile column automatically
                    PhoneNumber = model.PhoneNumber,
                    ConsentAt = DateTime.Now,
                    ConsentVersion = await ConsentVersionAsync()
                };

                // Manual Password Hashing
                user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, model.Password);

                // Add to Context directly to bypass Identity Validators that might rely on Normalized columns
                context.Users.Add(user);
                await context.SaveChangesAsync();
                await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, user.UserName, TechExchangeApp.Services.LoginAuditLog.EventAdd, $"Đăng ký tài khoản: {user.UserName}");
                
                // Sign In
                await _signInManager.SignInAsync(user, isPersistent: false);
                    
                // Set Session for legacy support
                HttpContext.Session.SetInt32("UserId", user.Id);
                HttpContext.Session.SetString("Username", user.UserName);

                return RedirectToAction("Index", "Dashboard");
            }
            return View(model);
        }

        // GET: /Account/Login
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        // POST: /dang-nhap.html
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> Login(LoginViewModel model, [FromServices] TechExchangeApp.Data.AppDbContext context,
            [FromServices] TechExchangeApp.Services.LoginThrottle throttle, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            if (ModelState.IsValid)
            {
                // Tạm khóa sau nhiều lần nhập sai (pentest 10/2026)
                var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
                if (throttle.GetLockRemaining(model.UserName, ip) is TimeSpan wait)
                {
                    await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, model.UserName, TechExchangeApp.Services.LoginAuditLog.EventLoginFailed, "Đăng nhập không thành công: đang tạm khóa do nhập sai nhiều lần");
                    ModelState.AddModelError(string.Empty, TooManyAttemptsMessage(wait));
                    return View(model);
                }

                // Manual lookup because Normalized columns are ignored
                var user = context.Users.FirstOrDefault(u => u.UserName == model.UserName);
                
                if (user != null)
                {
                    // Verify password
                    var passwordVerification = _userManager.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
                    if (passwordVerification == PasswordVerificationResult.Success)
                    {
                        if (user.IsLocked)
                        {
                            await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, model.UserName, TechExchangeApp.Services.LoginAuditLog.EventLoginFailed, "Đăng nhập không thành công: tài khoản đang bị khóa");
                            ModelState.AddModelError(string.Empty, I18n.T(HttpContext, "auth.err.locked"));
                            return View(model);
                        }

                        await _signInManager.SignInAsync(user, isPersistent: model.RememberMe);
                        throttle.RegisterSuccess(model.UserName);

                        user.LastLogin = DateTime.Now;
                        await _userManager.UpdateAsync(user);
                        await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, user.UserName, TechExchangeApp.Services.LoginAuditLog.EventLogin, "Đăng nhập thành công");

                        // Set Session for legacy support
                        HttpContext.Session.SetInt32("UserId", user.Id);
                        HttpContext.Session.SetString("Username", user.UserName);

                        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                        {
                            return Redirect(returnUrl);
                        }
                        return RedirectToAction("Index", "Dashboard");
                    }
                }
                
                throttle.RegisterFailure(model.UserName, ip);
                await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, model.UserName, TechExchangeApp.Services.LoginAuditLog.EventLoginFailed, "Đăng nhập không thành công: sai tên đăng nhập hoặc mật khẩu");
                ModelState.AddModelError(string.Empty, I18n.T(HttpContext, "auth.err.loginFailed"));
            }
            return View(model);
        }

        // POST: /Account/LoginAjax - AJAX Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> LoginAjax(LoginViewModel model, [FromServices] TechExchangeApp.Data.AppDbContext context,
            [FromServices] TechExchangeApp.Services.LoginThrottle throttle, string? returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, errors });
            }

            // Tạm khóa sau nhiều lần nhập sai (pentest 10/2026)
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            if (throttle.GetLockRemaining(model.UserName, ip) is TimeSpan wait)
            {
                await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, model.UserName, TechExchangeApp.Services.LoginAuditLog.EventLoginFailed, "Đăng nhập không thành công: đang tạm khóa do nhập sai nhiều lần");
                return Json(new { success = false, errors = new[] { TooManyAttemptsMessage(wait) } });
            }

            // Manual lookup because Normalized columns are ignored
            var user = context.Users.FirstOrDefault(u => u.UserName == model.UserName);
            
            if (user != null)
            {
                // Verify password
                var passwordVerification = _userManager.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
                if (passwordVerification == PasswordVerificationResult.Success)
                {
                    if (user.IsLocked)
                    {
                        await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, model.UserName, TechExchangeApp.Services.LoginAuditLog.EventLoginFailed, "Đăng nhập không thành công: tài khoản đang bị khóa");
                        return Json(new { success = false, errors = new[] { I18n.T(HttpContext, "auth.err.locked") } });
                    }

                    await _signInManager.SignInAsync(user, isPersistent: model.RememberMe);
                    throttle.RegisterSuccess(model.UserName);

                    user.LastLogin = DateTime.Now;
                    await _userManager.UpdateAsync(user);
                    await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, user.UserName, TechExchangeApp.Services.LoginAuditLog.EventLogin, "Đăng nhập thành công");

                    // Set Session for legacy support
                    HttpContext.Session.SetInt32("UserId", user.Id);
                    HttpContext.Session.SetString("Username", user.UserName);

                    var redirectUrl = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) 
                        ? returnUrl 
                        : Url.Action("Index", "Dashboard");

                    return Json(new { success = true, redirectUrl });
                }
            }
            
            throttle.RegisterFailure(model.UserName, ip);
            await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, model.UserName, TechExchangeApp.Services.LoginAuditLog.EventLoginFailed, "Đăng nhập không thành công: sai tên đăng nhập hoặc mật khẩu");
            return Json(new { success = false, errors = new[] { I18n.T(HttpContext, "auth.err.loginFailed") } });
        }

        private string TooManyAttemptsMessage(TimeSpan wait)
            => string.Format(I18n.T(HttpContext, "auth.err.tooManyAttempts"), TechExchangeApp.Services.LoginThrottle.Minutes(wait));

        // POST: /Account/RegisterAjax - AJAX Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> RegisterAjax(RegisterViewModel model, [FromServices] TechExchangeApp.Data.AppDbContext context)
        {
            // Câu kiểm tra người thật (L05)
            if (!TechExchangeApp.Helpers.RegisterCaptcha.Check(HttpContext, model.CaptchaAnswer))
                ModelState.AddModelError("CaptchaAnswer", CaptchaWrongMessage());

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, errors });
            }

            // Case-insensitive duplicate checks
            var userNameLower = model.UserName.Trim().ToLower();
            var emailLower = model.Email.Trim().ToLower();

            if (context.Users.Any(u => u.UserName.ToLower() == userNameLower))
            {
                return Json(new { success = false, errors = new[] { I18n.T(HttpContext, "auth.err.usernameExists") } });
            }

            if (context.Users.Any(u => u.Email.ToLower() == emailLower))
            {
                return Json(new { success = false, errors = new[] { I18n.T(HttpContext, "auth.err.emailExists") } });
            }

            try
            {
                var user = new ApplicationUser
                {
                    UserName = model.UserName.Trim(),
                    Email = model.Email.Trim(),
                    FullName = model.FullName,
                    Created = DateTime.Now,
                    IsActivated = true,
                    Domain = _domainName,
                    SiteId = _siteId,
                    PhoneNumber = model.PhoneNumber,
                    ConsentAt = DateTime.Now,
                    ConsentVersion = await ConsentVersionAsync()
                };

                // Manual Password Hashing
                user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, model.Password);

                // Add to Context directly
                context.Users.Add(user);
                await context.SaveChangesAsync();
                await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, user.UserName, TechExchangeApp.Services.LoginAuditLog.EventAdd, $"Đăng ký tài khoản: {user.UserName}");

                // Sign In
                await _signInManager.SignInAsync(user, isPersistent: false);

                // Set Session for legacy support
                HttpContext.Session.SetInt32("UserId", user.Id);
                HttpContext.Session.SetString("Username", user.UserName);

                var redirectUrl = Url.Action("Index", "Dashboard");
                return Json(new { success = true, redirectUrl });
            }
            catch (Exception)
            {
                return Json(new { success = false, errors = new[] { I18n.T(HttpContext, "auth.err.registerFailed") } });
            }
        }


        // GET: /Account/Profile
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var model = await _accountService.GetProfileAsync(userId);
            
            if (model == null)
                return NotFound();
            
            return View(model);
        }

        // POST: /Account/Profile
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileVm model, IFormFile? avatar)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            if (!ModelState.IsValid)
                return await ProfileErrorAsync(userId, model);

            try
            {
                // Upload avatar if provided
                if (avatar != null)
                {
                    var avatarPath = await _accountService.UploadAvatarAsync(userId, avatar);
                    model.AvatarUrl = avatarPath;
                }

                // Update profile
                var success = await _accountService.UpdateProfileAsync(userId, model);
                
                if (success)
                {
                    TempData["SuccessMessage"] = I18n.T(HttpContext, "profile.success");
                    return RedirectToAction(nameof(Profile));
                }

                ModelState.AddModelError("", I18n.T(HttpContext, "profile.err.updateFailed"));
            }
            catch (Exception ex)
            {
                if (ex is not InvalidOperationException)
                    HttpContext.RequestServices.GetRequiredService<ILogger<AccountController>>()
                        .LogError(ex, "Lưu hồ sơ tài khoản thất bại, user {UserId}", userId);
                // InvalidOperationException mang mã thông báo cho người dùng; lỗi khác không hiện chi tiết kỹ thuật
                ModelState.AddModelError("", I18n.T(HttpContext, ex is InvalidOperationException ? ex.Message : "profile.err.updateFailed"));
            }

            return await ProfileErrorAsync(userId, model);
        }

        // Hiện lại trang hồ sơ khi chưa lưu được: giữ giá trị vừa nhập, nạp lại phần không nằm trong form
        private async Task<IActionResult> ProfileErrorAsync(int userId, ProfileVm model)
        {
            var saved = await _accountService.GetProfileAsync(userId);
            if (saved == null) return NotFound();
            saved.FullName      = model.FullName;
            saved.Email         = model.Email;
            saved.AccountTypeId = model.AccountTypeId;
            saved.SoDinhDanh    = model.SoDinhDanh;
            return View(nameof(Profile), saved);
        }

        // GET: /Account/ChangePassword
        [Authorize]
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View();
        }

        // POST: /Account/ChangePassword
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordVm model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var userId = int.Parse(_userManager.GetUserId(User)!);

            try
            {
                var success = await _accountService.ChangePasswordAsync(userId, model);
                
                if (success)
                {
                    // Đổi mật khẩu đã tăng số phiên → cấp lại cookie mới cho phiên hiện tại
                    var user = await _userManager.FindByIdAsync(userId.ToString());
                    if (user != null) await _signInManager.RefreshSignInAsync(user);

                    await TechExchangeApp.Services.SystemLog.WriteAsync(HttpContext, TechExchangeApp.Services.SystemLog.Update, "Người dùng tự đổi mật khẩu");
                    TempData["SuccessMessage"] = I18n.T(HttpContext, "changepwd.success");
                    return RedirectToAction(nameof(Profile));
                }

                ModelState.AddModelError("", I18n.T(HttpContext, "changepwd.err.updateFailed"));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", I18n.T(HttpContext, ex.Message));
            }

            return View(model);
        }

        // POST: /Account/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout([FromServices] TechExchangeApp.Data.AppDbContext context,
            [FromServices] Microsoft.Extensions.Caching.Memory.IMemoryCache cache)
        {
            // Tăng số phiên để cookie cũ không dùng lại được sau khi đăng xuất (pentest 10/2026)
            if (int.TryParse(_userManager.GetUserId(User), out var userId))
            {
                await TechExchangeApp.Services.AccountLockGuard.RevokeSessionsAsync(context, cache, userId);
                await TechExchangeApp.Services.LoginAuditLog.WriteAsync(context, HttpContext, User.Identity?.Name, TechExchangeApp.Services.LoginAuditLog.EventLogout, "Đăng xuất");
            }

            await _signInManager.SignOutAsync();
            HttpContext.Session.Clear(); // Clear legacy session
            // Không dùng RedirectToAction("Index","Home"): route en_home khai báo trước nên sinh ra /en.
            // Đang ở trang tiếng Anh thì về /en, còn lại về trang chủ tiếng Việt.
            var referer = Request.Headers.Referer.ToString();
            var fromEn = Uri.TryCreate(referer, UriKind.Absolute, out var refUri)
                && (refUri.AbsolutePath == "/en" || refUri.AbsolutePath.StartsWith("/en/", StringComparison.OrdinalIgnoreCase));
            return LocalRedirect(fromEn ? "~/en" : "~/");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // ─── Quên mật khẩu (HSMT A.1.1) ────────────────────────────────────────
        // GET /quen-mat-khau, /en/forgot-password
        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordVm());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> ForgotPassword(ForgotPasswordVm model,
            [FromServices] TechExchangeApp.Services.IPasswordResetService passwordReset)
        {
            if (!ModelState.IsValid)
                return View(model);

            var isEn = LangHelper.IsEnglish(HttpContext);
            // Dựng link từ MainDomain cấu hình, không dùng Host header (tránh giả mạo link trong email)
            var origin = string.IsNullOrEmpty(_mainDomain) ? $"{Request.Scheme}://{Request.Host}" : _mainDomain;
            var resetUrlBase = origin + (isEn ? "/en/reset-password" : "/dat-lai-mat-khau");
            await passwordReset.RequestAsync(model.EmailOrUserName, resetUrlBase, isEn,
                HttpContext.Connection.RemoteIpAddress?.ToString());

            // Luôn cùng một thông báo, không tiết lộ tài khoản có tồn tại hay không
            ViewBag.Sent = true;
            return View(new ForgotPasswordVm());
        }

        // GET /dat-lai-mat-khau?token=..., /en/reset-password?token=...
        [HttpGet]
        public async Task<IActionResult> ResetPassword(string? token,
            [FromServices] TechExchangeApp.Services.IPasswordResetService passwordReset)
        {
            Response.Headers["Referrer-Policy"] = "no-referrer"; // không để token lọt qua Referer
            ViewBag.TokenValid = await passwordReset.ValidateAsync(token) != null;
            return View(new ResetPasswordVm { Token = token ?? "" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> ResetPassword(ResetPasswordVm model,
            [FromServices] TechExchangeApp.Services.IPasswordResetService passwordReset)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.TokenValid = await passwordReset.ValidateAsync(model.Token) != null;
                return View(model);
            }

            var resetUserId = await passwordReset.ValidateAsync(model.Token); // lấy trước, đặt lại xong thì token hết dùng được
            var ok = await passwordReset.ResetAsync(model.Token, model.NewPassword);
            if (!ok)
            {
                ViewBag.TokenValid = false;
                return View(model);
            }

            var resetUser = await _userManager.FindByIdAsync(resetUserId.ToString()!);
            await TechExchangeApp.Services.SystemLog.WriteAsync(HttpContext, TechExchangeApp.Services.SystemLog.Update,
                "Đặt lại mật khẩu qua email (quên mật khẩu)", userName: resetUser?.UserName);
            ViewBag.Done = true;
            return View(new ResetPasswordVm());
        }

        // ─── POST /Account/UpdatePhone (AJAX) ──────────────────────────────────
        [Authorize, HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> UpdatePhone([FromBody] UpdatePhoneDto dto)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            if (string.IsNullOrWhiteSpace(dto.Phone))
                return Json(new { success = false, message = I18n.T(HttpContext, "verify.phoneInvalid") });
            var ok = await _verify.UpdatePhoneAsync(userId, dto.Phone.Trim());
            return Json(new { success = ok, message = I18n.T(HttpContext, ok ? "verify.phoneUpdated" : "verify.updateFailed") });
        }

        // ─── POST /Account/SendEmailOtp (AJAX) ─────────────────────────────────
        [Authorize, HttpPost, IgnoreAntiforgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> SendEmailOtp()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var ok = await _verify.SendEmailOtpAsync(userId);
            return Json(new { success = ok, message = I18n.T(HttpContext, ok ? "verify.emailOtpSent" : "verify.emailOtpSendFailed") });
        }

        // ─── POST /Account/SendPhoneOtp (AJAX) ─────────────────────────────────
        [Authorize, HttpPost, IgnoreAntiforgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> SendPhoneOtp()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var ok = await _verify.SendPhoneOtpAsync(userId);
            return Json(new { success = ok, message = I18n.T(HttpContext, ok ? "verify.phoneOtpSent" : "verify.phoneOtpSendFailed") });
        }

        // ─── POST /Account/VerifyEmailOtp (AJAX) ───────────────────────────────
        [Authorize, HttpPost, IgnoreAntiforgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> VerifyEmailOtp([FromBody] OtpDto dto)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var (ok, msgKey) = await _verify.VerifyEmailOtpAsync(userId, dto.Otp);
            return Json(new { success = ok, message = I18n.T(HttpContext, msgKey) });
        }

        // ─── POST /Account/VerifyPhoneOtp (AJAX) ───────────────────────────────
        [Authorize, HttpPost, IgnoreAntiforgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")] // pentest 10/2026
        public async Task<IActionResult> VerifyPhoneOtp([FromBody] OtpDto dto)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var (ok, msgKey) = await _verify.VerifyPhoneOtpAsync(userId, dto.Otp);
            return Json(new { success = ok, message = I18n.T(HttpContext, msgKey) });
        }

        // ─── POST /Account/UploadDoc (form) ─────────────────────────────────────
        [Authorize, HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadDoc(int docType, IFormFile? docFile,
            [FromServices] IWebHostEnvironment env)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            if (docFile == null)
            {
                TempData["ErrorMessage"] = I18n.T(HttpContext, "verify.selectFileRequired");
                return RedirectToAction(nameof(Profile));
            }
            var (ok, msgKey) = await _verify.UploadDocAsync(userId, docType, docFile, env);
            var message = BuildDocUploadMessage(ok, msgKey, docType);
            if (ok) TempData["SuccessMessage"] = message;
            else    TempData["ErrorMessage"]   = message;
            return RedirectToAction(nameof(Profile));
        }

        // ─── POST /Account/UploadDocAjax (AJAX – used from Step 6) ──────────────
        [Authorize, HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> UploadDocAjax(int docType, IFormFile? docFile,
            [FromServices] IWebHostEnvironment env)
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            if (docFile == null)
                return Json(new { success = false, message = I18n.T(HttpContext, "verify.selectFileRequired") });
            var (ok, msgKey) = await _verify.UploadDocAsync(userId, docType, docFile, env);
            return Json(new { success = ok, message = BuildDocUploadMessage(ok, msgKey, docType) });
        }

        // Upload thành công trả về key rỗng; controller tự ghép "<nhãn loại giấy tờ> <hậu tố i18n>".
        private string BuildDocUploadMessage(bool ok, string msgKey, int docType)
        {
            if (!ok) return I18n.T(HttpContext, msgKey);
            var labelKey = docType == DocType.CccdFront ? "doc.cccdFront"
                         : docType == DocType.CccdBack  ? "doc.cccdBack"
                         : "doc.businessLicense";
            return $"✅ {I18n.T(HttpContext, labelKey)} {I18n.T(HttpContext, "doc.uploadedSuffix")}";
        }
    }
}

// ─── DTOs (file-level, outside namespace scope) ──────────────────────────────
public record UpdatePhoneDto(string Phone);
public record OtpDto(string Otp);
