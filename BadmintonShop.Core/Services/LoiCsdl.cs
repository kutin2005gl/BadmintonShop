using Microsoft.Data.SqlClient;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Doi loi CSDL (SqlException, loi trigger...) thanh thong bao tieng Viet de hien cho nguoi dung - SV1.
/// Dung chung cho Desktop (MessageBox) va Web (ModelState / TempData), vd. SV3 bat loi dat hang:
///   catch (SqlException ex) { ModelState.AddModelError("", LoiCsdl.ThongBao(ex)); }
/// </summary>
public static class LoiCsdl
{
    // ma loi ket noi thuong gap: khong tim thay server/instance (LocalDB = 50), het thoi gian, dang nhap that bai, mat ket noi
    private static readonly int[] LoiKetNoi = { -1, 2, 26, 40, 50, 53, 64, 121, 233, 1225, 4060, 10054, 10060, 11001, 18456 };

    /// <summary>Ma THROW quy uoc cho cau bao nghiep vu tieng Viet trong repository (khong chua chi tiet ky thuat).</summary>
    public const int MaCauBaoNghiepVu = 50001;

    /// <summary>Web gan true khi khoi dong: thong bao cho khach khong lo chi tiet ky thuat (SQL Server, chuoi ket noi, nhap hang). Desktop de false.</summary>
    public static bool DungChoKhachWeb { get; set; }

    // TV1: tra ve thong bao tieng Viet de hieu cho 1 loi xay ra khi lam viec voi CSDL; SEC-04 loi thieu quyen (KiemTraQuyen) tra nguyen thong bao tieng Viet
    public static string ThongBao(Exception ex)
    {
        if (ex is UnauthorizedAccessException) return ex.Message;
        if (ex is not SqlException sql) return "Có lỗi xảy ra:\n" + ex.Message;

        // THROW 50001 trong repository = cau bao nghiep vu viet san cho nguoi dung (vd. "Danh mục đang có sản phẩm..."): hien nguyen van
        var nghiepVu = sql.Errors.Cast<SqlError>().FirstOrDefault(e => e.Number == MaCauBaoNghiepVu);
        if (nghiepVu != null) return nghiepVu.Message;

        // loi do trigger trong 02_Triggers.sql RAISERROR (tieng Viet khong dau)
        if (CoNoiDung(sql, "khong du ton kho"))
            return DungChoKhachWeb ? "Sản phẩm không đủ hàng. Vui lòng giảm số lượng hoặc chọn sản phẩm khác." : "Sản phẩm không đủ tồn kho. Vui lòng giảm số lượng hoặc nhập thêm hàng.";
        if (CoNoiDung(sql, "khong the mo lai don hang da huy"))
            return "Không thể mở lại đơn hàng đã hủy.";

        return sql.Number switch
        {
            2627 or 2601 => "Dữ liệu bị trùng với bản ghi đã có (ví dụ tên đăng nhập, email đã tồn tại).",
            547          => "Dữ liệu không hợp lệ hoặc đang được dùng ở nơi khác nên không thể lưu / xóa.",
            -2           => "Cơ sở dữ liệu phản hồi quá lâu. Vui lòng thử lại.",
            _ when LoiKetNoi.Contains(sql.Number) || sql.Class >= 20   // muc 20+ = loi nghiem trong / mat ket noi
                         => DungChoKhachWeb ? "Hệ thống tạm thời chưa phản hồi. Vui lòng thử lại sau ít phút." : "Không kết nối được cơ sở dữ liệu. Kiểm tra SQL Server đã chạy và chuỗi kết nối.",
            _            => KhongRoLoi(sql),
        };
    }

    /// <summary>
    /// CDX-15: noi nhan loi chi tiet (ex, ma loi) de ghi nhat ky phia may chu. Web gan vao ILogger khi khoi dong;
    /// chua gan thi ghi file loi-csdl.log trong %LOCALAPPDATA%\BadmintonShop.
    /// </summary>
    public static Action<Exception, string>? GhiNhatKy { get; set; }

    // TV1: CDX-15 loi CSDL chua duoc anh xa: KHONG tra noi dung SqlException cho nguoi dung (lo ten bang/cot/server); sinh ma loi, ghi chi tiet vao nhat ky phia may chu
    private static string KhongRoLoi(SqlException sql)
    {
        var ma = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        try
        {
            if (GhiNhatKy != null) GhiNhatKy(sql, ma);
            else GhiFileMacDinh(sql, ma);
        }
        catch { /* ghi nhat ky hong khong duoc lam hong luong bao loi */ }
        return $"Có lỗi khi làm việc với cơ sở dữ liệu. Vui lòng thử lại; nếu vẫn lỗi, hãy báo cửa hàng kèm mã lỗi {ma}.";
    }

    // TV1: ghi chi tiet loi vao file loi-csdl.log (nhat ky mac dinh cho Desktop / test)
    private static void GhiFileMacDinh(SqlException sql, string ma)
    {
        var thuMuc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BadmintonShop");
        Directory.CreateDirectory(thuMuc);
        File.AppendAllText(Path.Combine(thuMuc, "loi-csdl.log"),
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{ma}] SqlException {sql.Number}: {sql.Message}{Environment.NewLine}{sql.StackTrace}{Environment.NewLine}");
    }

    // TV1: kiem tra trong cac loi cua SqlException co loi nao chua doan noi dung can tim
    private static bool CoNoiDung(SqlException ex, string noiDung)
        => ex.Errors.Cast<SqlError>().Any(e => e.Message.Contains(noiDung, StringComparison.OrdinalIgnoreCase));
}
