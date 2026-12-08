using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Lop nghiep vu (BUS) cua San pham: Form -> SanPhamBUS (kiem tra du lieu) -> SanPhamRepository (chay SQL).
/// Ton kho khong sua o day: chi tang qua phieu nhap, giam qua ban hang (trigger).
/// </summary>
public class SanPhamBUS
{
    private readonly SanPhamRepository _repo = new();

    // TV1: danh sach JOIN danh muc cho luoi san pham va bo loc
    public DataTable LayDanhSachHienThi() => _repo.LayDanhSachHienThi();

    public SanPham? LayTheoMa(int maSP) => _repo.LayTheoMa(maSP);

    // TV1: dong san pham khop tu khoa (ma / ten / thuong hieu), dung cho o tim tren luoi da nap
    public static bool KhopTuKhoa(DataRow r, string? tuKhoa)
    {
        var tk = tuKhoa?.Trim() ?? "";
        return tk.Length == 0 || $"{r["MaSP"]} {r["TenSP"]} {r["ThuongHieu"]}".Contains(tk, StringComparison.CurrentCultureIgnoreCase);
    }

    // TV1: tim san pham theo tu khoa tren bang da nap, khong truy van lai CSDL
    public static IEnumerable<DataRow> Tim(DataTable data, string? tuKhoa)
        => data.AsEnumerable().Where(r => KhopTuKhoa(r, tuKhoa));

    /// <summary>Kiem tra nhanh truoc khi hoi xac nhan luu (form Thong tin san pham).</summary>
    public static void KiemTraTruocXacNhan(SanPham sp)
    {
        if (sp.MaDM <= 0) throw new LoiNghiepVu("Hãy tạo/chọn danh mục trước.", nameof(SanPham.MaDM));
        QuyTacBanHang.BatBuoc(sp.TenSP, 150, "Tên sản phẩm");
        QuyTacBanHang.BatBuoc(sp.DonViTinh, 20, "Đơn vị tính");
    }

    // TV1: kiem tra va chuan hoa du lieu san pham truoc khi ghi (chuyen tu SanPhamRepository.Luu sang)
    public static void KiemTra(SanPham sp)
    {
        sp.TenSP = QuyTacBanHang.BatBuoc(sp.TenSP, 150, "Tên sản phẩm");
        sp.DonViTinh = QuyTacBanHang.BatBuoc(sp.DonViTinh, 20, "Đơn vị tính");
        if (sp.ThuongHieu?.Length > 50 || sp.MaDM <= 0) throw new LoiNghiepVu("Thương hiệu tối đa 50 ký tự, phải chọn danh mục.");
        if (sp.TrangThai is not ("Đang bán" or "Ngừng bán")) throw new LoiNghiepVu("Trạng thái sản phẩm không hợp lệ.", nameof(SanPham.TrangThai));
        QuyTacBanHang.KiemTraTien(sp.DonGiaBan);
        KhoAnhSanPham.DuongDanDayDu(sp.HinhAnh);
    }

    // TV1: them moi (MaSP = 0, ton = 0) hoac sua san pham, tra ve MaSP
    public int Luu(SanPham sp)
    {
        KiemTraQuyen.YeuCau(ChucNang.SanPhamDanhMucKhuyenMai);   // bao thieu quyen truoc loi nhap lieu, nhu truoc
        KiemTra(sp);
        return _repo.Luu(sp);
    }

    public int Them(SanPham sp) { sp.MaSP = 0; return Luu(sp); }

    public int Sua(SanPham sp)
    {
        if (sp.MaSP <= 0) throw new LoiNghiepVu("Chưa chọn sản phẩm cần sửa.");
        return Luu(sp);
    }

    // TV1: ngung ban thay vi xoa de giu lich su giao dich
    public void NgungBan(int maSP) => _repo.NgungBan(maSP);
}
