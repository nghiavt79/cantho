using FluentAssertions;
using iText.Html2pdf;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using Microsoft.Extensions.Logging.Abstractions;
using TechExchangeApp.Services.EContracts;
using Xunit;

namespace TechExchangeApp.Tests.Application;

public class SignaturePlacementServiceTests
{
    private readonly SignaturePlacementService _service = new(NullLogger<SignaturePlacementService>.Instance);

    private const string LocalSignerTemplate = "contract_chuyen_giao_cong_nghe.html";
    private const string EContractTemplate = "contract_chuyen_giao_cong_nghe_econtract.html";

    private static byte[] TemplatePdf(string templateFile)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(System.IO.Path.Combine(dir.FullName, "TechExchangeApp.sln")))
            dir = dir.Parent;
        var template = System.IO.Path.Combine(dir!.FullName, "TechExchangeApp", "wwwroot", "templates", templateFile);

        using var output = new MemoryStream();
        HtmlConverter.ConvertToPdf(File.ReadAllText(template), output);
        return output.ToArray();
    }

    private static byte[] PlainPdf(int pages, string? lastPageText, int rotation = 0)
    {
        using var output = new MemoryStream();
        using (var pdf = new PdfDocument(new PdfWriter(output)))
        using (var document = new Document(pdf, PageSize.A4))
        {
            for (var i = 1; i <= pages; i++)
            {
                if (i > 1) document.Add(new AreaBreak());
                document.Add(new Paragraph(i == pages && lastPageText != null ? lastPageText : $"Trang {i}"));
            }
            for (var i = 1; i <= pages && rotation != 0; i++)
                pdf.GetPage(i).SetRotation(rotation);
        }
        return output.ToArray();
    }

    [Theory]
    [InlineData(LocalSignerTemplate)]
    [InlineData(EContractTemplate)]
    public void RealTemplate_FindsBothParties_SideBySide_OnSamePage(string templateFile)
    {
        var pdf = TemplatePdf(templateFile);

        var a = _service.FindPlacement(pdf, EContractSignatureParty.BenA);
        var b = _service.FindPlacement(pdf, EContractSignatureParty.BenB);

        a.Should().NotBeNull();
        b.Should().NotBeNull();
        a!.Page.Should().Be(b!.Page);
        a.Y.Should().Be(b.Y);
        a.X.Should().BeLessThan(b.X, "Bên A ở cột trái");
        (a.X + a.Width).Should().BeLessThanOrEqualTo(b.X, "hai vùng ký không chồng nhau");
    }

    [Fact]
    public void YCoordinate_AccumulatesPreviousPages()
    {
        const string html = """
            <html><body>
            <div style="page-break-after:always">Trang 1</div>
            <div style="page-break-after:always">Trang 2</div>
            <div>Đại diện Bên A</div>
            </body></html>
            """;
        using var output = new MemoryStream();
        HtmlConverter.ConvertToPdf(html, output);
        var pdf = output.ToArray();
        using var document = new PdfDocument(new PdfReader(new MemoryStream(pdf)));
        var pageHeight = (double)document.GetPage(1).GetPageSize().GetHeight();

        var placement = _service.FindPlacement(pdf, EContractSignatureParty.BenA)!;

        placement.Page.Should().Be(3);
        placement.Y.Should().BeGreaterThan(2 * pageHeight);
        placement.Y.Should().BeLessThan(3 * pageHeight);
    }

    [Fact]
    public void SignBlockSplitAcrossPages_PlacesFieldUnderSignHintOnNextPage()
    {
        // Mẫu cũ: dòng "Đại diện" cuối trang 1, dòng "(Ký, ghi rõ họ tên...)" + tên sang trang 2
        const string html = """
            <html><body>
            <table style="width:100%;text-align:center"><tr>
              <td style="width:50%">Đại diện Bên A</td><td style="width:50%">Đại diện Bên B</td>
            </tr></table>
            <div style="page-break-after:always"></div>
            <table style="width:100%;text-align:center"><tr>
              <td style="width:50%">(Ký, ghi rõ họ tên, đóng dấu)<div style="margin-top:70px">Người A</div></td>
              <td style="width:50%">(Ký, ghi rõ họ tên, đóng dấu)<div style="margin-top:70px">Người B</div></td>
            </tr></table>
            </body></html>
            """;
        using var output = new MemoryStream();
        HtmlConverter.ConvertToPdf(html, output);
        var pdf = output.ToArray();

        var a = _service.FindPlacement(pdf, EContractSignatureParty.BenA)!;
        var b = _service.FindPlacement(pdf, EContractSignatureParty.BenB)!;

        a.Page.Should().Be(2, "vùng ký phải nằm cùng trang với dòng hướng dẫn và tên người ký");
        b.Page.Should().Be(2);
        a.X.Should().BeLessThan(b.X);
        (a.X + a.Width).Should().BeLessThanOrEqualTo(b.X);
    }

    [Theory]
    [InlineData(LocalSignerTemplate)]
    [InlineData(EContractTemplate)]
    public void RealTemplate_SignBlockStaysOnOnePage_WhenPushedToPageEnd(string templateFile)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(System.IO.Path.Combine(dir.FullName, "TechExchangeApp.sln")))
            dir = dir.Parent;
        var template = File.ReadAllText(System.IO.Path.Combine(dir!.FullName, "TechExchangeApp", "wwwroot", "templates", templateFile));

        // Tạo PDF đúng như app (HtmlToPdfService: font Times New Roman của Windows)
        var env = new Moq.Mock<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();
        env.SetupGet(e => e.WebRootPath).Returns(System.IO.Path.Combine(dir.FullName, "TechExchangeApp", "wwwroot"));
        var htmlToPdf = new TechExchangeApp.Services.HtmlToPdfService(NullLogger<TechExchangeApp.Services.HtmlToPdfService>.Instance, env.Object);

        // Quét đủ số đoạn chèn để khối ký chắc chắn đi qua vị trí ngắt trang
        var pageCounts = new HashSet<int>();
        // Khoảng trống tăng 10pt mỗi lần, quét hết một trang A4 (khe gây ngắt khối ký chỉ khoảng 15pt)
        for (var fillerParagraphs = 0; fillerParagraphs <= 846; fillerParagraphs += 10)
        {
            var filler = $"<div style=\"height:{fillerParagraphs}pt\"></div>";
            var marker = template.Contains("<div class=\"sign-keep\">") ? "<div class=\"sign-keep\">" : "<div class=\"sign-block\">";
            var html = template.Replace(marker, filler + marker);

            var bytes = htmlToPdf.Convert(html, "Hợp đồng");
            using var output = new MemoryStream(bytes);
            using var document = new PdfDocument(new PdfReader(new MemoryStream(bytes)));
            pageCounts.Add(document.GetNumberOfPages());

            int PageOf(string text)
            {
                for (var p = document.GetNumberOfPages(); p >= 1; p--)
                    if (iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(document.GetPage(p)).Contains(text))
                        return p;
                return -1;
            }

            var anchorPage = PageOf("ĐẠI DIỆN BÊN A");
            anchorPage.Should().BeGreaterThan(0);
            PageOf("(Ký, ghi rõ họ tên").Should().Be(anchorPage, $"khối ký không được ngắt trang (chèn {fillerParagraphs}pt)");
            PageOf("{{BEN_A_DAI_DIEN}}").Should().Be(anchorPage, $"tên người ký cùng trang (chèn {fillerParagraphs}pt)");

            var a = _service.FindPlacement(output.ToArray(), EContractSignatureParty.BenA);
            a.Should().NotBeNull();
            a!.Page.Should().Be(anchorPage);
        }
        pageCounts.Count.Should().BeGreaterThan(1, "phép quét phải đi qua ít nhất một lần sang trang");
    }

    [Fact]
    public void AnchorMissing_ReturnsNull()
    {
        _service.FindPlacement(PlainPdf(2, "Khong co dong ky"), EContractSignatureParty.BenA).Should().BeNull();
    }

    [Fact]
    public void RotatedPage_ReturnsNull()
    {
        _service.FindPlacement(PlainPdf(1, "Bat ky", rotation: 90), EContractSignatureParty.BenA).Should().BeNull();
    }

    [Fact]
    public void InvalidPdf_ReturnsNull()
    {
        _service.FindPlacement(new byte[] { 1, 2, 3 }, EContractSignatureParty.BenA).Should().BeNull();
    }
}
