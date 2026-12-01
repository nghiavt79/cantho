using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Helpers;
using TechExchangeApp.Localization;
using TechExchangeApp.ViewModel;

namespace TechExchangeApp.Controllers
{
    public class FeedbackController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly string _mainDomain;
        private readonly ILogger<FeedbackController> _logger;

        private const string CaptchaSessionKey = "MathCaptchaAnswer";

        // ===== GIỮ NGUYÊN LOGIC WEBFORMS =====
        private int SiteId => 1;
        private string DomainName => string.IsNullOrWhiteSpace(_mainDomain) ? "mekongx.vn" : new Uri(_mainDomain).Host;

        public FeedbackController(AppDbContext context, IConfiguration config, IOptions<AppSettings> appSettings, ILogger<FeedbackController> logger)
        {
            _context    = context;
            _config     = config;
            _mainDomain = appSettings.Value.MainDomain;
            _logger     = logger;
        }

        // ──────────────────────────────────────────────────────
        // GET: /lien-he
        // ──────────────────────────────────────────────────────
        [HttpGet]
        public IActionResult Index()
        {
            var vm = new FeedbackCreateViewModel();

            // ===== LOAD USER FROM SESSION =====
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId.HasValue)
            {
                var user = _context.Users.FirstOrDefault(x => x.Id == userId.Value);
                if (user != null)
                {
                    vm.FullName = user.FullName ?? "";
                    vm.Email    = user.Email    ?? "";
                }
            }

            // ===== LOAD MENU ID = 74 (chỉ có bản VI; EN dùng key i18n riêng ở view) =====
            var menu = _context.Menus.FirstOrDefault(x => x.MenuId == 74);
            if (menu != null)
            {
                vm.Title       = menu.Title;
                vm.Description = menu.Description;
            }

            // ===== SINH MATH CAPTCHA =====
            vm.CaptchaQuestion = GenerateCaptcha();

            return View("Index", vm);
        }

        // ──────────────────────────────────────────────────────
        // POST: /lien-he
        // ──────────────────────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Index(FeedbackCreateViewModel vm)
        {
            var isEn = LangHelper.IsEnglish(HttpContext);
            var backUrl = isEn ? "/en/contact" : "/lien-he";
            var lastPost   = HttpContext.Session.GetString("PostedFeedback");
            var settingTime = _config.GetValue<int>("SettingTimeUpdatePageView");

            // ===== VALIDATE MATH CAPTCHA (server-side) =====
            var correctAnswer = HttpContext.Session.GetString(CaptchaSessionKey);
            var userAnswer    = vm.CaptchaAnswer?.Trim() ?? "";

            if (string.IsNullOrEmpty(correctAnswer) || userAnswer != correctAnswer)
            {
                // Regenerate question for re-display
                vm.CaptchaQuestion = GenerateCaptcha();
                ModelState.AddModelError("CaptchaAnswer", I18n.T(HttpContext, "contact.err.captchaWrong"));
                LoadMenuDescription(vm);
                return View("Index", vm);
            }

            // ===== ĐỒNG Ý XỬ LÝ DỮ LIỆU CÁ NHÂN (L06) =====
            if (!vm.AgreeTerms)
            {
                vm.CaptchaQuestion = GenerateCaptcha();
                ModelState.AddModelError("AgreeTerms", isEn
                    ? "Please accept the personal data terms"
                    : "Vui lòng đồng ý điều khoản xử lý dữ liệu cá nhân");
                LoadMenuDescription(vm);
                return View("Index", vm);
            }

            // Xoá session answer sau khi dùng (one-time use)
            HttpContext.Session.Remove(CaptchaSessionKey);

            // ===== CHỐNG SPAM =====
            if (lastPost != null &&
                (DateTime.Now - DateTime.Parse(lastPost)).TotalSeconds < settingTime)
            {
                TempData["Alert"] = I18n.T(HttpContext, "contact.msg.tooSoon");

                return Redirect(backUrl);
            }

            try
            {
                var feedback = new Feedback
                {
                    FullName = vm.FullName,
                    Email    = vm.Email,
                    Address  = vm.Address,
                    Phone    = vm.Phone,
                    Title    = vm.Title,
                    Content  = vm.Content,
                    Created  = DateTime.Now,
                    StatusId = 2,
                    SiteId   = SiteId,
                    Domain   = DomainName
                };

                _context.Feedbacks.Add(feedback);
                _context.SaveChanges();

                // ===== SAVE POST TIME =====
                HttpContext.Session.SetString("PostedFeedback", DateTime.Now.ToString("O"));

                TempData["Alert"] = I18n.T(HttpContext, "contact.msg.success");

                return Redirect(backUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[FeedbackController] Lỗi khi lưu feedback: {Message}", ex.Message);

                TempData["Alert"] = I18n.T(HttpContext, "contact.msg.failed");

                return Redirect(backUrl);
            }
        }

        // ──────────────────────────────────────────────────────
        // Helper: sinh phép tính + lưu đáp án vào Session
        // ──────────────────────────────────────────────────────
        private string GenerateCaptcha()
        {
            var rng = new Random();
            int a = rng.Next(2, 12);
            int b = rng.Next(1, 10);

            // Quyết định phép tính: + hoặc - (đảm bảo kết quả không âm)
            bool useAdd = rng.Next(0, 2) == 0;

            int bigger  = Math.Max(a, b);
            int smaller = Math.Min(a, b);

            int answer;
            string question;

            if (useAdd)
            {
                answer   = a + b;
                question = $"{a} + {b}";
            }
            else
            {
                // Dùng bigger - smaller để luôn >= 0
                answer   = bigger - smaller;
                question = $"{bigger} - {smaller}";
            }

            HttpContext.Session.SetString(CaptchaSessionKey, answer.ToString());
            return question;
        }

        private void LoadMenuDescription(FeedbackCreateViewModel vm)
        {
            var menu = _context.Menus.FirstOrDefault(x => x.MenuId == 74);
            if (menu != null) vm.Description = menu.Description;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SubmitViolationReport(ViolationReportDto dto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dto.ViolationType) || string.IsNullOrWhiteSpace(dto.ReportContent))
                {
                    return Json(new { success = false, message = "Vui lòng nhập đầy đủ loại vi phạm và nội dung báo cáo." });
                }

                var userId = HttpContext.Session.GetInt32("UserId");
                if (!userId.HasValue &&
                    (string.IsNullOrWhiteSpace(dto.FullName) ||
                     (string.IsNullOrWhiteSpace(dto.Email) && string.IsNullOrWhiteSpace(dto.Phone))))
                {
                    return Json(new { success = false, message = "Vui lòng nhập họ tên và email hoặc số điện thoại." });
                }

                var settingTime = _config.GetValue<int>("SettingTimeUpdatePageView");
                if (settingTime <= 0) settingTime = 60;

                var lastPost = HttpContext.Session.GetString("PostedViolationReport");
                if (lastPost != null && DateTime.TryParse(lastPost, out var postedAt) &&
                    (DateTime.Now - postedAt).TotalSeconds < settingTime)
                {
                    return Json(new { success = false, message = $"Thao tác quá nhanh. Vui lòng đợi {settingTime} giây trước khi gửi tiếp." });
                }

                var content = new System.Text.StringBuilder();
                content.AppendLine("Loai phan anh: Bao cao vi pham");
                content.AppendLine($"Loai du lieu bi bao cao: {dto.TargetDataType}");
                if (!string.IsNullOrWhiteSpace(dto.TargetSubType))
                    content.AppendLine($"Phan loai du lieu: {dto.TargetSubType}");
                content.AppendLine($"ID du lieu: {dto.TargetId}");
                content.AppendLine($"Tieu de du lieu: {dto.TargetTitle}");
                content.AppendLine($"URL du lieu: {dto.TargetUrl}");
                content.AppendLine($"Loai vi pham: {dto.ViolationType}");
                content.AppendLine($"Nguoi bao cao: {dto.FullName}");
                content.AppendLine($"Email nguoi bao cao: {dto.Email}");
                content.AppendLine($"So dien thoai nguoi bao cao: {dto.Phone}");
                if (userId.HasValue)
                    content.AppendLine($"UserId nguoi bao cao: {userId.Value}");
                content.AppendLine($"Thoi gian gui: {DateTime.Now:yyyy-MM-dd HH:mm}");
                content.AppendLine();
                content.AppendLine("Noi dung bao cao:");
                content.AppendLine(System.Net.WebUtility.HtmlEncode(dto.ReportContent));

                var feedback = new Feedback
                {
                    FullName = dto.FullName,
                    Email = dto.Email,
                    Phone = dto.Phone,
                    Title = "Bao cao vi pham",
                    Content = content.ToString(),
                    Created = DateTime.Now,
                    StatusId = 2,
                    SiteId = SiteId,
                    Domain = DomainName
                };

                _context.Feedbacks.Add(feedback);
                _context.SaveChanges();

                HttpContext.Session.SetString("PostedViolationReport", DateTime.Now.ToString("O"));

                return Json(new { success = true, message = "Gửi báo cáo vi phạm thành công. Cảm ơn bạn đã đóng góp!" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Cannot save violation report.");
                return Json(new { success = false, message = "Có lỗi hệ thống xảy ra. Vui lòng thử lại sau." });
            }
        }
    }
}
