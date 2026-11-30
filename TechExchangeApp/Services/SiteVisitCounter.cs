using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// Đếm lượt truy cập toàn Sàn trong bộ nhớ, ghi dồn vào bảng SiteVisitDaily mỗi phút (không ghi DB theo từng request).
    /// Người truy cập phân biệt theo IP + trình duyệt trong ngày; không dùng cookie, không lưu IP.
    /// </summary>
    public sealed class SiteVisitCounter
    {
        private const int MaxVisitorKeysPerDay = 500_000;

        private readonly object _lock = new();
        private DateTime _visitorDay = DateTime.Now.Date;
        private HashSet<string> _visitorKeys = new();
        private readonly Dictionary<DateTime, (int PageViews, int Visitors)> _pending = new();

        // Đang online = người có truy cập trong OnlineWindow gần nhất (chỉ trong bộ nhớ, khởi động lại thì đếm lại từ 0)
        private static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(5);
        private const int MaxOnlineKeys = 100_000;
        private readonly Dictionary<string, DateTime> _lastSeen = new();
        private DateTime _lastPrune = DateTime.Now;

        // Số liệu footer đọc từ DB, lưu tạm để mỗi trang không phải truy vấn
        private static readonly TimeSpan StatsCacheDuration = TimeSpan.FromSeconds(60);
        private readonly SemaphoreSlim _statsGate = new(1, 1);
        private DbTotals? _dbTotals;
        private DateTime _lastLoadFailure = DateTime.MinValue;

        private sealed record DbTotals(DateTime LoadedAt, DateTime Today, long TodayViews, long Week, long Month, long Total);

        public void Record(HttpContext ctx)
        {
            var now = DateTime.Now;
            var key = VisitorKey(ctx);
            lock (_lock)
            {
                if (now.Date != _visitorDay)
                {
                    _visitorDay = now.Date;
                    _visitorKeys = new HashSet<string>();
                }
                var newVisitor = _visitorKeys.Count < MaxVisitorKeysPerDay && _visitorKeys.Add(key);
                _pending.TryGetValue(now.Date, out var c);
                _pending[now.Date] = (c.PageViews + 1, c.Visitors + (newVisitor ? 1 : 0));
                TouchOnline(key, now);
            }
        }

        /// <summary>
        /// Số liệu khối "Thống kê truy cập" ở footer: đang online, lượt xem trang hôm nay / tuần này (từ thứ Hai) / tháng này / tổng.
        /// Trả null nếu chưa đọc được bảng SiteVisitDaily (footer ẩn khối thống kê).
        /// </summary>
        public async Task<SiteVisitStats?> GetStatsAsync(HttpContext ctx)
        {
            var now = DateTime.Now;
            var totals = _dbTotals;
            if (totals == null || totals.Today != now.Date || now - totals.LoadedAt > StatsCacheDuration)
            {
                if (now - _lastLoadFailure < StatsCacheDuration) return null; // vừa lỗi → chưa thử lại
                totals = await LoadDbTotalsAsync(ctx, now);
            }
            if (totals == null) return null;

            var today = now.Date;
            var weekStart = WeekStart(today);
            var monthStart = new DateTime(today.Year, today.Month, 1);
            long pToday = 0, pWeek = 0, pMonth = 0, pTotal = 0;
            int online;
            lock (_lock)
            {
                // Người đang xem trang (đang hiển thị footer) cũng đang online
                if (!IsBot(ctx)) TouchOnline(VisitorKey(ctx), now);
                foreach (var (day, c) in _pending)
                {
                    pTotal += c.PageViews;
                    if (day == today) pToday += c.PageViews;
                    if (day >= weekStart && day <= today) pWeek += c.PageViews;
                    if (day >= monthStart && day <= today) pMonth += c.PageViews;
                }
                var since = now - OnlineWindow;
                online = _lastSeen.Values.Count(t => t >= since);
            }

            return new SiteVisitStats(online, totals.TodayViews + pToday, totals.Week + pWeek,
                totals.Month + pMonth, totals.Total + pTotal, now);
        }

        private async Task<DbTotals?> LoadDbTotalsAsync(HttpContext ctx, DateTime now)
        {
            await _statsGate.WaitAsync();
            try
            {
                var cached = _dbTotals;
                if (cached != null && cached.Today == now.Date && now - cached.LoadedAt <= StatsCacheDuration)
                    return cached;

                var today = now.Date;
                var weekStart = WeekStart(today);
                var monthStart = new DateTime(today.Year, today.Month, 1);
                var from = weekStart < monthStart ? weekStart : monthStart;

                var db = ctx.RequestServices.GetRequiredService<AppDbContext>();
                var visits = db.SiteVisitDaily.AsNoTracking();
                var recent = await visits.Where(v => v.VisitDate >= from && v.VisitDate <= today)
                    .Select(v => new { v.VisitDate, v.PageViews }).ToListAsync();
                var total = await visits.SumAsync(v => (long)v.PageViews);

                var loaded = new DbTotals(now, today,
                    recent.Where(v => v.VisitDate == today).Sum(v => (long)v.PageViews),
                    recent.Where(v => v.VisitDate >= weekStart).Sum(v => (long)v.PageViews),
                    recent.Where(v => v.VisitDate >= monthStart).Sum(v => (long)v.PageViews),
                    total);
                _dbTotals = loaded;
                return loaded;
            }
            catch (Exception ex)
            {
                // Chưa có bảng SiteVisitDaily → ẩn khối thống kê; thử lại sau StatsCacheDuration
                ctx.RequestServices.GetService<ILogger<SiteVisitCounter>>()?
                    .LogWarning(ex, "Không đọc được thống kê lượt truy cập cho footer (kiểm tra bảng SiteVisitDaily)");
                _dbTotals = null;
                _lastLoadFailure = now;
                return null;
            }
            finally
            {
                _statsGate.Release();
            }
        }

        private void TouchOnline(string key, DateTime now)
        {
            if (now - _lastPrune > TimeSpan.FromMinutes(1))
            {
                var since = now - OnlineWindow;
                foreach (var k in _lastSeen.Where(p => p.Value < since).Select(p => p.Key).ToList())
                    _lastSeen.Remove(k);
                _lastPrune = now;
            }
            if (_lastSeen.Count < MaxOnlineKeys || _lastSeen.ContainsKey(key))
                _lastSeen[key] = now;
        }

        private static DateTime WeekStart(DateTime day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

        public async Task FlushAsync(AppDbContext db, CancellationToken ct)
        {
            List<KeyValuePair<DateTime, (int PageViews, int Visitors)>> batch;
            lock (_lock)
            {
                if (_pending.Count == 0) return;
                batch = _pending.ToList();
                _pending.Clear();
            }

            for (var i = 0; i < batch.Count; i++)
            {
                var (day, c) = batch[i];
                try
                {
                    await db.Database.ExecuteSqlInterpolatedAsync($@"
MERGE SiteVisitDaily WITH (HOLDLOCK) AS t
USING (SELECT CAST({day} AS date) AS VisitDate) AS s ON t.VisitDate = s.VisitDate
WHEN MATCHED THEN UPDATE SET PageViews = t.PageViews + {c.PageViews}, Visitors = t.Visitors + {c.Visitors}
WHEN NOT MATCHED THEN INSERT (VisitDate, PageViews, Visitors) VALUES (s.VisitDate, {c.PageViews}, {c.Visitors});", ct);
                }
                catch
                {
                    // Ghi lỗi (vd. chưa chạy script tạo bảng) → trả số liệu lại hàng đợi, lần sau ghi tiếp
                    lock (_lock)
                    {
                        foreach (var (d, n) in batch.Skip(i))
                        {
                            _pending.TryGetValue(d, out var p);
                            _pending[d] = (p.PageViews + n.PageViews, p.Visitors + n.Visitors);
                        }
                    }
                    throw;
                }
            }

            // Số đã chuyển từ hàng đợi xuống DB → đọc lại DB cho footer ở lần xem kế tiếp
            _dbTotals = null;
        }

        /// <summary>Chỉ đếm trang HTML trả về thành công cho người dùng; bỏ CMS, API, AJAX, bot.</summary>
        public static bool ShouldCount(HttpContext ctx)
        {
            if (!HttpMethods.IsGet(ctx.Request.Method)) return false;
            if (ctx.Response.StatusCode != StatusCodes.Status200OK) return false;
            if (ctx.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) != true) return false;

            var path = ctx.Request.Path;
            if (path.StartsWithSegments("/cms", StringComparison.OrdinalIgnoreCase)
                || path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                || path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase)
                || path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
                || path.StartsWithSegments("/Errors", StringComparison.OrdinalIgnoreCase))
                return false;

            if (ctx.Request.Headers.XRequestedWith == "XMLHttpRequest") return false;

            return !IsBot(ctx);
        }

        private static bool IsBot(HttpContext ctx)
        {
            var ua = ctx.Request.Headers.UserAgent.ToString();
            if (string.IsNullOrWhiteSpace(ua)) return true;
            var uaLower = ua.ToLowerInvariant();
            return uaLower.Contains("bot") || uaLower.Contains("spider") || uaLower.Contains("crawl")
                   || uaLower.Contains("slurp") || uaLower.Contains("monitor") || uaLower.Contains("curl")
                   || uaLower.Contains("wget") || uaLower.Contains("python") || uaLower.Contains("headless");
        }

        private static string VisitorKey(HttpContext ctx)
        {
            var raw = $"{ctx.Connection.RemoteIpAddress}|{ctx.Request.Headers.UserAgent}";
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)), 0, 16);
        }
    }

    /// <summary>Số liệu khối "Thống kê truy cập" ở footer (lượt xem trang; Online = số người truy cập trong 5 phút gần nhất).</summary>
    public sealed record SiteVisitStats(int Online, long Today, long Week, long Month, long Total, DateTime UpdatedAt);

    /// <summary>Ghi dồn lượt truy cập vào DB mỗi phút và khi ứng dụng dừng.</summary>
    public sealed class SiteVisitFlushService : BackgroundService
    {
        private readonly SiteVisitCounter _counter;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<SiteVisitFlushService> _logger;

        public SiteVisitFlushService(SiteVisitCounter counter, IServiceScopeFactory scopeFactory, ILogger<SiteVisitFlushService> logger)
        {
            _counter = counter;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                    await FlushAsync(stoppingToken);
            }
            catch (OperationCanceledException) { }
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            await base.StopAsync(cancellationToken);
            await FlushAsync(CancellationToken.None);
        }

        private async Task FlushAsync(CancellationToken ct)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await _counter.FlushAsync(db, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Không ghi được thống kê lượt truy cập (kiểm tra bảng SiteVisitDaily)");
            }
        }
    }
}
