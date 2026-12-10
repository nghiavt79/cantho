using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddConsole();
    builder.Logging.AddDebug();
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(
            Path.Combine(builder.Environment.ContentRootPath, ".dev-data-protection-keys")));
}
var loginKeysSaved = builder.Environment.IsDevelopment()
    || TechExchangeApp.Infrastructure.LoginKeyStore.TryUse(builder.Services, builder.Environment.ContentRootPath);

// Ghi log hệ thống ra file theo ngày (logs/app-yyyyMMdd.log) – cung cấp cho đơn vị giám sát chất lượng dịch vụ
var fileLogOptions = builder.Configuration.GetSection("FileLogging").Get<TechExchangeApp.Infrastructure.Logging.FileLoggerOptions>()
    ?? new TechExchangeApp.Infrastructure.Logging.FileLoggerOptions();
if (fileLogOptions.Enabled)
{
    builder.Logging.AddProvider(new TechExchangeApp.Infrastructure.Logging.FileLoggerProvider(builder.Environment.ContentRootPath, fileLogOptions));
    // Không ghi từng câu lệnh SQL vào file (quá nhiều, có thể chứa dữ liệu) — chỉ ghi cảnh báo, lỗi của EF
    builder.Logging.AddFilter<TechExchangeApp.Infrastructure.Logging.FileLoggerProvider>("Microsoft.EntityFrameworkCore", LogLevel.Warning);
}

// Add services to the container.
// Pentest 10/2026: tạm khóa đăng nhập sai nhiều lần + giới hạn tần suất các thao tác xác thực
builder.Services.AddSingleton<TechExchangeApp.Services.LoginThrottle>();
builder.Services.AddSingleton<TechExchangeApp.Services.SiteVisitCounter>();
builder.Services.AddHostedService<TechExchangeApp.Services.SiteVisitFlushService>();
builder.Services.AddRateLimiter(options =>
{
    // Mỗi IP tối đa N lần/phút (mặc định 30, chỉnh bằng Security:AuthRateLimitPerMinute) cho đăng nhập,
    // đăng ký, quên/đặt lại mật khẩu và gửi/xác minh OTP qua email (tài khoản, thương lượng, ký số, nghiệm thu, MFA CMS)
    var authPermitPerMinute = builder.Configuration.GetValue("Security:AuthRateLimitPerMinute", 30);
    options.AddPolicy("auth", ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        {
            PermitLimit = authPermitPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    // Biểu mẫu tạo dữ liệu: nhà cung ứng, sản phẩm, nhu cầu, yêu cầu chuyển giao (L2-01); chỉnh bằng Security:FormRateLimitPerMinute
    var formPermitPerMinute = builder.Configuration.GetValue("Security:FormRateLimitPerMinute", 20);
    options.AddPolicy("forms", ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        {
            PermitLimit = formPermitPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (ctx, token) =>
    {
        const string msg = "Bạn thao tác quá nhanh. Vui lòng thử lại sau 1 phút.";
        ctx.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await ctx.HttpContext.Response.WriteAsync(
            System.Text.Json.JsonSerializer.Serialize(new { success = false, message = msg, errors = new[] { msg } }), token);
    };
});

builder.Services.AddControllersWithViews(options =>
{
    // Pentest 10/2026: kiểm tra nội dung mọi tệp tải lên (đuôi, chữ ký, JS trong PDF, macro Office)
    options.Filters.Add<TechExchangeApp.Filters.UploadValidationFilter>();
});
builder.Services.AddSignalR();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = System.IO.Compression.CompressionLevel.Fastest;
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = System.IO.Compression.CompressionLevel.Fastest;
});

// Increase form value limits for CKEditor content with embedded images
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.ValueLengthLimit = 50 * 1024 * 1024;   // 50 MB per value
    options.MultipartBodyLengthLimit = 50 * 1024 * 1024; // 50 MB total
});

// Increase Kestrel max request body size
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 50 * 1024 * 1024; // 50 MB
    options.AddServerHeader = false; // không lộ tên máy chủ web (HSMT 2.11)
});
builder.Services.AddMemoryCache();
builder.Services.AddScoped<TechExchangeApp.Services.Navigation.IHeaderMenuService, TechExchangeApp.Services.Navigation.HeaderMenuService>();
builder.Services.AddScoped<TechExchangeApp.Services.Localization.IUiTextService, TechExchangeApp.Services.Localization.UiTextService>();
builder.Services.AddScoped<TechExchangeApp.Services.IWorkflowService, TechExchangeApp.Services.WorkflowService>();
builder.Services.AddScoped<TechExchangeApp.Services.IWorkflowSlaService, TechExchangeApp.Services.WorkflowSlaService>();
builder.Services.AddScoped<TechExchangeApp.Services.INotificationQueueService, TechExchangeApp.Services.NotificationQueueService>();

// Cho phÃ©p láº¥y HttpContext trong Razor
builder.Services.AddHttpContextAccessor();

// --- Session cáº§n Ä‘Äƒng kÃ½ ---
builder.Services.AddDistributedMemoryCache(); // LÆ°u session trÃªn memory
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// ÄÄƒng kÃ½ DbContext
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlServerOptions => sqlServerOptions.UseCompatibilityLevel(120)
    )
);


// --- Configuration ---
builder.Services.Configure<TechExchangeApp.Helpers.AppSettings>(builder.Configuration.GetSection("AppSettings"));
builder.Services.Configure<TechExchangeApp.Configuration.SiteBrandingOptions>(builder.Configuration.GetSection(TechExchangeApp.Configuration.SiteBrandingOptions.SectionName));
builder.Services.Configure<TechExchangeApp.Configuration.FeatureFlags>(builder.Configuration.GetSection("FeatureFlags"));
builder.Services.Configure<TechExchangeApp.Configuration.DashboardJobOptions>(builder.Configuration.GetSection(TechExchangeApp.Configuration.DashboardJobOptions.SectionName));
builder.Services.Configure<TechExchangeApp.Configuration.OtpSettings>(builder.Configuration.GetSection(TechExchangeApp.Configuration.OtpSettings.SectionName));
builder.Services.Configure<TechExchangeApp.Configuration.AiChatOptions>(builder.Configuration.GetSection(TechExchangeApp.Configuration.AiChatOptions.SectionName));
// Số bước giao dịch hiển thị: đọc từ tham số hệ thống WORKFLOW_VISIBLE_STEPS (7/10/14), không còn để trong appsettings.json.
// Đăng ký theo từng request để đổi tham số trên CMS có hiệu lực ngay (tham số có bộ nhớ đệm 60 giây).
builder.Services.AddScoped<Microsoft.Extensions.Options.IOptions<TechExchangeApp.Configuration.WorkflowOptions>>(sp =>
    Microsoft.Extensions.Options.Options.Create(TechExchangeApp.Configuration.WorkflowOptions.FromParameters(
        sp.GetRequiredService<TechExchangeApp.Interfaces.ISystemParameterService>())));

// In-process memory cache (used by HomeAnalyticsService)
builder.Services.AddMemoryCache();
builder.Services.AddResponseCaching();

// --- Identity Configuration ---
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    // Configure Identity options
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequiredLength = 6;
    options.User.RequireUniqueEmail = false; 
    options.SignIn.RequireConfirmedAccount = false;
})
.AddSignInManager<SignInManager<ApplicationUser>>() // Add SignInManager for cookie handling
.AddClaimsPrincipalFactory<TechExchangeApp.Services.AppUserClaimsPrincipalFactory>() // ghi số phiên (sv) vào cookie
.AddUserStore<TechExchangeApp.Services.ApplicationUserStore>() // Use Custom Store
.AddDefaultTokenProviders();

// Add Authentication Cookie
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = IdentityConstants.ApplicationScheme;
    options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
})
.AddIdentityCookies();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/dang-nhap";
    options.LogoutPath = "/dang-ky"; // Or logout logic
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "TechExchangeApp.Identity";
    options.Cookie.HttpOnly = true;
    // Pentest 10/2026: rút từ 30 ngày xuống 8 giờ (gia hạn trượt khi còn thao tác)
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;

    // Tài khoản bị khóa trong CMS (Users.IsLocked) hoặc cookie đã đăng xuất / đổi mật khẩu
    // (sai số phiên) bị đăng xuất ở request kế tiếp
    options.Events.OnValidatePrincipal = TechExchangeApp.Services.AccountLockGuard.ValidatePrincipalAsync;

    // For AJAX/fetch requests and /api/*: return 401 JSON instead of redirecting to login page
    options.Events.OnRedirectToLogin = ctx =>
    {
        var isAjax = ctx.Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                  || ctx.Request.Headers["Accept"].ToString().Contains("application/json")
                  || ctx.Request.Path.StartsWithSegments("/api");
        if (isAjax)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            ctx.Response.ContentType = "application/json";
            return ctx.Response.WriteAsync("{\"success\":false,\"message\":\"Unauthorized\"}");
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// --- CMS Authorization ---
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("CmsAccess", policy =>
        policy.Requirements.Add(new TechExchangeApp.Authorization.CmsAdminRequirement()));
});
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, TechExchangeApp.Authorization.CmsAdminHandler>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.ICmsAccessService, TechExchangeApp.Services.CmsAccessService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.ICntbMasterService, TechExchangeApp.Services.CntbMasterService>();

// --- Services ---
builder.Services.AddScoped<TechExchangeApp.Services.IExcelExportService, TechExchangeApp.Services.ExcelExportService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IProductService, TechExchangeApp.Services.ProductService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IDashboardService, TechExchangeApp.Services.DashboardService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IAdminDashboardService, TechExchangeApp.Services.AdminDashboardService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IHomeAnalyticsService, TechExchangeApp.Services.HomeAnalyticsService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IAccountService, TechExchangeApp.Services.AccountService>();
builder.Services.AddScoped<TechExchangeApp.Services.IPasswordResetService, TechExchangeApp.Services.PasswordResetService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IProjectService, TechExchangeApp.Services.ProjectService>();

// Chat System
builder.Services.AddScoped<TechExchangeApp.Interfaces.IChatService, TechExchangeApp.Services.ChatService>();
builder.Services.AddScoped<TechExchangeApp.Services.IAiChatService, TechExchangeApp.Services.AiChatService>();
builder.Services.AddSingleton<TechExchangeApp.Services.IHomeCacheSignal, TechExchangeApp.Services.HomeCacheSignal>();
builder.Services.AddScoped<TechExchangeApp.Services.IAiKnowledgeService, TechExchangeApp.Services.AiKnowledgeService>();
builder.Services.AddScoped<TechExchangeApp.Services.IAiFeedbackService, TechExchangeApp.Services.AiFeedbackService>();
builder.Services.AddHttpClient<TechExchangeApp.Services.IOpenAiClientService, TechExchangeApp.Services.OpenAiClientService>();

// Generic Entity Action Engine
builder.Services.AddScoped<TechExchangeApp.Services.IEntityOwnershipResolver, TechExchangeApp.Services.EntityOwnershipResolver>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IEntityActionService, TechExchangeApp.Services.EntityActionService>();

// E-Sign Services
builder.Services.AddScoped<TechExchangeApp.Interfaces.IESignGateway, TechExchangeApp.Services.ESignGateway>();

// Permission System
builder.Services.AddScoped<TechExchangeApp.Interfaces.IPermissionService, TechExchangeApp.Services.PermissionService>();

// Seller Workflow Services
builder.Services.AddScoped<TechExchangeApp.Interfaces.IInvitationService, TechExchangeApp.Services.InvitationService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IProposalService, TechExchangeApp.Services.ProposalService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.ISelectionService, TechExchangeApp.Services.SelectionService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IScoringService, TechExchangeApp.Services.ScoringService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IProjectMemberService, TechExchangeApp.Services.ProjectMemberService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IOtpEmailService, TechExchangeApp.Services.OtpEmailService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.ILegalReviewService, TechExchangeApp.Services.LegalReviewService>();

// Step 6+7: Contract & Digital Signing Services
builder.Services.AddScoped<TechExchangeApp.Interfaces.IHashService,              TechExchangeApp.Services.HashService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IContractAuditService,     TechExchangeApp.Services.ContractAuditService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IContractApprovalService,  TechExchangeApp.Services.ContractApprovalService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IContractService,          TechExchangeApp.Services.ContractService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IContractSigningService,   TechExchangeApp.Services.ContractSigningService>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IVerificationService,      TechExchangeApp.Services.VerificationService>();
builder.Services.AddScoped<TechExchangeApp.Services.PdfSigningService>();  // iText7 visible signature embedding
builder.Services.AddScoped<TechExchangeApp.Services.HtmlToPdfService>();
builder.Services.AddScoped<TechExchangeApp.Services.ReportPdfService>();   // Xuất PDF báo cáo dạng bảng (HSMT nhóm 12)   // iText7 HTMLâ†’PDF for contracts without uploaded file

// CA signing provider adapters (resolved by name via factory)
builder.Services.AddScoped<TechExchangeApp.Interfaces.ISigningProvider, TechExchangeApp.Services.Signing.VnptSigningProvider>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.ISigningProvider, TechExchangeApp.Services.Signing.FptSigningProvider>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.ISigningProvider, TechExchangeApp.Services.Signing.ViettelSigningProvider>();
builder.Services.AddScoped<TechExchangeApp.Services.ISigningProviderFactory, TechExchangeApp.Services.SigningProviderFactory>();
builder.Services.AddHttpClient(); // IHttpClientFactory for CA provider adapters (stub auto-callback, real API calls)

// eContract MobiFone: tự xử lý chuyển hướng để kiểm host khi tải PDF
builder.Services.AddHttpClient<TechExchangeApp.Services.EContracts.IEContractClient, TechExchangeApp.Services.EContracts.EContractClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<TechExchangeApp.Services.EContracts.ISignaturePlacementService, TechExchangeApp.Services.EContracts.SignaturePlacementService>();
builder.Services.AddScoped<TechExchangeApp.Services.EContracts.IEContractSigningService, TechExchangeApp.Services.EContracts.EContractSigningService>();
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.EContractSyncBackgroundService>();


// --- AI Semantic Matching Services ---
builder.Services.AddMemoryCache();

// Infrastructure layer
builder.Services.AddHttpClient<TechExchangeApp.Infrastructure.AI.IEmbeddingService, TechExchangeApp.Infrastructure.AI.OpenAIEmbeddingService>();
builder.Services.AddScoped<TechExchangeApp.Infrastructure.Repositories.IEmbeddingRepository, TechExchangeApp.Infrastructure.Repositories.EmbeddingRepository>();
builder.Services.AddScoped<TechExchangeApp.Infrastructure.Repositories.ISearchLogRepository, TechExchangeApp.Infrastructure.Repositories.SearchLogRepository>();

// Application layer
builder.Services.AddScoped<TechExchangeApp.Application.Services.IAISupplierMatchingService, TechExchangeApp.Application.Services.AISupplierMatchingService>();
builder.Services.AddScoped<TechExchangeApp.Application.Services.IProductEmbeddingService, TechExchangeApp.Application.Services.ProductEmbeddingService>();
builder.Services.AddScoped<TechExchangeApp.Application.Services.ISearchService, TechExchangeApp.Application.Services.SearchService>();

// Background service
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.ProductEmbeddingUpdaterService>();

// --- Notification System ---
builder.Services.AddScoped<TechExchangeApp.Interfaces.ISystemParameterService, TechExchangeApp.Services.SystemParameterService>();
builder.Services.AddScoped<TechExchangeApp.Services.Translation.ITranslationServiceFactory, TechExchangeApp.Services.Translation.TranslationServiceFactory>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.IEmailSender, TechExchangeApp.Services.GmailEmailSender>();
// SMS: SMS_PROVIDER = SOUTHTELECOM gửi thật, giá trị khác chỉ ghi log
builder.Services.AddScoped<TechExchangeApp.Services.StubSmsSender>();
builder.Services.AddScoped<TechExchangeApp.Services.SouthTelecomSmsSender>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.ISmsSender, TechExchangeApp.Services.SmsSenderRouter>();
builder.Services.AddScoped<TechExchangeApp.Interfaces.INotificationProcessor, TechExchangeApp.Services.NotificationProcessor>();
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.NotificationWorker>();
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.DashboardBackgroundService>();

// --- Cảnh báo sản phẩm trùng lặp / quá hạn (HSMT A.8.2) ---
builder.Services.AddScoped<TechExchangeApp.Services.IProductWarningScanner, TechExchangeApp.Services.ProductWarningScanner>();
builder.Services.AddScoped<TechExchangeApp.Services.ICommentService, TechExchangeApp.Services.CommentService>();

// --- Xác thực lớp 2 khi vào CMS (HSMT 2.11), bật bằng tham số CMS_MFA_ENABLED ---
builder.Services.AddSingleton<TechExchangeApp.Services.CmsMfaService>();

// --- Nhà cung cấp: hạng, gói gian hàng, thu chi (HSMT Đợt 4) ---
builder.Services.AddScoped<TechExchangeApp.Services.ISupplierStoreService, TechExchangeApp.Services.SupplierStoreService>();

// --- Sự kiện: đăng ký, nhắc lịch, gian hàng (HSMT Đợt 3) ---
builder.Services.AddScoped<TechExchangeApp.Services.IEventService, TechExchangeApp.Services.EventService>();
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.EventReminderBackgroundService>();
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.WorkflowSlaReminderBackgroundService>();
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.AiChatRetentionBackgroundService>();
builder.Services.AddHostedService<TechExchangeApp.BackgroundServices.ProductWarningBackgroundService>();

// --- Tài liệu API (HSMT 2.3, 2.4) — chỉ các endpoint /api/*, xem tại /swagger (cần quyền CMS) ---
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "API Sàn giao dịch công nghệ thành phố Cần Thơ",
        Version = "v1",
        Description = "Các giao diện tích hợp dạng JSON của hệ thống."
    });
    c.DocInclusionPredicate((_, api) =>
        api.RelativePath != null && api.RelativePath.StartsWith("api/", StringComparison.OrdinalIgnoreCase));
    c.CustomSchemaIds(t => t.FullName);
    var xmlPath = Path.Combine(AppContext.BaseDirectory, "TechExchangeApp.xml");
    if (File.Exists(xmlPath)) c.IncludeXmlComments(xmlPath);
});

// --- Health check (HSMT 2.2) — /health cho công cụ giám sát uptime ---
builder.Services.AddHealthChecks()
    .AddCheck<TechExchangeApp.Infrastructure.Health.SqlServerHealthCheck>("database")
    .AddCheck<TechExchangeApp.Infrastructure.Health.DiskSpaceHealthCheck>("disk")
    .AddCheck<TechExchangeApp.Infrastructure.Health.NotificationQueueHealthCheck>("notification-queue");


var app = builder.Build();
if (!loginKeysSaved)
    app.Logger.LogWarning("Không ghi được App_Data/keys: khởi động lại app pool có thể làm mọi người dùng bị đăng xuất.");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    // Pentest 10/2026: không hiển thị trang lỗi chi tiết ASP.NET Core trên production
    app.UseExceptionHandler("/Errors/500");
    app.UseHsts();
}

app.UseHttpsRedirection();

// --- Header bảo mật (HSMT 2.11) cho mọi phản hồi, kể cả tệp tĩnh ---
// CSP chỉ giới hạn nhúng trang / plugin / base vì site dùng nhiều script nội tuyến và CDN.
// Permissions-Policy cho phép micro (tìm kiếm giọng nói) trên chính site.
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "SAMEORIGIN";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Permissions-Policy"] = "camera=(), geolocation=(), payment=(), microphone=(self)";
    h["Content-Security-Policy"] = "frame-ancestors 'self'; object-src 'none'; base-uri 'self'";
    await next();
});
app.UseResponseCompression();
// HSMT A.8.5: ghi nhật ký tải tệp hồ sơ giao dịch (đặt trước UseStaticFiles)
app.UseMiddleware<TechExchangeApp.Infrastructure.DownloadAuditMiddleware>();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        const int cacheSeconds = 60 * 60 * 24 * 30;
        ctx.Context.Response.Headers.CacheControl = $"public,max-age={cacheSeconds}";

        // Pentest 10/2026: tệp người dùng tải lên không phải ảnh/PDF/video → buộc tải xuống,
        // không cho trình duyệt mở trực tiếp (chặn HTML/SVG/tài liệu chứa mã chạy trên domain của Sàn)
        if ((ctx.Context.Request.Path.StartsWithSegments("/uploads", StringComparison.OrdinalIgnoreCase)
             || ctx.Context.Request.Path.StartsWithSegments("/upload", StringComparison.OrdinalIgnoreCase))
            && !TechExchangeApp.Services.UploadFileGuard.IsInlineSafe(Path.GetExtension(ctx.File.Name)))
        {
            ctx.Context.Response.Headers.ContentDisposition = "attachment";
        }
    }
});
app.UseStatusCodePagesWithReExecute("/Errors/{0}");

// Đếm lượt truy cập toàn Sàn (số liệu Báo cáo Mẫu số 2) — chỉ trang HTML trả về thành công
app.Use(async (ctx, next) =>
{
    await next();
    if (TechExchangeApp.Services.SiteVisitCounter.ShouldCount(ctx))
        ctx.RequestServices.GetRequiredService<TechExchangeApp.Services.SiteVisitCounter>().Record(ctx);
});

// --- Äa ngÃ´n ngá»¯: gáº¯n cá» ngÃ´n ngá»¯ theo tiá»n tá»‘ "/en" (pháº£i náº±m TRÆ¯á»šC UseRouting) ---
// KHÃ”NG cáº¯t path â€” URL tiáº¿ng Anh lÃ  route riÃªng vá»›i segment tiáº¿ng Anh (vd /en/news-event).
// Controller Ä‘á»c cá» nÃ y (LangHelper) Ä‘á»ƒ lá»c LanguageId = 2.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? "";
    var isEnPrefix = path.Equals("/en", StringComparison.OrdinalIgnoreCase)
                     || path.StartsWith("/en/", StringComparison.OrdinalIgnoreCase);

    // Workspace (sau [Authorize]) không có URL /en riêng nên đổi ngôn ngữ bằng cookie
    // "site_lang" (do LanguageController đặt). Chỉ áp dụng cho path trong allowlist
    // => site công khai và /cms không bị cookie tác động.
    var isWorkspaceEn = !isEnPrefix
                        && TechExchangeApp.Helpers.LangHelper.IsLocalizedWorkspacePath(ctx.Request.Path)
                        && ctx.Request.Cookies["site_lang"] == "en";

    ctx.Items["Lang"] = (isEnPrefix || isWorkspaceEn) ? "en" : "vi";
    await next();
});

app.UseRouting();
app.UseRateLimiter(); // pentest 10/2026 — chính sách "auth" gắn trên các action xác thực

// --- Báº¯t buá»™c: UseSession pháº£i náº±m á»Ÿ Ä‘Ã¢y ---
app.UseSession();

// Authentication & Authorization
app.UseAuthentication();
app.UseAuthorization();

// Xác thực lớp 2 (OTP email) cho tài khoản quản trị trước khi vào /cms — chỉ khi CMS_MFA_ENABLED = 1
app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/cms"), cmsApp =>
{
    cmsApp.Use(async (ctx, next) =>
    {
        if (ctx.User.Identity?.IsAuthenticated == true)
        {
            var sp = ctx.RequestServices;
            var enabled = await sp.GetRequiredService<TechExchangeApp.Interfaces.ISystemParameterService>()
                .GetBoolAsync(TechExchangeApp.Services.CmsMfaService.EnabledParam, false);
            var uid = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (enabled && ctx.Session.GetString(TechExchangeApp.Services.CmsMfaService.SessionKey) != uid)
            {
                var authz = sp.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
                // Chỉ hỏi mã với người có quyền CMS; người không có quyền để policy CmsAccess từ chối như cũ
                if ((await Microsoft.AspNetCore.Authorization.AuthorizationServiceExtensions.AuthorizeAsync(authz, ctx.User, "CmsAccess")).Succeeded)
                {
                    var isAjax = ctx.Request.Headers["X-Requested-With"] == "XMLHttpRequest";
                    if (isAjax || !HttpMethods.IsGet(ctx.Request.Method))
                    {
                        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return;
                    }
                    ctx.Response.Redirect("/cms-xac-thuc?returnUrl=" + Uri.EscapeDataString(ctx.Request.Path + ctx.Request.QueryString));
                    return;
                }
            }
        }
        await next();
    });
    // Tài khoản chỉ xem (đơn vị giám sát): chặn thêm, sửa, xóa trong CMS
    cmsApp.UseMiddleware<TechExchangeApp.Infrastructure.CmsReadOnlyMiddleware>();
});

// Swagger chỉ mở cho tài khoản có quyền CMS
app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/swagger"), swaggerApp =>
{
    swaggerApp.Use(async (ctx, next) =>
    {
        var authz = ctx.RequestServices.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
        if (ctx.User.Identity?.IsAuthenticated != true
            || !(await Microsoft.AspNetCore.Authorization.AuthorizationServiceExtensions.AuthorizeAsync(authz, ctx.User, "CmsAccess")).Succeeded)
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next();
    });
});
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "v1");
    c.DocumentTitle = "API – Sàn giao dịch công nghệ Cần Thơ";
});

app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = TechExchangeApp.Infrastructure.Health.HealthResponseWriter.WriteAsync
});

// SignalR Hub
app.MapHub<TechExchangeApp.Hubs.NotificationHub>("/notificationHub");


// --- CMS Area Route (MUST be before all other routes) ---
app.MapAreaControllerRoute(
    name: "cms",
    areaName: "Cms",
    pattern: "cms/{controller=Dashboard}/{action=Index}/{id?}"
);

// --- English Routes (site tiáº¿ng Anh, segment tiáº¿ng Anh; middleware gáº¯n cá» Lang=en) ---
// NhÃ¢n ra loáº¡i khÃ¡c = thÃªm route en/... tÆ°Æ¡ng á»©ng, trá» vá» Ä‘Ãºng Controller/Action.
app.MapControllerRoute(
    name: "en_home",
    pattern: "en",
    defaults: new { controller = "Home", action = "Index" }
);
app.MapControllerRoute(
    name: "en_news_category",
    pattern: "en/news-event",
    defaults: new { controller = "News", action = "Category", menuId = 62 } // 62 = menu EN "News & Events" (khớp Contents.MenuId thật)
);
app.MapControllerRoute(
    name: "en_news_detail",
    pattern: "en/news-event/{queryString}-{id:long}",
    defaults: new { controller = "News", action = "Detail", menuId = 62 }
);
app.MapControllerRoute(
    name: "en_about",
    pattern: "en/about",
    defaults: new { controller = "Menu", action = "Detail", menuId = 56 } // 56 = menu EN "Introduction" (Giá»›i thiá»‡u)
);
app.MapControllerRoute(
    name: "en_contact",
    pattern: "en/contact",
    defaults: new { controller = "Feedback", action = "Index" }
);
// URL tiáº¿ng Anh cho 4 má»¥c header cÃ²n láº¡i â€” trá» vá» Ä‘Ãºng Controller/Action tiáº¿ng Viá»‡t,
// middleware Ä‘Ã£ gáº¯n Lang=en nÃªn header + nhÃ£n hiá»ƒn thá»‹ tiáº¿ng Anh.
app.MapControllerRoute(
    name: "en_products",
    pattern: "en/products",
    defaults: new { controller = "Product", action = "TatCaSanPham" }
);
app.MapControllerRoute(
    name: "en_products_tech",
    pattern: "en/technologies",
    defaults: new { controller = "Product", action = "CongNghe" }
);
app.MapControllerRoute(
    name: "en_products_equipment",
    pattern: "en/equipment",
    defaults: new { controller = "Product", action = "ThietBi" }
);
app.MapControllerRoute(
    name: "en_products_ip",
    pattern: "en/intellectual-property",
    defaults: new { controller = "Product", action = "TaiSanTriTue" }
);
app.MapControllerRoute(
    name: "en_product_category",
    pattern: "en/products/category/{slug}-{cateId:int}",
    defaults: new { controller = "Product", action = "ProductByCate" }
);
app.MapControllerRoute(
    name: "en_product_detail",
    pattern: "en/products/{slug}-{id:int}",
    defaults: new { controller = "Product", action = "Detail" }
);
app.MapControllerRoute(
    name: "en_experts",
    pattern: "en/experts",
    defaults: new { controller = "ChuyenGia", action = "Index" }
);
app.MapControllerRoute(
    name: "en_expert_detail",
    pattern: "en/experts/{slug}-{id:int}",
    defaults: new { controller = "ChuyenGia", action = "Detail" }
);
app.MapControllerRoute(
    name: "en_suppliers",
    pattern: "en/suppliers",
    defaults: new { controller = "NhaCungUng", action = "Index" }
);
app.MapControllerRoute(
    name: "en_supplier_detail",
    pattern: "en/suppliers/{slug}-{id:int}",
    defaults: new { controller = "NhaCungUng", action = "Detail" }
);
// LÆ°u Ã½: DichVuTuVan dÃ¹ng attribute routing, nÃªn URL EN cá»§a nÃ³ khai bÃ¡o báº±ng
// [HttpGet("en/services...")] ngay trÃªn action (khÃ´ng map Ä‘Æ°á»£c qua conventional route).
app.MapControllerRoute(
    name: "en_technology_demand",
    pattern: "en/technology-demand",
    defaults: new { controller = "Nhucaucongnghe", action = "CateTechNeeds", menuId = 67 }
);
app.MapControllerRoute(
    name: "en_technology_demand_detail",
    pattern: "en/technology-demand/{slug}-{id:int}",
    defaults: new { controller = "Nhucaucongnghe", action = "Detail" }
);
app.MapControllerRoute(
    name: "en_ocop",
    pattern: "en/ocop",
    defaults: new { controller = "Ocop", action = "Index" }
);
app.MapControllerRoute(
    name: "en_ocop_detail",
    pattern: "en/ocop/{slug}-{id:int}",
    defaults: new { controller = "Ocop", action = "Detail" }
);
// TÃ¬m kiáº¿m tiáº¿ng Anh: /en/search -> Search.Index (middleware gáº¯n Lang=en).
app.MapControllerRoute(
    name: "en_search",
    pattern: "en/search",
    defaults: new { controller = "Search", action = "Index" }
);
// AJAX partial (đổi tab lọc/sắp xếp/phân trang) cho trang search tiếng Anh — bắt buộc có
// prefix /en/ để middleware gắn Lang=en, nếu không kết quả AJAX sẽ trả về tiếng Việt.
app.MapControllerRoute(
    name: "en_search_results_partial",
    pattern: "en/search/results-partial",
    defaults: new { controller = "Search", action = "ResultsPartial" }
);
// Trang ná»™i dung menu tiáº¿ng Anh (Ä‘á»™ng): /en/page/{slug}-{menuId}. slug chá»‰ Ä‘á»ƒ Ä‘áº¹p URL.
app.MapControllerRoute(
    name: "en_menu_detail",
    pattern: "en/page/{slug}-{menuId:int}",
    defaults: new { controller = "Menu", action = "Detail" }
);

// --- Custom Routes (Moved from Controllers) ---

// 1. Product Routes â€” each URL maps to its own dedicated action
app.MapControllerRoute(
    name: "product_tat_ca",
    pattern: "san-pham",
    defaults: new { controller = "Product", action = "TatCaSanPham" }
);

app.MapControllerRoute(
    name: "product_cong_nghe",
    pattern: "cong-nghe",
    defaults: new { controller = "Product", action = "CongNghe" }
);

app.MapControllerRoute(
    name: "product_thiet_bi",
    pattern: "thiet-bi",
    defaults: new { controller = "Product", action = "ThietBi" }
);

app.MapControllerRoute(
    name: "product_sp_tri_tue",
    pattern: "tai-san-tri-tue",
    defaults: new { controller = "Product", action = "TaiSanTriTue" }
);


app.MapControllerRoute(
    name: "product_detail",
    pattern: "san-pham/chi-tiet/{slug}-{id:int}",
    defaults: new { controller = "Product", action = "Detail" }
);

// Legacy URL â€” 301-redirects to the new san-pham/chi-tiet/... route to preserve SEO/bookmarks
app.MapControllerRoute(
    name: "product_detail_legacy",
    pattern: "{menu:int}-cong-nghe-thiet-bi/{typeId:int}/{slug}-{id:int}",
    defaults: new { controller = "Product", action = "DetailLegacyRedirect" }
);

app.MapControllerRoute(
    name: "product_category",
    pattern: "san-pham/{slug}-{cateId:int}",
    defaults: new { controller = "Product", action = "ProductByCate" }
);

app.MapControllerRoute(
    name: "product_add_cart",
    pattern: "cart/add/{id:int}",
    defaults: new { controller = "Product", action = "AddToCart" }
);

app.MapControllerRoute(
    name: "ocop_index",
    pattern: "ocop",
    defaults: new { controller = "Ocop", action = "Index" }
);

app.MapControllerRoute(
    name: "ocop_detail",
    pattern: "ocop/{slug}-{id:int}",
    defaults: new { controller = "Ocop", action = "Detail" }
);

// 2. TimKiemDoiTac Routes
app.MapControllerRoute(
    name: "tkdt_index_clean",
    pattern: "tim-kiem-doi-tac",
    defaults: new { controller = "TimKiemDoiTac", action = "Index" }
);

app.MapControllerRoute(
    name: "tkdt_index",
    pattern: "tim-kiem-doi-tac-11",
    defaults: new { controller = "TimKiemDoiTac", action = "Index" }
);

app.MapControllerRoute(
    name: "tkdt_detail",
    pattern: "11-tim-kiem-doi-tac/{slug}-{id}",
    defaults: new { controller = "TimKiemDoiTac", action = "Detail" }
);

app.MapControllerRoute(
    name: "tkdt_category",
    pattern: "11-ds-tim-kiem-doi-tac/{slug}-{cateId}",
    defaults: new { controller = "TimKiemDoiTac", action = "List" }
);

// 3. TiemLucKHCN Routes
app.MapControllerRoute(
    name: "tiemluc_index",
    pattern: "tiem-luc-KHCN",
    defaults: new { controller = "TiemLucKHCN", action = "Index" }
);

// 4. NhuCauCongNghe Routes
app.MapControllerRoute(
    name: "nhucau_tim_mua",
    pattern: "tim-mua-cong-nghe",
    defaults: new { controller = "Nhucaucongnghe", action = "CateTechNeeds", menuId = 67 }
);

app.MapControllerRoute(
    name: "nhucau_dang",
    pattern: "yeu-cau-cong-nghe-67",
    defaults: new { controller = "Nhucaucongnghe", action = "CateTechNeeds", menuId = 67 }
);

app.MapControllerRoute(
    name: "nhucau_detail",
    pattern: "tim-mua-cong-nghe/{slug}-{id:int}",
    defaults: new { controller = "Nhucaucongnghe", action = "Detail" }
);

// Giá»¯ URL cÅ© {menuId}/yeu-cau/{slug}-{id} â†’ 301 redirect sang route má»›i
app.MapControllerRoute(
    name: "nhucau_detail_legacy",
    pattern: "{menuId:int}/yeu-cau/{slug}-{id:int}",
    defaults: new { controller = "Nhucaucongnghe", action = "DetailLegacyRedirect" }
);

// 5. News Routes

// Pretty URL cho danh má»¥c "Tin tá»©c" (menuId=44): /tin-su-kien (khÃ´ng cÃ²n háº­u tá»‘ -44)
app.MapControllerRoute(
    name: "news_menu_tinsukien",
    pattern: "tin-su-kien",
    defaults: new { controller = "News", action = "Category", menuId = 44 }
);

app.MapControllerRoute(
    name: "news_menu",
    pattern: "{queryString:regex(^(tin-su-kien|hoi-thao-trinh-dien-cong-nghe|bao-cao-phan-tich-xu-huong-cong-nghe|giai-phap-cong-nghe|mo-hinh-cong-nghe)$)}-{menuId:int}",
    defaults: new { controller = "News", action = "Category" }
);

// Pretty URL cho tin tá»©c thuá»™c menuId=44 ("Tin tá»©c"): /tin-tuc-su-kien/{slug}-{id}
// menuId=44 Ä‘Æ°á»£c cáº¥p qua route default (khÃ´ng náº±m trÃªn URL) nÃªn
// NewsController.Detail nháº­n menuId=44 y há»‡t nhÆ° route sá»‘ cÅ©.
app.MapControllerRoute(
    name: "news_detail_tintuc",
    pattern: "tin-tuc-su-kien/{queryString}-{id:long}",
    defaults: new { controller = "News", action = "Detail", menuId = 44 }
);

app.MapControllerRoute(
    name: "news_detail",
    pattern: "{menuId:int}/{queryString}-{id:long}",
    defaults: new { controller = "News", action = "Detail" }
);

// 6. Menus Routes (Gioi thieu, quy dinh)
app.MapControllerRoute(
    name: "menu_detail",
    pattern: "{queryString:regex(^gioi-thieu-chung|quy-dinh-chung$)}-{menuId:int}",
    defaults: new { controller = "Menu", action = "Detail" }
);
// Trang ná»™i dung menu tiáº¿ng Viá»‡t (Ä‘á»™ng): /trang/{slug}-{menuId}. slug chá»‰ Ä‘á»ƒ Ä‘áº¹p URL.
app.MapControllerRoute(
    name: "menu_detail_dynamic",
    pattern: "trang/{slug}-{menuId:int}",
    defaults: new { controller = "Menu", action = "Detail" }
);

// 7. Forum Routes
app.MapControllerRoute(
    name: "forum_index",
    pattern: "thao-luan",
    defaults: new { controller = "Forum", action = "Index" }
);

app.MapControllerRoute(
    name: "forum_detail",
    pattern: "chi-tiet-thao-luan-{id}",
    defaults: new { controller = "Forum", action = "Detail" }
);

app.MapControllerRoute(
    name: "forum_category",
    pattern: "thao-luan-{linhvuc:int}-{parentid:int}",
    defaults: new { controller = "Forum", action = "Index" }
);

app.MapControllerRoute(
    name: "feedback_index",
    pattern: "lien-he",
    defaults: new { controller = "Feedback", action = "Index" }
);

// Giá»¯ URL cÅ© /lien-he-74 â†’ 301 redirect sang /lien-he (SEO/bookmark)
app.MapGet("lien-he-74", ctx =>
{
    ctx.Response.Redirect("/lien-he", permanent: true);
    return Task.CompletedTask;
});

// 8. Auth Routes
app.MapControllerRoute(
    name: "login_page",
    pattern: "dang-nhap",
    defaults: new { controller = "Account", action = "Login" }
);

app.MapControllerRoute(
    name: "register_page",
    pattern: "dang-ky",
    defaults: new { controller = "Account", action = "Register" }
);

app.MapControllerRoute(
    name: "en_login_page",
    pattern: "en/login",
    defaults: new { controller = "Account", action = "Login" }
);

app.MapControllerRoute(
    name: "en_register_page",
    pattern: "en/register",
    defaults: new { controller = "Account", action = "Register" }
);

// Bình luận (HSMT B.3.5) — bản /en/ để thông báo lỗi trả về tiếng Anh
app.MapControllerRoute(
    name: "en_comment",
    pattern: "en/comment/{action}",
    defaults: new { controller = "Comment" }
);

// Biểu mẫu động (HSMT A.7.2, B.1.6)
app.MapControllerRoute(
    name: "dynamic_form",
    pattern: "bieu-mau/{slug}",
    defaults: new { controller = "Form", action = "Index" }
);
app.MapControllerRoute(
    name: "en_dynamic_form",
    pattern: "en/form/{slug}",
    defaults: new { controller = "Form", action = "Index" }
);

// Sự kiện (HSMT Đợt 3): thao tác AJAX bản /en/ và trang vé
app.MapControllerRoute(
    name: "en_event",
    pattern: "en/event/{action}",
    defaults: new { controller = "Event" }
);
app.MapControllerRoute(
    name: "event_ticket",
    pattern: "su-kien/ve/{code}",
    defaults: new { controller = "Event", action = "Ticket" }
);
app.MapControllerRoute(
    name: "en_event_ticket",
    pattern: "en/event/ticket/{code}",
    defaults: new { controller = "Event", action = "Ticket" }
);

// Bài viết nhà cung cấp gửi duyệt (HSMT A.2.8)
app.MapControllerRoute(
    name: "bai_viet_cua_toi",
    pattern: "bai-viet-cua-toi",
    defaults: new { controller = "BaiVietCuaToi", action = "Index" }
);
app.MapControllerRoute(
    name: "bai_viet_cua_toi_soan",
    pattern: "bai-viet-cua-toi/soan",
    defaults: new { controller = "BaiVietCuaToi", action = "Form" }
);

// Xác thực lớp 2 vào CMS (HSMT 2.11)
app.MapControllerRoute(name: "cms_mfa", pattern: "cms-xac-thuc", defaults: new { controller = "CmsMfa", action = "Index" });
app.MapControllerRoute(name: "cms_mfa_send", pattern: "cms-xac-thuc/gui-ma", defaults: new { controller = "CmsMfa", action = "Send" });
app.MapControllerRoute(name: "cms_mfa_verify", pattern: "cms-xac-thuc/xac-nhan", defaults: new { controller = "CmsMfa", action = "Verify" });

// Sản phẩm quan tâm (HSMT B.3.3)
app.MapControllerRoute(
    name: "product_favorites",
    pattern: "san-pham-quan-tam",
    defaults: new { controller = "ProductFavorite", action = "Index" }
);

// Câu hỏi thường gặp (HSMT A.7.3)
app.MapControllerRoute(
    name: "faq",
    pattern: "hoi-dap",
    defaults: new { controller = "Faq", action = "Index" }
);
app.MapControllerRoute(
    name: "en_faq",
    pattern: "en/faq",
    defaults: new { controller = "Faq", action = "Index" }
);

// Quên mật khẩu (HSMT A.1.1)
app.MapControllerRoute(
    name: "forgot_password",
    pattern: "quen-mat-khau",
    defaults: new { controller = "Account", action = "ForgotPassword" }
);
app.MapControllerRoute(
    name: "reset_password",
    pattern: "dat-lai-mat-khau",
    defaults: new { controller = "Account", action = "ResetPassword" }
);
app.MapControllerRoute(
    name: "en_forgot_password",
    pattern: "en/forgot-password",
    defaults: new { controller = "Account", action = "ForgotPassword" }
);
app.MapControllerRoute(
    name: "en_reset_password",
    pattern: "en/reset-password",
    defaults: new { controller = "Account", action = "ResetPassword" }
);


// 9. ChuyenGia Routes
app.MapControllerRoute(
    name: "chuyen_gia_index",
    pattern: "chuyen-gia",
    defaults: new { controller = "ChuyenGia", action = "Index" }
);

app.MapControllerRoute(
    name: "nha_cung_ung_index",
    pattern: "nha-cung-ung",
    defaults: new { controller = "NhaCungUng", action = "Index" }
);

// 301 Redirect â€” old DichVuTuVan list pages
app.MapGet("8-dich-vu-tu-van", ctx =>
{
    ctx.Response.Redirect("/chuyen-gia", permanent: true);
    return Task.CompletedTask;
});
app.MapGet("8-dich-vu-cung-ung", ctx =>
{
    ctx.Response.Redirect("/nha-cung-ung", permanent: true);
    return Task.CompletedTask;
});

// Video routes â€” /video vÃ  /video.html cÃ¹ng trá» vÃ o VideoController.Index
app.MapControllerRoute(
    name: "video_clean",
    pattern: "video",
    defaults: new { controller = "Video", action = "Index" }
);

// 10. Dashboard Routes (public)
app.MapControllerRoute(
    name: "contract_dashboard",
    pattern: "hop-dong-ky-ket",
    defaults: new { controller = "Home", action = "ContractDashboard" }
);

app.MapControllerRoute(
    name: "connection_dashboard",
    pattern: "ket-noi-cung-cau",
    defaults: new { controller = "Home", action = "ConnectionDashboard" }
);

app.MapControllerRoute(
    name: "dang_ky_nha_cung_ung",
    pattern: "dang-ky-nha-cung-ung",
    defaults: new { controller = "DangKyNhaCungUng", action = "DangKy" }
);

app.MapControllerRoute(
    name: "dang_ky_tu_van",
    pattern: "dang-ky-tu-van",
    defaults: new { controller = "DangKyTuVan", action = "DangKy" }
);

app.MapControllerRoute(
    name: "quan_ly_san_pham",
    pattern: "quan-ly-san-pham",
    defaults: new { controller = "QuanLySanPham", action = "Index" }
);

app.MapControllerRoute(
    name: "quan_ly_san_pham_cong_nghe_tao_moi",
    pattern: "quan-ly-san-pham/cong-nghe/tao-moi",
    defaults: new { controller = "QuanLySanPham", action = "TaoMoiCongNghe" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_thiet_bi_tao_moi",
    pattern: "quan-ly-san-pham/thiet-bi/tao-moi",
    defaults: new { controller = "QuanLySanPham", action = "TaoMoiThietBi" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_sohuu_tao_moi",
    pattern: "quan-ly-san-pham/so-huu-tri-tue/tao-moi",
    defaults: new { controller = "QuanLySanPham", action = "TaoMoiSoHuuTriTue" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_tao_moi_post",
    pattern: "quan-ly-san-pham/tao-moi",
    defaults: new { controller = "QuanLySanPham", action = "TaoMoi" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_cong_nghe_chinh_sua",
    pattern: "quan-ly-san-pham/cong-nghe/chinh-sua/{id:int}",
    defaults: new { controller = "QuanLySanPham", action = "ChinhSua" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_thiet_bi_chinh_sua",
    pattern: "quan-ly-san-pham/thiet-bi/chinh-sua/{id:int}",
    defaults: new { controller = "QuanLySanPham", action = "ChinhSua" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_sohuu_chinh_sua",
    pattern: "quan-ly-san-pham/so-huu-tri-tue/chinh-sua/{id:int}",
    defaults: new { controller = "QuanLySanPham", action = "ChinhSua" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_chinh_sua_post",
    pattern: "quan-ly-san-pham/chinh-sua/{id:int}",
    defaults: new { controller = "QuanLySanPham", action = "ChinhSua" }
);
app.MapControllerRoute(
    name: "quan_ly_san_pham_xoa",
    pattern: "quan-ly-san-pham/xoa",
    defaults: new { controller = "QuanLySanPham", action = "Xoa" }
);

// HÆ°á»›ng dáº«n sá»­ dá»¥ng (docs) Routes
app.MapControllerRoute(
    name: "huongdan_index",
    pattern: "huong-dan",
    defaults: new { controller = "HuongDan", action = "Index" }
);
app.MapControllerRoute(
    name: "huongdan_detail",
    pattern: "huong-dan/bai-viet/{queryString}-{id:long}",
    defaults: new { controller = "HuongDan", action = "Detail" }
);
app.MapControllerRoute(
    name: "huongdan_category",
    pattern: "huong-dan/{queryString}-{menuId:int}",
    defaults: new { controller = "HuongDan", action = "Category" }
);

// ROUTE Máº¶C Äá»ŠNH

app.MapControllerRoute(
    name: "legacy_404_aspx",
    pattern: "Errors/404.aspx",
    defaults: new { controller = "Errors", action = "NotFoundPage" }
);

app.MapControllerRoute(
    name: "errors_status_code",
    pattern: "Errors/{statusCode:int}",
    defaults: new { controller = "Errors", action = "StatusCodePage" }
);

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();

