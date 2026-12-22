using iText.Kernel.Pdf;
using iText.Kernel.Font;
using iText.Kernel.Colors;
using iText.Kernel.Geom;
using iText.IO.Font;
using iText.IO.Font.Constants;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using SysPath = System.IO.Path;

namespace TechExchangeApp.Services;

/// <summary>
/// Embeds a visible digital signature block into a PDF using iText7.
/// Tries to place the signature near "Đại diện Bên A/B" text anchor.
/// Fallback: Buyer → bottom-right, Seller → bottom-left.
/// </summary>
public class PdfSigningService
{
    private readonly ILogger<PdfSigningService> _log;
    private readonly IWebHostEnvironment _env;

    public PdfSigningService(ILogger<PdfSigningService> log, IWebHostEnvironment env)
    {
        _log  = log;
        _env  = env;
    }

    public async Task<string> EmbedVisibleSignatureAsync(
        string   sourcePdfPath,
        byte[]   signatureBytes,
        byte[]   certificateBytes,
        string   certSubject,
        string   certIssuer,
        string   certSerial,
        int      role,           // 1 = Buyer (Bên A), 2 = Seller (Bên B)
        int      projectId,
        bool     otp      = false,   // true = chữ ký điện tử xác thực OTP (không có chứng thư số)
        DateTime? signedAt = null)    // giờ ký thực tế (giờ địa phương); null = hiện tại
    {
        _log.LogInformation("Embedding visible signature into PDF: {Path}", sourcePdfPath);

        var dir = SysPath.Combine(_env.WebRootPath, "uploads", "contracts", $"proj_{projectId}", "signed");
        Directory.CreateDirectory(dir);
        var fileName   = $"signed_{(role == 1 ? "buyer" : "seller")}_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf";
        var outputPath = SysPath.Combine(dir, fileName);

        var ownerName  = ParseCN(certSubject)  ?? certSubject;
        var issuerName = ParseCN(certIssuer)   ?? certIssuer;
        var signedDate = (signedAt ?? DateTime.Now).ToString("dd/MM/yyyy HH:mm");
        var pdfBytes = await File.ReadAllBytesAsync(sourcePdfPath);

        using var srcMs = new MemoryStream(pdfBytes);
        using var dstMs = new MemoryStream();

        // File đã có chữ ký số (USB Token): chỉ nối thêm, không ghi lại file, để chữ ký trước vẫn hợp lệ
        bool hasDigitalSignature;
        using (var probe = new PdfDocument(new PdfReader(new MemoryStream(pdfBytes))))
            hasDigitalSignature = new iText.Signatures.SignatureUtil(probe).GetSignatureNames().Count > 0;

        using (var reader = new PdfReader(srcMs))
        {
            using var writer = new PdfWriter(dstMs, new WriterProperties());
            writer.SetCloseStream(false);
            using var pdfDoc = hasDigitalSignature
                ? new PdfDocument(reader, writer, new StampingProperties().UseAppendMode())
                : new PdfDocument(reader, writer);

            // ── Vị trí và khung chữ ký: dùng chung với chữ ký số USB Token ──
            var (targetPageNum, panelRect) = FindSignatureRect(pdfDoc, role, ownerName);
            var targetPage = pdfDoc.GetPage(targetPageNum);
            var panel = new iText.Kernel.Pdf.Xobject.PdfFormXObject(new Rectangle(0, 0, panelRect.GetWidth(), panelRect.GetHeight()));
            DrawPanel(new PdfCanvas(panel, pdfDoc), panelRect.GetWidth(), panelRect.GetHeight(),
                role, ownerName, issuerName, certSerial, signedDate, otp);

            if (hasDigitalSignature)
            {
                // Đã có chữ ký số thì đặt khung thành chú thích (được phép thêm sau khi ký), không sửa nội dung trang
                var stamp = new iText.Kernel.Pdf.Annot.PdfStampAnnotation(panelRect);
                stamp.SetNormalAppearance(panel.GetPdfObject());
                stamp.SetFlags(iText.Kernel.Pdf.Annot.PdfAnnotation.PRINT
                    | iText.Kernel.Pdf.Annot.PdfAnnotation.READ_ONLY
                    | iText.Kernel.Pdf.Annot.PdfAnnotation.LOCKED);
                targetPage.AddAnnotation(stamp);
            }
            else
            {
                new PdfCanvas(targetPage).AddXObjectAt(panel, panelRect.GetX(), panelRect.GetY());
            }

            // Metadata
            var info = pdfDoc.GetDocumentInfo();
            info.SetMoreInfo($"SignatureHex_{role}",  Convert.ToHexString(signatureBytes));
            info.SetMoreInfo($"CertSerial_{role}",    certSerial);
            info.SetMoreInfo($"CertSubject_{role}",   certSubject);
            info.SetMoreInfo($"SignedBy_{role}",       ownerName);
            info.SetMoreInfo($"SignedAt_{role}",       DateTime.UtcNow.ToString("O"));
        }

        await File.WriteAllBytesAsync(outputPath, dstMs.ToArray());
        _log.LogInformation("✅ Signed PDF: {Path} ({Size} bytes)", outputPath, dstMs.Length);

        return outputPath;
    }

    /// <summary>
    /// Tìm tọa độ thật của dòng "Đại diện Bên A/B" (ô ký) trên trang.
    /// Trả về Rectangle bao dòng chữ đó, hoặc null nếu trang không có.
    /// </summary>
    private Rectangle? FindTextPosition(PdfPage page, string[] anchors)
    {
        try
        {
            // anchors[0] = "Đại diện Bên A|B" → regex không phân biệt hoa thường, cho phép nhiều khoảng trắng
            var words   = anchors[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                                    .Select(System.Text.RegularExpressions.Regex.Escape);
            var pattern = new System.Text.RegularExpressions.Regex(string.Join(@"\s+", words),
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

            var strategy = new RegexBasedLocationExtractionStrategy(pattern);
            new PdfCanvasProcessor(strategy).ProcessPageContent(page);

            // Nhiều kết quả → lấy dòng thấp nhất trang (khối ký thường ở cuối)
            return strategy.GetResultantLocations()
                .Select(l => l.GetRectangle())
                .OrderBy(r => r.GetY())
                .FirstOrDefault();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "FindTextPosition failed, fallback used");
            return null;
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  Ký số nhúng vào PDF (adbe.pkcs7.detached) cho USB Token qua LocalSigner
    //  B1 PrepareDeferredAsync: tạo ô chữ ký + chỗ trống, trả mã băm cần ký
    //  B2 LocalSigner ký mã băm trên token
    //  B3 CompleteDeferredAsync: nhúng chữ ký vào chỗ trống, kiểm tra toàn vẹn
    //  Ký ở chế độ nối thêm (append) nên chữ ký trước vẫn hợp lệ.
    // ════════════════════════════════════════════════════════════════════

    private const int SignatureReserve = 16384;

    public record DeferredSignature(string PreparedPath, string FieldName, byte[] Digest);

    public async Task<DeferredSignature> PrepareDeferredAsync(
        string sourcePdfPath, int role, int contractId, int projectId,
        string signerName, string certIssuer, string certSerial)
    {
        var dir = SysPath.Combine(_env.WebRootPath, "uploads", "contracts", $"proj_{projectId}", "signed");
        Directory.CreateDirectory(dir);
        var fieldName    = $"Ky_{(role == 1 ? "BenB" : "BenA")}_{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        var preparedPath = SysPath.Combine(dir, $"pending_{contractId}_{role}.pdf");

        var pdfBytes = await File.ReadAllBytesAsync(sourcePdfPath);
        var capture  = new DigestCapture();

        using (var reader = new PdfReader(new MemoryStream(pdfBytes)))
        using (var output = new FileStream(preparedPath, FileMode.Create, FileAccess.Write))
        {
            var signer = new iText.Signatures.PdfSigner(reader, output,
                new StampingProperties().UseAppendMode());
            signer.SetFieldName(fieldName);

            var doc = signer.GetDocument();
            var (pageNum, rect) = FindSignatureRect(doc, role, ParseCN(signerName) ?? signerName);
            var appearance = signer.GetSignatureAppearance()
                .SetPageNumber(pageNum)
                .SetPageRect(rect)
                .SetReuseAppearance(false);
            DrawPanel(new PdfCanvas(appearance.GetLayer2(), doc), rect.GetWidth(), rect.GetHeight(),
                role, ParseCN(signerName) ?? signerName, ParseCN(certIssuer) ?? certIssuer, certSerial, DateTime.Now.ToString("dd/MM/yyyy HH:mm"));

            signer.SignExternalContainer(capture, SignatureReserve);
        }

        await File.WriteAllTextAsync(preparedPath + ".field", fieldName);
        _log.LogInformation("Prepared deferred signature: contract={Id} role={Role} field={Field}", contractId, role, fieldName);
        return new DeferredSignature(preparedPath, fieldName, capture.Digest);
    }

    /// <summary>Nhúng chữ ký; trả null nếu chữ ký không khớp tài liệu hoặc chứng thư.</summary>
    public async Task<string?> CompleteDeferredAsync(
        int contractId, int role, int projectId, byte[] signatureBytes, byte[] certificateBytes)
    {
        var dir = SysPath.Combine(_env.WebRootPath, "uploads", "contracts", $"proj_{projectId}", "signed");
        var preparedPath = SysPath.Combine(dir, $"pending_{contractId}_{role}.pdf");
        if (!File.Exists(preparedPath) || !File.Exists(preparedPath + ".field"))
            return null;
        var fieldName = (await File.ReadAllTextAsync(preparedPath + ".field")).Trim();

        var factory = iText.Bouncycastleconnector.BouncyCastleFactoryCreator.GetFactory();
        var cert    = factory.CreateX509Certificate(new MemoryStream(certificateBytes));
        var pkcs7   = new iText.Signatures.PdfPKCS7(null, new[] { cert }, "SHA-256", false);
        pkcs7.SetExternalSignatureValue(signatureBytes, null, "RSA");
        var cms = pkcs7.GetEncodedPKCS7(null);

        var outputPath = SysPath.Combine(dir, $"signed_{(role == 1 ? "buyer" : "seller")}_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf");
        using (var reader = new PdfReader(preparedPath))
        using (var doc = new PdfDocument(reader))
        using (var output = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
        {
            iText.Signatures.PdfSigner.SignDeferred(doc, fieldName, output, new FixedContainer(cms));
        }

        bool valid;
        try
        {
            using var check = new PdfDocument(new PdfReader(outputPath));
            valid = new iText.Signatures.SignatureUtil(check).ReadSignatureData(fieldName)
                .VerifySignatureIntegrityAndAuthenticity();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Verify embedded signature failed: contract={Id}", contractId);
            valid = false;
        }

        if (!valid)
        {
            File.Delete(outputPath);
            _log.LogWarning("Rejected signature: does not match document/certificate. contract={Id} role={Role}", contractId, role);
            return null;
        }

        File.Delete(preparedPath);
        File.Delete(preparedPath + ".field");
        _log.LogInformation("✅ Embedded PDF signature: {Path}", outputPath);
        return outputPath;
    }

    private const float PanelW = 180f, PanelH = 58f, PanelMinH = 46f, PanelHeader = 14f, PanelLine = 10f, PanelTextX = 42f;
    private const float PanelTextW = PanelW - PanelTextX - 6f;

    /// <summary>
    /// Chỗ đặt khung chữ ký. Khung cao thêm một dòng cho mỗi dòng tên phải xuống dòng,
    /// nhưng dừng trước phần chữ in bên dưới (tên người đại diện) hoặc lề trang.
    /// </summary>
    private (int page, Rectangle rect) FindSignatureRect(PdfDocument doc, int role, string owner)
    {
        const float margin = 18f;
        var (regular, _) = LoadFonts();
        float wanted = PanelH + PanelLine * (FitName(regular, owner).lines.Count - 1);

        var anchors = role == 2 ? new[] { "Đại diện Bên A" } : new[] { "Đại diện Bên B" };
        for (int p = doc.GetNumberOfPages(); p >= 1; p--)
        {
            var a = FindTextPosition(doc.GetPage(p), anchors);
            if (a == null) continue;
            var size = doc.GetPage(p).GetPageSize();
            var x = a.GetX() + a.GetWidth() / 2f - PanelW / 2f;
            x = Math.Max(size.GetLeft() + margin, Math.Min(x, size.GetRight() - PanelW - margin));
            // Mép trên cách dòng "ĐẠI DIỆN BÊN A/B" 25pt, chừa dòng "(Ký, ghi rõ…)"
            var top   = a.GetY() - 25f;
            var floor = Math.Max(size.GetBottom() + margin, FindTextTopBelow(doc.GetPage(p), x, x + PanelW, top - 20f) + 4f);
            var h     = Math.Max(PanelMinH, Math.Min(wanted, top - floor));
            return (p, new Rectangle(x, Math.Max(size.GetBottom() + margin, top - h), PanelW, h));
        }
        var last = doc.GetNumberOfPages();
        var ps   = doc.GetPage(last).GetPageSize();
        var fx   = role == 2 ? ps.GetLeft() + margin : ps.GetRight() - PanelW - margin;
        return (last, new Rectangle(fx, ps.GetBottom() + margin, PanelW, wanted));
    }

    /// <summary>Mép trên của dòng chữ cao nhất nằm dưới belowY trong khoảng [x1, x2]; không có thì trả 0.</summary>
    private float FindTextTopBelow(PdfPage page, float x1, float x2, float belowY)
    {
        try
        {
            var strategy = new RegexBasedLocationExtractionStrategy(@"\S+");
            new PdfCanvasProcessor(strategy).ProcessPageContent(page);
            return strategy.GetResultantLocations()
                .Select(l => l.GetRectangle())
                .Where(r => r.GetRight() > x1 && r.GetLeft() < x2 && r.GetBottom() < belowY)
                .Select(r => r.GetTop())
                .DefaultIfEmpty(0f)
                .Max();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "FindTextTopBelow failed");
            return 0f;
        }
    }

    private static (PdfFont regular, PdfFont bold) LoadFonts()
    {
        PdfFont Load(string path) => PdfFontFactory.CreateFont(path, PdfEncodings.IDENTITY_H, PdfFontFactory.EmbeddingStrategy.PREFER_EMBEDDED);
        const string times = @"C:\Windows\Fonts\times.ttf", timesBold = @"C:\Windows\Fonts\timesbd.ttf", arial = @"C:\Windows\Fonts\arial.ttf";
        if (File.Exists(times) && File.Exists(timesBold)) return (Load(times), Load(timesBold));
        if (File.Exists(arial)) { var f = Load(arial); return (f, f); }
        return (PdfFontFactory.CreateFont(StandardFonts.HELVETICA), PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD));
    }

    private static void DrawPanel(PdfCanvas c, float w, float h, int role,
        string owner, string issuer, string serial, string signedAt, bool otp = false)
    {
        var (regular, bold) = LoadFonts();
        // Bên A = Người bán (Seller, role=2) | Bên B = Người mua (Buyer, role=1)
        var header    = role == 2 ? new DeviceRgb(0.72f, 0.25f, 0.05f) : new DeviceRgb(0.1f, 0.45f, 0.75f);
        var roleLabel = role == 1 ? "Bên B (Người mua)" : "Bên A (Người bán)";

        c.SetFillColor(new DeviceRgb(0.96f, 0.98f, 1.0f)).Rectangle(0, 0, w, h).Fill();
        c.SetStrokeColor(new DeviceRgb(0.2f, 0.4f, 0.8f)).SetLineWidth(1.5f).Rectangle(0.75f, 0.75f, w - 1.5f, h - 1.5f).Stroke();
        c.SetFillColor(header).Rectangle(0, h - PanelHeader, w, PanelHeader).Fill();

        var (nameLines, nameSize)     = FitName(regular, owner);
        var (issuerLines, issuerSize) = FitText(regular, issuer, 7f, PanelTextW, 1);
        // Khung không cao thêm được (vướng chữ bên dưới) thì các dòng sít lại, chữ nhỏ theo
        float step = (h - PanelHeader - 4f) / (nameLines.Count + 3);

        void Text(PdfFont f, float size, Color color, float x, float y, string s) =>
            c.BeginText().SetFontAndSize(f, Math.Min(size, step)).SetFillColor(color).MoveText(x, y).ShowText(s).EndText();

        c.BeginText().SetFontAndSize(bold, 7.5f).SetFillColor(ColorConstants.WHITE).MoveText(8f, h - PanelHeader + 4f)
            .ShowText($"{(otp ? "Chữ ký điện tử (OTP)" : "Chữ ký số")} — {roleLabel}").EndText();
        var y = h - PanelHeader - step;
        var dark = new DeviceRgb(0.1f, 0.1f, 0.1f);
        var grey = new DeviceRgb(0.35f, 0.35f, 0.35f);
        Text(bold, 7.5f, dark, 8f, y, "Ký bởi: ");
        foreach (var line in nameLines) { Text(regular, nameSize, dark, PanelTextX, y, line); y -= step; }
        Text(bold, 7f, grey, 8f, y, otp ? "Xác thực: " : "Cấp bởi: "); Text(regular, issuerSize, grey, PanelTextX, y, issuerLines[0]); y -= step;
        Text(bold, 6.5f, grey, 8f, y, otp ? "Mã ký: " : "Serial: ");   Text(regular, 6.5f, grey, 36f, y, Truncate(serial, 34));       y -= step;
        Text(bold, 7f, header, 8f, y, "Ngày ký: ");                    Text(regular, 7f, header, 46f, y, signedAt);
        c.Release();
    }

    /// <summary>Tên người ký: giữ cỡ 7.5pt, dài thì xuống dòng (tối đa 4 dòng).</summary>
    private static (List<string> lines, float size) FitName(PdfFont font, string name) => FitText(font, name, 7.5f, PanelTextW, 4);

    /// <summary>
    /// Chia chữ thành tối đa maxLines dòng theo bề rộng thật của phông; chưa vừa thì thu nhỏ dần đến 5pt,
    /// vẫn không vừa mới cắt bớt dòng cuối bằng "…".
    /// </summary>
    private static (List<string> lines, float size) FitText(PdfFont font, string text, float size, float maxWidth, int maxLines)
    {
        const float minSize = 5f;
        var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (; ; size -= 0.5f)
        {
            var lines = new List<string> { "" };
            foreach (var word in words)
            {
                var next = lines[^1].Length == 0 ? word : lines[^1] + " " + word;
                if (lines[^1].Length == 0 || font.GetWidth(next, size) <= maxWidth) lines[^1] = next;
                else lines.Add(word);
            }
            if (lines.Count <= maxLines && lines.All(l => font.GetWidth(l, size) <= maxWidth)) return (lines, size);
            if (size - 0.5f >= minSize) continue;

            var last = string.Join(" ", lines.Skip(maxLines - 1));
            lines = lines.Take(maxLines - 1).Append(last).ToList();
            for (int i = 0; i < lines.Count; i++)
            {
                if (font.GetWidth(lines[i], size) <= maxWidth) continue;
                var cut = lines[i];
                while (cut.Length > 0 && font.GetWidth(cut + "…", size) > maxWidth) cut = cut[..^1];
                lines[i] = cut.TrimEnd() + "…";
            }
            return (lines, size);
        }
    }

    /// <summary>Chỉ tính SHA-256 phần tài liệu cần ký, chưa ký.</summary>
    private sealed class DigestCapture : iText.Signatures.IExternalSignatureContainer
    {
        public byte[] Digest { get; private set; } = [];

        public byte[] Sign(Stream data)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            Digest = sha.ComputeHash(data);
            return [];
        }

        public void ModifySigningDictionary(PdfDictionary signDic)
        {
            signDic.Put(PdfName.Filter, PdfName.Adobe_PPKLite);
            signDic.Put(PdfName.SubFilter, PdfName.Adbe_pkcs7_detached);
        }
    }

    private sealed class FixedContainer(byte[] cms) : iText.Signatures.IExternalSignatureContainer
    {
        public byte[] Sign(Stream data) => cms;
        public void ModifySigningDictionary(PdfDictionary signDic) { }
    }

    private static string? ParseCN(string? dn)
    {
        if (string.IsNullOrEmpty(dn)) return null;
        var m = System.Text.RegularExpressions.Regex.Match(dn, @"CN=([^,]+)");
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static string Truncate(string? s, int max)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Length <= max ? s : s[..max] + "…";
    }
}
