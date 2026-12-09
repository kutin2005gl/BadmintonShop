using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using ClosedXML.Excel;

namespace BadmintonShop.Desktop;

public sealed record XemTruocNhapKhach(IReadOnlyList<KhachHangNhap> KhachHang, DataTable Bang, IReadOnlyList<string> Loi);

// TV1: nhap khach hang tu Excel: tai mau, doc + kiem tra tung dong (xem truoc), roi ghi tat ca hoac khong ghi dong nao
public static class NhapKhachHangExcel
{
    private static readonly string[] Headers = ["HoTen", "SDT", "Email", "DiaChi"];

    private static void Quyen()
    { if (!PhienDangNhap.CoQuyen(ChucNang.DonHangPOS)) throw new UnauthorizedAccessException("Bạn không có quyền nhập khách hàng."); }

    // TV1: tao file mau co trang KhachHang (dong tieu de + 1 dong vi du) va trang HuongDan
    public static void TaoMau(string path)
    {
        Quyen();
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("KhachHang");
        for (int i = 0; i < Headers.Length; i++) sheet.Cell(1, i + 1).Value = Headers[i];
        sheet.Row(1).Style.Font.Bold = true; sheet.Columns(1, 4).Width = 30; sheet.SheetView.FreezeRows(1);
        sheet.Column(2).Style.NumberFormat.Format = "@";   // SDT dang chu de giu so 0 dau
        sheet.Cell(2, 1).Value = "Nguyễn Văn Mẫu"; sheet.Cell(2, 2).Value = "0901234567";
        sheet.Cell(2, 3).Value = "mau.khachhang@example.com"; sheet.Cell(2, 4).Value = "12 Lê Lợi, Q.1, TP.HCM";
        var help = book.AddWorksheet("HuongDan");
        help.Cell(1, 1).Value = "Chỉ thêm khách hàng mới, không sửa khách đã có. Tối đa 1000 dòng. Xóa dòng ví dụ trước khi nhập.";
        help.Cell(2, 1).Value = "HoTen (tối đa 100 ký tự) và Email là bắt buộc. SDT và DiaChi có thể để trống. Không dùng công thức.";
        help.Cell(3, 1).Value = "SDT: di động Việt Nam 10 số, bắt đầu 03, 05, 07, 08 hoặc 09 (nhận cả +84). Nhập ô SDT dạng chữ để giữ số 0 đầu.";
        help.Cell(4, 1).Value = "Email hoặc SDT trùng trong file hay trùng khách đã có: báo lỗi, không ghi đè.";
        help.Cell(5, 1).Value = "Có lỗi bất kỳ: không ghi dòng nào. Khách được nhập dùng \"Quên mật khẩu\" trên web để đặt mật khẩu.";
        help.Column(1).Width = 120;
        book.SaveAs(path);
    }

    // TV1: doc file, kiem tra tung dong voi danh sach khach hien co (cot HoTen/SDT/Email cua KhachHangRepository.LayDanhSach)
    public static XemTruocNhapKhach Doc(string path, DataTable existing)
    {
        Quyen();
        var info = new FileInfo(path);
        if (!info.Extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) || info.Length > 5 * 1024 * 1024) throw new ArgumentException("Chọn file .xlsx không quá 5 MB.");
        NhapSanPhamExcel.KiemTraFileXlsx(path);
        using var book = MoSach(path);
        if (!book.Worksheets.TryGetWorksheet("KhachHang", out var sheet)) throw new ArgumentException("Thiếu trang KhachHang. Hãy tải file mẫu.");
        for (int c = 0; c < Headers.Length; c++)
            if (sheet.Cell(1, c + 1).GetString().Trim() != Headers[c]) throw new ArgumentException($"Cột {c + 1} phải là {Headers[c]}. Hãy dùng file mẫu.");
        int end = sheet.LastRowUsed()?.RowNumber() ?? 1;
        if (end > 1001 || (sheet.LastColumnUsed()?.ColumnNumber() ?? 0) > Headers.Length) throw new ArgumentException("Tối đa 1000 dòng và đúng 4 cột theo mẫu.");
        return KiemTra(Enumerable.Range(2, Math.Max(0, end - 1)).Select(r => (r,
            Enumerable.Range(1, Headers.Length).Select(c => sheet.Cell(r, c).GetString().Trim()).ToArray(),
            Enumerable.Range(1, Headers.Length).Any(c => sheet.Cell(r, c).HasFormula))), existing);
    }

    // TV1: kiem tra cac dong da doc (tach rieng de kiem thu khong can file / CSDL)
    internal static XemTruocNhapKhach KiemTra(IEnumerable<(int Dong, string[] O, bool CoCongThuc)> dong, DataTable existing)
    {
        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sdts = new HashSet<string>();
        foreach (DataRow r in existing.Rows)
        {
            var email = Convert.ToString(r["Email"])?.Trim() ?? "";
            if (email.Length > 0) emails.Add(email);
            if (!KhachHangRepository.LaEmailVangLai(email) && KhachHangRepository.ChuanHoaSDT(Convert.ToString(r["SDT"])) is string s) sdts.Add(s);
        }
        var errors = new List<string>(); var rows = new List<KhachHangNhap>();
        var preview = new DataTable(); preview.Columns.Add("Dòng", typeof(int));
        foreach (var h in Headers) preview.Columns.Add(h);
        preview.Columns.Add("Lỗi");
        foreach (var (r, v, coCongThuc) in dong)
        {
            if (v.All(string.IsNullOrEmpty)) continue;
            var loi = new List<string>();
            void Loi(string cot, string noiDung) => loi.Add($"Dòng {r}, {cot}: {noiDung}");
            if (coCongThuc) Loi("Ô", "không chấp nhận công thức");
            if (v[0].Length is < 1 or > 100) Loi("HoTen", "bắt buộc, tối đa 100 ký tự");
            string? sdt = null;
            if (v[1].Length > 0)
            {
                sdt = KhachHangRepository.ChuanHoaSDT(v[1]);
                if (sdt == null) Loi("SDT", KiemTraDuLieu.ThongBaoSdtKhongHopLe);
                else if (!sdts.Add(sdt)) Loi("SDT", "trùng trong file hoặc đã thuộc khách hàng khác");
            }
            var email = v[2].ToLowerInvariant();
            if (email.Length == 0) Loi("Email", "bắt buộc");
            else if (email.Length > 100 || !KiemTraDuLieu.LaEmail(email) || KhachHangRepository.LaEmailVangLai(email)) Loi("Email", "không hợp lệ");
            else if (!emails.Add(email)) Loi("Email", "trùng trong file hoặc đã được đăng ký");
            if (v[3].Length > 255) Loi("DiaChi", "tối đa 255 ký tự");
            errors.AddRange(loi);
            preview.Rows.Add(new object[] { r }.Concat(v).Append(string.Join("; ", loi)).ToArray());
            if (loi.Count == 0) rows.Add(new(v[0], sdt, email, v[3].Length == 0 ? null : v[3]));
        }
        if (preview.Rows.Count == 0) errors.Add("File chưa có khách hàng nào.");
        return new(rows.AsReadOnly(), preview, errors.AsReadOnly());
    }

    public static int Luu(XemTruocNhapKhach preview)
    {
        Quyen();
        if (preview.Loi.Count > 0) throw new ArgumentException("File còn lỗi; không ghi dữ liệu.");
        return new NhapKhachHangRepository().ThemMoi(preview.KhachHang);
    }

    private static XLWorkbook MoSach(string path)
    {
        try { return new XLWorkbook(path); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { throw new ArgumentException("Không đọc được file: file đang mở trong chương trình khác hoặc không có quyền. Hãy đóng file rồi thử lại."); }
        catch (Exception) { throw new ArgumentException("File không phải Excel (.xlsx) hợp lệ hoặc đã bị hỏng. Hãy tải file mẫu rồi nhập lại dữ liệu."); }
    }
}
