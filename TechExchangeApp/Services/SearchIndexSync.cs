using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// Đồng bộ chỉ mục tìm kiếm (SearchIndexContents) với dữ liệu đang hiển thị: chỉ thêm, sửa, xóa các dòng lệch,
    /// nên người dùng vẫn tìm kiếm được trong lúc chạy. Điều kiện lấy dữ liệu giống uspReIndexSearchContents;
    /// sửa thủ tục đó thì sửa cả ở đây.
    /// </summary>
    public static class SearchIndexSync
    {
        /// <summary>Không cho đồng bộ tự động chạy chồng với nút dựng lại toàn bộ trong CMS.</summary>
        public static readonly SemaphoreSlim Gate = new(1, 1);

        private const string KindSupplier = "NCC", KindExpert = "NTV", KindPost = "TIN";

        /// <summary>Cập nhật chỉ mục của một nhà cung ứng ngay sau khi lưu, đổi trạng thái hoặc xóa.</summary>
        public static Task SyncSupplierAsync(AppDbContext context, HttpContext http, int id) => SyncItemAsync(context, http, KindSupplier, id);

        /// <summary>Cập nhật chỉ mục của một nhà tư vấn ngay sau khi lưu, đổi trạng thái hoặc xóa.</summary>
        public static Task SyncExpertAsync(AppDbContext context, HttpContext http, int id) => SyncItemAsync(context, http, KindExpert, id);

        /// <summary>Cập nhật chỉ mục của một tin bài ngay sau khi lưu, đổi trạng thái hoặc xóa.</summary>
        public static Task SyncPostAsync(AppDbContext context, HttpContext http, long id) => SyncItemAsync(context, http, KindPost, id);

        // Lỗi đồng bộ chỉ ghi log, không làm hỏng thao tác lưu (giống ProductPublishSync); lần rà định kỳ sẽ bù.
        private static async Task SyncItemAsync(AppDbContext context, HttpContext http, string kind, long id)
        {
            try { await ExecuteAsync(context, kind, id, CancellationToken.None); }
            catch (Exception ex)
            {
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SearchIndexSync))
                    .LogWarning(ex, "Không cập nhật được chỉ mục tìm kiếm {Kind} {Id}", kind, id);
            }
        }

        private static async Task<Result> ExecuteAsync(AppDbContext context, string? kind, long? id, CancellationToken ct) =>
            (await context.Database.SqlQueryRaw<Result>(Sql,
                new SqlParameter("@Loai", System.Data.SqlDbType.NVarChar, 10) { Value = (object?)kind ?? DBNull.Value },
                new SqlParameter("@MaSo", System.Data.SqlDbType.BigInt) { Value = (object?)id ?? DBNull.Value }).ToListAsync(ct)).Single();

        /// <summary>Rà toàn bộ, trả về số dòng đã xóa, sửa, thêm.</summary>
        public static async Task<Result> RunAsync(AppDbContext context, CancellationToken ct = default)
        {
            await Gate.WaitAsync(ct);
            try
            {
                context.Database.SetCommandTimeout(300);
                return await ExecuteAsync(context, null, null, ct);
            }
            finally { Gate.Release(); }
        }

        public class Result
        {
            public int Deleted { get; set; }
            public int Updated { get; set; }
            public int Inserted { get; set; }
            public int Total => Deleted + Updated + Inserted;
        }

        // @Loai, @MaSo để trống = rà toàn bộ; có giá trị = chỉ một nhà cung ứng, nhà tư vấn hoặc tin bài
        private const string Sql = @"
SET NOCOUNT ON;
SET XACT_ABORT ON;

SELECT CAST(d.RefId AS BIGINT) AS RefId, d.TypeName, CAST(d.LanguageId AS NVARCHAR(10)) AS LanguageId,
       LEFT(d.Title, 1000) AS Title, ISNULL(d.[Description], N'') AS [Description], ISNULL(d.Contents, N'') AS Contents,
       LEFT(d.ImgPreview, 500) AS ImgPreview, LEFT(d.URL, 500) AS URL
INTO #Moi
FROM (
    SELECT s.ID AS RefId,
           CASE s.ProductType WHEN 1 THEN N'Công nghệ' WHEN 2 THEN N'Thiết bị' WHEN 3 THEN N'Tài sản trí tuệ' ELSE N'OCOP' END AS TypeName,
           s.LanguageId, REPLACE(s.Name, '-', ' ') AS Title, CAST(s.MoTaNgan AS NVARCHAR(MAX)) AS [Description],
           ISNULL(s.MoTaNgan, '') + ' ' + ISNULL(s.Thongso, '') + ' ' + ISNULL(s.UuDiem, '') + ' ' + ISNULL(CAST(s.MoTa AS NVARCHAR(MAX)), '') AS Contents,
           CAST(s.QuyTrinhHinhAnh AS NVARCHAR(MAX)) AS ImgPreview,
           CASE WHEN s.LanguageId = 2 THEN N'/en' ELSE N'' END
             + CASE WHEN s.ProductType = 4 THEN N'/ocop/' WHEN s.LanguageId = 2 THEN N'/products/' ELSE N'/san-pham/chi-tiet/' END
             + s.QueryString + N'-' + CAST(s.ID AS NVARCHAR(50)) AS URL
    FROM dbo.SanPhamCNTB s
    WHERE s.StatusId = 3 AND s.LanguageId IN (1, 2) AND s.ProductType IN (1, 2, 3, 4) AND @Loai IS NULL
    UNION ALL
    SELECT n.CungUngId, N'Nhà cung ứng', n.LanguageId, n.FullName, CAST(n.DiaChi AS NVARCHAR(MAX)),
           CAST(ISNULL(n.Phone, '') + ' ' + ISNULL(n.Email, '') + ' ' + ISNULL(n.Fax, '') + ' ' + ISNULL(n.Website, '') AS NVARCHAR(MAX)) + ' ' + ISNULL(n.ChucNangChinh, ''),
           N'',
           CASE WHEN n.LanguageId = 2 THEN N'/en/suppliers/' ELSE N'/nha-cung-ung/' END + n.QueryString + N'-' + CAST(n.CungUngId AS NVARCHAR(50))
    FROM dbo.NhaCungUng n
    WHERE n.IsActivated = 1 AND n.LanguageId IN (1, 2) AND (@Loai IS NULL OR (@Loai = N'NCC' AND n.CungUngId = @MaSo))
    UNION ALL
    SELECT t.TuVanId, N'Chuyên gia', t.LanguageId, t.FullName, CAST(t.HocHam AS NVARCHAR(MAX)), N'', t.HinhDaiDien,
           CASE WHEN t.LanguageId = 2 THEN N'/en/experts/' ELSE N'/chuyen-gia/' END + t.QueryString + N'-' + CAST(t.TuVanId AS NVARCHAR(50))
    FROM dbo.NhaTuVan t
    WHERE t.StatusId = 3 AND t.LanguageId IN (1, 2) AND (@Loai IS NULL OR (@Loai = N'NTV' AND t.TuVanId = @MaSo))
    UNION ALL
    SELECT c.Id, N'Tin bài', c.LanguageId, c.Title, CAST(c.[Description] AS NVARCHAR(MAX)), c.Contents, c.[Image],
           CASE WHEN c.LanguageId = 2 THEN N'/en/news-event/' ELSE N'/tin-tuc-su-kien/' END + c.QueryString + N'-' + CAST(c.Id AS NVARCHAR(50))
    FROM dbo.Contents c
    WHERE c.StatusId = 3 AND c.LanguageId IN (1, 2) AND (@Loai IS NULL OR (@Loai = N'TIN' AND c.Id = @MaSo))
) d
OPTION (RECOMPILE);

-- Dòng cũ không còn hiển thị, hoặc bị trùng (giữ dòng mới nhất)
SELECT x.Id INTO #Xoa
FROM (
    SELECT i.Id, i.RefId, i.TypeName, i.LanguageId,
           ROW_NUMBER() OVER (PARTITION BY i.RefId, i.TypeName, i.LanguageId ORDER BY i.Id DESC) AS rn
    FROM dbo.SearchIndexContents i
    WHERE i.LanguageId IN (N'1', N'2')
      AND i.TypeName IN (N'Công nghệ', N'Thiết bị', N'Tài sản trí tuệ', N'OCOP', N'Nhà cung ứng', N'Chuyên gia', N'Tin bài')
      AND (@Loai IS NULL OR (i.RefId = @MaSo AND i.TypeName = CASE @Loai WHEN N'NCC' THEN N'Nhà cung ứng' WHEN N'NTV' THEN N'Chuyên gia' WHEN N'TIN' THEN N'Tin bài' END))
) x
WHERE x.rn > 1
   OR NOT EXISTS (SELECT 1 FROM #Moi m WHERE m.RefId = x.RefId AND m.TypeName = x.TypeName COLLATE DATABASE_DEFAULT AND m.LanguageId = x.LanguageId COLLATE DATABASE_DEFAULT)
OPTION (RECOMPILE);

-- Dòng có nội dung khác (so cả chữ hoa/thường và dấu)
SELECT i.Id, m.RefId, m.TypeName, m.LanguageId INTO #Sua
FROM dbo.SearchIndexContents i
JOIN #Moi m ON m.RefId = i.RefId AND m.TypeName = i.TypeName COLLATE DATABASE_DEFAULT AND m.LanguageId = i.LanguageId COLLATE DATABASE_DEFAULT
WHERE NOT EXISTS (SELECT 1 FROM #Xoa x WHERE x.Id = i.Id)
  AND (ISNULL(i.Title, N'') COLLATE Latin1_General_BIN2 <> ISNULL(m.Title, N'')
    OR ISNULL(i.URL, N'') COLLATE Latin1_General_BIN2 <> ISNULL(m.URL, N'')
    OR ISNULL(i.ImgPreview, N'') COLLATE Latin1_General_BIN2 <> ISNULL(m.ImgPreview, N'')
    OR ISNULL(i.[Description], N'') COLLATE Latin1_General_BIN2 <> m.[Description]
    OR ISNULL(i.Contents, N'') COLLATE Latin1_General_BIN2 <> m.Contents);

DECLARE @Xoa INT, @Sua INT, @Them INT;
BEGIN TRAN;
    DELETE i FROM dbo.SearchIndexContents i JOIN #Xoa x ON x.Id = i.Id;
    SET @Xoa = @@ROWCOUNT;

    UPDATE i SET i.Title = m.Title, i.[Description] = m.[Description], i.Contents = m.Contents,
                 i.ImgPreview = m.ImgPreview, i.URL = m.URL, i.Modified = GETDATE()
    FROM dbo.SearchIndexContents i
    JOIN #Sua s ON s.Id = i.Id
    JOIN #Moi m ON m.RefId = s.RefId AND m.TypeName = s.TypeName AND m.LanguageId = s.LanguageId;
    SET @Sua = @@ROWCOUNT;

    INSERT INTO dbo.SearchIndexContents (ImgPreview, Title, [Description], Contents, RefId, TypeName, URL, Created, Creator, LanguageId)
    SELECT m.ImgPreview, m.Title, m.[Description], m.Contents, m.RefId, m.TypeName, m.URL, GETDATE(), 'sys', m.LanguageId
    FROM #Moi m
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SearchIndexContents i
                      WHERE i.RefId = m.RefId AND i.TypeName = m.TypeName COLLATE DATABASE_DEFAULT AND i.LanguageId = m.LanguageId COLLATE DATABASE_DEFAULT);
    SET @Them = @@ROWCOUNT;
COMMIT;

DROP TABLE #Moi; DROP TABLE #Xoa; DROP TABLE #Sua;
SELECT @Xoa AS Deleted, @Sua AS Updated, @Them AS Inserted;";
    }
}
