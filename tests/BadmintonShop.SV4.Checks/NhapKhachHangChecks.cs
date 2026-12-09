using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using BadmintonShop.Desktop;
using ClosedXML.Excel;

// Nhap khach hang tu Excel (plan muc 4)
internal static partial class Program
{
    private static DataTable KhachCo(params (string Ten, string? Sdt, string Email)[] ds)
    {
        var t = new DataTable(); t.Columns.Add("HoTen"); t.Columns.Add("SDT"); t.Columns.Add("Email");
        foreach (var k in ds) t.Rows.Add(k.Ten, (object?)k.Sdt ?? DBNull.Value, k.Email);
        return t;
    }

    // TV1: kiem tra tung dong khong can file / CSDL
    private static void NhapKhachHangUnit()
    {
        var co = KhachCo(("Cũ", "0901111111", "cu@x.vn"), ("Khách lẻ", "0902222222", "abc" + KhachHangRepository.DuoiEmailVangLai));
        (int, string[], bool) D(int r, string ten, string sdt, string email, string dc = "") => (r, [ten, sdt, email, dc], false);
        Test("K01 nhap khach: dong hop le, email chu thuong, SDT +84 chuan hoa, bo dong trong", () =>
        {
            var kq = NhapKhachHangExcel.KiemTra([D(2, "An", "+84 903 333 333", "AN@X.VN"), D(3, "", "", ""), D(4, "Bình", "0902222222", "binh@x.vn")], co);
            Eq(0, kq.Loi.Count); Eq(2, kq.KhachHang.Count); Eq("an@x.vn", kq.KhachHang[0].Email); Eq("0903333333", kq.KhachHang[0].SDT!);
            Eq(2, kq.Bang.Rows.Count);   // SDT cua khach le (email vang lai) khong tinh la trung
        });
        Test("K02 nhap khach: bao loi bat buoc / sai dinh dang / trung file / trung CSDL / cong thuc", () =>
        {
            var kq = NhapKhachHangExcel.KiemTra([D(2, "", "", "a@x.vn"), D(3, "B", "12345", "b@x.vn"), D(4, "C", "", "khong-email"),
                D(5, "D", "0901111111", "d@x.vn"), D(6, "E", "", "CU@x.vn"), D(7, "F", "", "f@x.vn"), D(8, "G", "", "f@x.vn"), (9, ["H", "", "h@x.vn", ""], true)], co);
            Eq(7, kq.Loi.Count); Eq(1, kq.KhachHang.Count);
            True(kq.Loi[0].StartsWith("Dòng 2, HoTen")); True(kq.Loi.Any(l => l.StartsWith("Dòng 5, SDT"))); True(kq.Loi.Any(l => l.StartsWith("Dòng 6, Email")));
            True(kq.Loi.Any(l => l.StartsWith("Dòng 8, Email"))); True(kq.Loi.Any(l => l.StartsWith("Dòng 9")));
        });
        Test("K03 nhap khach: file khong co dong nao bao loi", () => Eq(1, NhapKhachHangExcel.KiemTra([], co).Loi.Count));
    }

    // TV1: tai mau -> dien -> xem truoc -> ghi vao CSDL test; ghi lai lan 2 bi tu choi (all-or-nothing)
    private static void NhapKhachHangIntegration()
    {
        PhienDangNhap.BatDau(1, nv, "import-kh", "Demo", VaiTro.Admin);
        string mau = Path.Combine(output, "mau-khach.xlsx"), file = Path.Combine(output, "khach-hop-le.xlsx");
        Test("DB-K01 nhap khach tu Excel: mau / xem truoc / ghi / khong ghi trung", () =>
        {
            NhapKhachHangExcel.TaoMau(mau);
            using (var book = new XLWorkbook(mau))
            {
                var s = book.Worksheet("KhachHang"); var duoi = Guid.NewGuid().ToString("N")[..6];
                s.Cell(2, 1).Value = "Excel KH 1"; s.Cell(2, 2).Value = "0977" + Random.Shared.Next(100000, 999999); s.Cell(2, 3).Value = $"excel1.{duoi}@x.vn"; s.Cell(2, 4).Value = "Hà Nội";
                s.Cell(3, 1).Value = "Excel KH 2"; s.Cell(3, 3).Value = $"excel2.{duoi}@x.vn";
                book.SaveAs(file);
            }
            var preview = NhapKhachHangExcel.Doc(file, new KhachHangRepository().LayDanhSach());
            Eq(0, preview.Loi.Count); Eq(2, preview.KhachHang.Count);
            int before = ScalarInt("SELECT COUNT(*) FROM KhachHang");
            Eq(2, NhapKhachHangExcel.Luu(preview)); Eq(before + 2, ScalarInt("SELECT COUNT(*) FROM KhachHang"));
            Reject(() => NhapKhachHangExcel.Luu(preview)); Eq(before + 2, ScalarInt("SELECT COUNT(*) FROM KhachHang"));
            True(NhapKhachHangExcel.Doc(file, new KhachHangRepository().LayDanhSach()).Loi.Any(l => l.Contains("Email")));   // xem truoc lai: email da ton tai
        });
    }
}
