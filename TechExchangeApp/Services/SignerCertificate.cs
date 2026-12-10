using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace TechExchangeApp.Services
{
    /// <summary>Kiểm tra chứng thư số USB Token có đúng của bên ký hợp đồng không.</summary>
    public static class SignerCertificate
    {
        // CA Việt Nam ghi mã ở trường UID (0.9.2342.19200300.100.1.1), dạng "MST:0313111222" hoặc "CCCD:079..."
        private static readonly Regex IdPattern = new(
            @"(?<![\p{L}])(?:MST|MNS|CCCD|CMND|CMT|HC)\s*[:=]\s*([0-9A-Za-z\-]{6,20})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Các mã số thuế, CCCD ghi trong chủ thể chứng thư.</summary>
        public static IReadOnlyList<string> ReadIds(string? subject) =>
            IdPattern.Matches(subject ?? "").Select(m => Normalize(m.Groups[1].Value)).Distinct().ToList();

        private static string Normalize(string? s) =>
            new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        /// <summary>null = chứng thư đúng của tài khoản; ngược lại là lý do không cho ký.</summary>
        public static string? CheckOwner(string? subject, string? accountId, string? supplierTaxCode)
        {
            var account  = Normalize(accountId);
            var supplier = Normalize(supplierTaxCode);
            if (account.Length > 0 && supplier.Length > 0 && account != supplier)
                return "Số định danh trong Hồ sơ cá nhân khác Mã số thuế trong hồ sơ nhà cung ứng. Vui lòng sửa cho khớp rồi ký lại.";

            var expected = account.Length > 0 ? account : supplier;
            if (expected.Length == 0)
                return "Tài khoản chưa khai Mã số thuế/CCCD. Vui lòng bổ sung ở Hồ sơ cá nhân rồi ký lại.";

            var ids = ReadIds(subject);
            if (ids.Count == 0)
                return "Không đọc được Mã số thuế/CCCD trong chứng thư số nên không thể xác nhận người ký.";
            return ids.Contains(expected)
                ? null
                : "Chứng thư số không phải của tài khoản này: mã số thuế/CCCD trong chứng thư khác Số định danh đã khai. Vui lòng dùng đúng USB Token.";
        }

        /// <summary>null = chứng thư còn hạn và do tổ chức khác cấp; ngược lại là lý do không cho ký.</summary>
        public static string? CheckValidity(X509Certificate2 cert, DateTime now, bool requireTrustedCa)
        {
            if (now < cert.NotBefore || now > cert.NotAfter)
                return "Chứng thư số đã hết hạn hoặc chưa có hiệu lực.";
            if (cert.SubjectName.RawData.AsSpan().SequenceEqual(cert.IssuerName.RawData))
                return "Chứng thư số tự tạo, không do tổ chức chứng thực cấp.";
            if (!requireTrustedCa) return null;

            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
            chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;
            chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(15);
            return chain.Build(cert) ? null : "Chứng thư số không do tổ chức chứng thực được tin cậy cấp hoặc đã bị thu hồi.";
        }
    }
}
