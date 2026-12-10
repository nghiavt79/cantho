using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Services;

namespace TechExchangeApp.Areas.Cms.Controllers
{
    internal static class CmsLogHelper
    {
        public static async Task WriteLogAsync(
            AppDbContext context,
            HttpContext httpContext,
            int siteId,
            string functionName,
            string[]? aliases,
            int eventId,
            string content)
        {
            var names = new[] { functionName }
                .Concat(aliases ?? Array.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            var functions = await context.SysFunctions.AsNoTracking()
                .Where(f => f.FunctionName != null && names.Contains(f.FunctionName))
                .Select(f => new { f.FunctionId, f.FunctionName })
                .ToListAsync();

            var functionId = functions.FirstOrDefault(f => f.FunctionName == functionName)?.FunctionId
                ?? functions.FirstOrDefault()?.FunctionId;

            var log = SystemLog.Build(httpContext, eventId, content);
            log.FunctionID = functionId ?? 0; // Log.FunctionID là NOT NULL; nếu không map được tên → 0
            log.SiteId = siteId;
            context.Logs.Add(log);

            await context.SaveChangesAsync();
        }
    }
}
