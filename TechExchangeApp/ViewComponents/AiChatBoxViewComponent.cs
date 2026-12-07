using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TechExchangeApp.Configuration;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.ViewComponents
{
    public class AiChatBoxViewComponent : ViewComponent
    {
        private readonly AiChatOptions _options;
        private readonly ISystemParameterService _params;

        public AiChatBoxViewComponent(IOptions<AiChatOptions> options, ISystemParameterService parameters)
        {
            _options = options.Value;
            _params = parameters;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            // Số ngày lưu hội thoại, hiện trong thông báo xử lý dữ liệu của khung chat
            ViewBag.RetentionDays = await _params.GetIntAsync(ParameterKeys.AiChatRetentionDays, 0);
            // Đầu mối xử lý khi trợ lý trả lời sai
            ViewBag.SupportContact = (await _params.GetAsync(ParameterKeys.AiChatSupportContact))?.Trim();
            return View(_options);
        }
    }
}
