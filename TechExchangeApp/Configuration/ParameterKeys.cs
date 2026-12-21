namespace TechExchangeApp.Configuration
{
    /// <summary>
    /// Centralized registry of all SYS_PARAMETERS keys.
    /// All keys follow convention: DOMAIN_FEATURE_DETAIL (uppercase, underscore-separated).
    /// </summary>
    public static class ParameterKeys
    {
        // ── SMTP ─────────────────────────────────────────────────────────────
        public const string SmtpProvider           = "SMTP_PROVIDER";
        public const string SmtpHost               = "SMTP_HOST";
        public const string SmtpPort               = "SMTP_PORT";
        public const string SmtpEnableSsl          = "SMTP_ENABLE_SSL";
        public const string SmtpEmail              = "SMTP_EMAIL";
        public const string SmtpPassword           = "SMTP_PASSWORD";          // sensitive
        public const string SmtpDisplayName        = "SMTP_DISPLAY_NAME";
        public const string SmtpMaxRetry           = "SMTP_MAX_RETRY";
        public const string SmtpRetryDelaySeconds  = "SMTP_RETRY_DELAY_SECONDS";
        public const string SmtpSkipCertCheck      = "SMTP_SKIP_CERT_CHECK";   // 1 = chấp nhận chứng chỉ tự ký

        // ── SMS ──────────────────────────────────────────────────────────────
        public const string SmsProvider            = "SMS_PROVIDER";
        public const string SmsAccountId           = "SMS_ACCOUNT_ID";         // sensitive
        public const string SmsAuthToken           = "SMS_AUTH_TOKEN";         // sensitive
        public const string SmsFromNumber          = "SMS_FROM_NUMBER";
        public const string SmsMaxRetry            = "SMS_MAX_RETRY";
        public const string SmsRetryDelaySeconds   = "SMS_RETRY_DELAY_SECONDS";
        // South Telecom (SMS Brandname trả trước) — SMS_PROVIDER = SOUTHTELECOM
        public const string SmsApiUrl              = "SMS_API_URL";
        public const string SmsApiKey              = "SMS_API_KEY";            // sensitive (CMS che giá trị; không qua giải mã XOR vì key đã là base64)
        public const string SmsBrandname           = "SMS_BRANDNAME";
        public const string SmsDlrEnabled          = "SMS_DLR_ENABLED";
        public const string SmsDlrAllowedIps       = "SMS_DLR_ALLOWED_IPS";

        // ── OTP ──────────────────────────────────────────────────────────────
        public const string OtpLength                  = "OTP_LENGTH";
        public const string OtpTtlSeconds              = "OTP_TTL_SECONDS";
        public const string OtpResendCooldownSeconds   = "OTP_RESEND_COOLDOWN_SECONDS";
        public const string OtpMaxAttemptVerify        = "OTP_MAX_ATTEMPT_VERIFY";

        // ── CHẾ ĐỘ THỬ KHI KÝ (chỉ bật trên máy thử) ─────────────────────────
        public const string EsignTestMode   = "ESIGN_TEST_MODE";   // true = nhập 6 số bất kỳ đều qua bước OTP; mặc định false
        public const string SigningTestMode = "SIGNING_TEST_MODE"; // true = ký hợp đồng không kiểm tra, không đổi trạng thái hồ sơ; mặc định false
        public const string SigningRequireTrustedCa = "SIGNING_REQUIRE_TRUSTED_CA"; // true = chỉ nhận chứng thư số có CA được máy chủ tin cậy; mặc định false

        // ── NOTIFICATION ─────────────────────────────────────────────────────
        public const string NotificationBatchSize       = "NOTIFICATION_BATCH_SIZE";
        public const string NotificationIntervalSeconds = "NOTIFICATION_PROCESS_INTERVAL_SECONDS";
        public const string NotificationEnableEmail     = "NOTIFICATION_ENABLE_EMAIL";
        public const string NotificationEnableSms       = "NOTIFICATION_ENABLE_SMS";

        // ── QUY TRÌNH GIAO DỊCH ──────────────────────────────────────────────
        public const string WorkflowAdminEmails = "WORKFLOW_ADMIN_EMAILS"; // email admin nhận bản sao thông báo các bước, cách nhau bằng ; (trống = không gửi)
        public const string WorkflowVisibleSteps = "WORKFLOW_VISIBLE_STEPS"; // số bước giao dịch hiển thị (7, 10 hoặc 14; mặc định 14)
        public const string WorkflowSlaEnabled  = "WORKFLOW_SLA_ENABLED";  // true = bật hạn phản hồi (hiện hạn, nhắc quá hạn); false = tắt
        public const string WorkflowSlaHours    = "WORKFLOW_SLA_HOURS";    // hạn phản hồi từng bước, dạng "bước:giờ;..." ví dụ "2:48;3:120" (trống = không có hạn)

        // ── TRỢ LÝ AI ────────────────────────────────────────────────────────
        public const string AiChatRetentionDays = "AI_CHAT_RETENTION_DAYS"; // số ngày lưu hội thoại trợ lý AI, quá hạn tự xóa (0 = không tự xóa)
        public const string AiChatSupportContact = "AI_CHAT_SUPPORT_CONTACT"; // đầu mối tiếp nhận, xử lý khi trợ lý AI trả lời sai (hiện trong khung chat; trống = không hiện)

        // ── TRANSLATION (site tiếng Anh) ─────────────────────────────────────
        public const string TranslationProvider        = "TRANSLATION_PROVIDER";        // haiku | sonnet | google
        public const string TranslationAutoPublish     = "TRANSLATION_AUTO_PUBLISH";     // 1 = hiển thị auto ngay, 0 = cần duyệt
        public const string TranslationAnthropicApiKey = "TRANSLATION_ANTHROPIC_API_KEY"; // sensitive (Haiku + Sonnet dùng chung)
        public const string TranslationGoogleApiKey    = "TRANSLATION_GOOGLE_API_KEY";    // sensitive

        // ── ECONTRACT (MobiFone) ─────────────────────────────────────────────
        public const string EContractEnabled       = "ECONTRACT_ENABLED";
        public const string EContractEnv           = "ECONTRACT_ENV";
        public const string EContractBaseUrl       = "ECONTRACT_BASE_URL";       // không gồm /api/v1
        public const string EContractEmail         = "ECONTRACT_EMAIL";
        public const string EContractPassword      = "ECONTRACT_PASSWORD";       // sensitive
        public const string EContractTypeId        = "ECONTRACT_TYPE_ID";
        public const string EContractOrgId         = "ECONTRACT_ORG_ID";
        public const string EContractDownloadHosts = "ECONTRACT_DOWNLOAD_HOSTS"; // cách nhau dấu phẩy

        // ── Chỉ mục tìm kiếm ──
        public const string SearchIndexSyncMinutes = "SEARCH_INDEX_SYNC_MINUTES"; // phút, 0 = tắt phần định kỳ
    }
}
