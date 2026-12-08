using System.Data;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;

// Lop BUS (Form -> BUS -> Repository): kiem tra du lieu va tim kiem trong bo nho, khong can CSDL
internal static partial class Program
{
    // TV1: kiem tra cac lop NhanVienBUS, NhaCungCapBUS, SanPhamBUS, KhachHangBUS
    private static void BusUnit()
    {
        void LoiTai(string truong, Action a)
        {
            try { a(); }
            catch (LoiNghiepVu ex) { Eq(truong, ex.Truong ?? ""); return; }
            throw new Exception("Expected LoiNghiepVu at " + truong);
        }
        NhanVien Nv() => new() { HoTen = "  An  ", ChucVu = " Kho ", SDT = " 0901234567 ", Email = "", NgayVaoLam = DateTime.Today };

        Test("B01 NhanVienBUS: chuan hoa va bao dung truong loi theo thu tu cu", () =>
        {
            var nv = Nv(); NhanVienBUS.KiemTra(nv, " 5000000 ");
            Eq("An", nv.HoTen); Eq("Kho", nv.ChucVu); Eq("0901234567", nv.SDT); Eq(5000000m, nv.Luong!.Value);
            LoiTai(nameof(NhanVien.HoTen), () => NhanVienBUS.KiemTra(new NhanVien { HoTen = " ", ChucVu = "" }));
            LoiTai(nameof(NhanVien.SDT), () => { var x = Nv(); x.SDT = "09ab"; NhanVienBUS.KiemTra(x); });
            LoiTai(nameof(NhanVien.Email), () => { var x = Nv(); x.Email = "a@b"; NhanVienBUS.KiemTra(x); });
            LoiTai(nameof(NhanVien.ChucVu), () => { var x = Nv(); x.ChucVu = ""; NhanVienBUS.KiemTra(x, "abc"); });
            LoiTai(nameof(NhanVien.Luong), () => NhanVienBUS.KiemTra(Nv(), "-1"));
            LoiTai(nameof(NhanVien.Luong), () => NhanVienBUS.KiemTra(Nv(), "1tr"));
            LoiTai(nameof(NhanVien.NgayVaoLam), () => { var x = Nv(); x.NgayVaoLam = DateTime.Today.AddDays(1); NhanVienBUS.KiemTra(x); });
            LoiTai(nameof(NhanVien.NgaySinh), () => { var x = Nv(); x.NgaySinh = DateTime.Today.AddYears(-15); NhanVienBUS.KiemTra(x); });
            var rong = Nv(); NhanVienBUS.KiemTra(rong, "  "); True(rong.Luong == null);
        });
        Test("B02 NhanVienBUS: cau bao giu nguyen van", () =>
        {
            try { NhanVienBUS.KiemTra(new NhanVien { HoTen = "" }); throw new Exception("Expected rejection"); }
            catch (LoiNghiepVu ex) { Eq("Vui lòng nhập họ tên nhân viên.", ex.Message); }
        });
        Test("B03 NhaCungCapBUS: chuan hoa va bao dung truong", () =>
        {
            var n = new NhaCungCap { TenNCC = " Yonex VN ", SDT = "", Email = " a@b.vn " }; NhaCungCapBUS.KiemTra(n);
            Eq("Yonex VN", n.TenNCC); Eq("a@b.vn", n.Email);
            LoiTai(nameof(NhaCungCap.TenNCC), () => NhaCungCapBUS.KiemTra(new NhaCungCap { TenNCC = "" }));
            LoiTai(nameof(NhaCungCap.SDT), () => NhaCungCapBUS.KiemTra(new NhaCungCap { TenNCC = "X", SDT = "123" }));
            LoiTai(nameof(NhaCungCap.Email), () => NhaCungCapBUS.KiemTra(new NhaCungCap { TenNCC = "X", Email = "x" }));
        });
        Test("B04 SanPhamBUS: kiem tra chuyen tu repository, van la ArgumentException", () =>
        {
            var sp = new SanPham { TenSP = "  Vợt  ", MaDM = 1, DonViTinh = " Cây ", TrangThai = "Đang bán", DonGiaBan = 100 };
            SanPhamBUS.KiemTra(sp); Eq("Vợt", sp.TenSP); Eq("Cây", sp.DonViTinh);
            Reject(() => SanPhamBUS.KiemTra(new SanPham { TenSP = "", MaDM = 1, DonViTinh = "Cây", TrangThai = "Đang bán" }));
            Reject(() => SanPhamBUS.KiemTra(new SanPham { TenSP = "A", MaDM = 0, DonViTinh = "Cây", TrangThai = "Đang bán" }));
            Reject(() => SanPhamBUS.KiemTra(new SanPham { TenSP = "A", MaDM = 1, DonViTinh = "Cây", TrangThai = "x" }));
            Reject(() => SanPhamBUS.KiemTra(new SanPham { TenSP = "A", MaDM = 1, DonViTinh = "Cây", TrangThai = "Đang bán", DonGiaBan = -1 }));
            try { SanPhamBUS.KiemTraTruocXacNhan(new SanPham { TenSP = "A", DonViTinh = "Cây" }); throw new Exception("Expected rejection"); }
            catch (LoiNghiepVu ex) { Eq("Hãy tạo/chọn danh mục trước.", ex.Message); }
        });
        Test("B05 Tim trong bo nho: san pham va khach hang", () =>
        {
            var sp = new DataTable(); sp.Columns.Add("MaSP", typeof(int)); sp.Columns.Add("TenSP"); sp.Columns.Add("ThuongHieu");
            sp.Rows.Add(7, "Vợt Astrox", "Yonex"); sp.Rows.Add(8, "Cầu lông", DBNull.Value);
            Eq(1, SanPhamBUS.Tim(sp, "yonex").Count()); Eq(1, SanPhamBUS.Tim(sp, "8").Count()); Eq(2, SanPhamBUS.Tim(sp, " ").Count());
            var kh = new DataTable(); kh.Columns.Add("HoTen"); kh.Columns.Add("SDT"); kh.Columns.Add("Email");
            kh.Rows.Add("Nguyễn Văn A", "0901111111", "a@x.vn"); kh.Rows.Add("Trần B", DBNull.Value, "b@x.vn");
            Eq(1, KhachHangBUS.Tim(kh, "0901").Length); Eq(1, KhachHangBUS.Tim(kh, "B@X").Length); Eq(2, KhachHangBUS.Tim(kh, "").Length);
        });
    }
}
