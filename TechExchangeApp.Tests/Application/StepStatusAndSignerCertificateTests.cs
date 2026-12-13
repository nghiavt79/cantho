using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FluentAssertions;
using TechExchangeApp.Enums;
using TechExchangeApp.Services;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    public class StepStatusAndSignerCertificateTests
    {
        [Fact]
        public void Moi_co_bao_gia_chua_chon_nha_cung_ung_thi_chua_xong_buoc_4()
            => ProjectStepStatusReader.Evaluate(false, 0, null, 0).Should().Be((0, 0, 0, 0));

        [Theory]
        [InlineData((int)NegotiationStatus.Draft, null, false, false, false)]
        [InlineData((int)NegotiationStatus.Completed, null, true, false, false)]
        [InlineData((int)NegotiationStatus.Completed, (int)ContractStatus.WaitingPartyReview, true, false, false)]
        [InlineData((int)NegotiationStatus.Draft, (int)ContractStatus.ReadyToSign, true, true, false)]
        [InlineData((int)NegotiationStatus.Completed, (int)ContractStatus.SigningInProgress, true, true, false)]
        [InlineData((int)NegotiationStatus.Completed, (int)ContractStatus.FullySigned, true, true, true)]
        public void Buoc_5_den_7_chi_xong_khi_du_dieu_kien(int negotiation, int? contract, bool b5, bool b6, bool b7)
        {
            var r = ProjectStepStatusReader.Evaluate(true, negotiation, contract, 0);
            (r.Proposal > 0).Should().BeTrue();
            (r.Negotiation > 0, r.LegalReview > 0, r.Signing > 0).Should().Be((b5, b6, b7));
        }

        private const string Subject = "OID.0.9.2342.19200300.100.1.1=MST:0313111222, CN=CONG TY ABC, C=VN";

        [Theory]
        [InlineData(Subject, "0313111222", null, true)]
        [InlineData(Subject, "0313111222", "0313 111 222", true)]
        [InlineData(Subject, null, "0313111222", true)]
        [InlineData(Subject, "0101234567", null, false)]              // token công ty khác
        [InlineData(Subject, "0313111222", "0101234567", true)]       // lệch nhau nhưng chứng thư khớp Số định danh
        [InlineData(Subject, "079090001234", "0313111222", true)]     // lệch nhau nhưng chứng thư khớp MST nhà cung ứng
        [InlineData(Subject, "079090001234", "0101234567", false)]    // chứng thư không khớp mã nào
        [InlineData(Subject, "0313111222-001", null, false)]          // chi nhánh khác công ty mẹ
        [InlineData(Subject, null, null, false)]
        [InlineData("CN=0313111222, C=VN", "0313111222", null, false)] // chỉ ghi số ở tên
        [InlineData("UID=CCCD:079090001234, CN=Nguyen Van A", "079090001234", null, true)]
        public void Chung_thu_phai_dung_ma_so_cua_tai_khoan(string subject, string? account, string? supplier, bool ok)
            => (SignerCertificate.CheckOwner(subject, account, supplier) == null).Should().Be(ok);

        [Theory]
        [InlineData("0313111222", "0101234567", true)]    // lệch nhau → cảnh báo
        [InlineData("0313111222", "0313 111 222", false)]
        [InlineData("0313111222", null, false)]
        [InlineData(null, "0313111222", false)]
        public void Canh_bao_khi_so_dinh_danh_khac_MST(string? account, string? supplier, bool warn)
            => (SignerCertificate.ProfileMismatchWarning(account, supplier) != null).Should().Be(warn);

        [Fact]
        public void Doc_duoc_MST_tu_chung_thu_that_va_chan_chung_thu_tu_tao_het_han()
        {
            using var rsa = RSA.Create(2048);
            var req = new CertificateRequest("0.9.2342.19200300.100.1.1=MST:0313111222, CN=CONG TY ABC", rsa,
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var now = DateTime.Now;
            using var self = req.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
            SignerCertificate.ReadIds(self.Subject).Should().Equal("0313111222");
            SignerCertificate.CheckValidity(self, now, false).Should().Contain("tự tạo");

            using var caKey = RSA.Create(2048);
            var caReq = new CertificateRequest("CN=Test CA", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            caReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            using var ca = caReq.CreateSelfSigned(now.AddDays(-30), now.AddDays(30));
            using var leaf = req.Create(ca, now.AddDays(-10), now.AddDays(10), new byte[] { 1, 2, 3 });
            SignerCertificate.CheckValidity(leaf, now, false).Should().BeNull();
            SignerCertificate.CheckValidity(leaf, now.AddDays(20), false).Should().Contain("hết hạn");
            SignerCertificate.CheckValidity(leaf, now, true).Should().Contain("tin cậy");
        }
    }
}
