using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Lop nghiep vu (BUS) cua Danh muc: Form -> DanhMucBUS (kiem tra du lieu) -> DanhMucRepository (chay SQL).
/// Repository van giu kiem tra cua minh lam lop bao ve thu hai; trung ten / con san pham do SQL chan trong transaction.
/// </summary>
public class DanhMucBUS
{
    private readonly DanhMucRepository _repo = new();

    public List<DanhMuc> LayTatCa() => _repo.LayTatCa();

    public DataTable LayDanhSachHienThi() => _repo.LayDanhSachHienThi();

    public DanhMuc? LayTheoMa(int maDM) => _repo.LayTheoMa(maDM);

    // SV4: tim theo ten hoac mo ta tren danh sach da nap, khong truy van lai CSDL
    public static List<DanhMuc> Tim(IEnumerable<DanhMuc> ds, string? tuKhoa)
    {
        var tk = tuKhoa?.Trim() ?? "";
        return ds.Where(d => $"{d.TenDanhMuc} {d.MoTa}".Contains(tk, StringComparison.CurrentCultureIgnoreCase)).ToList();
    }

    // SV4: kiem tra va chuan hoa truoc khi ghi; cau bao giu nguyen nhu trong DanhMucRepository.Luu
    public static void KiemTra(DanhMuc dm)
    {
        dm.TenDanhMuc = QuyTacBanHang.BatBuoc(dm.TenDanhMuc, 100, "Tên danh mục");
        if (dm.MoTa?.Length > 255) throw new LoiNghiepVu("Mô tả tối đa 255 ký tự.", nameof(DanhMuc.MoTa));
    }

    // SV4: them moi (MaDM = 0) hoac sua danh muc, tra ve MaDM
    public int Luu(DanhMuc dm)
    {
        KiemTraQuyen.YeuCau(ChucNang.SanPhamDanhMucKhuyenMai);   // bao thieu quyen truoc loi nhap lieu
        KiemTra(dm);
        return _repo.Luu(dm);
    }

    public int Them(DanhMuc dm) { dm.MaDM = 0; return Luu(dm); }

    public int Sua(DanhMuc dm)
    {
        if (dm.MaDM <= 0) throw new LoiNghiepVu("Hãy chọn danh mục.");
        return Luu(dm);
    }

    // SV4: danh muc con san pham (ke ca Ngung ban) bi SQL chan xoa
    public void Xoa(int maDM)
    {
        if (maDM <= 0) throw new LoiNghiepVu("Hãy chọn danh mục.");
        _repo.Xoa(maDM);
    }
}
