using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Lop nghiep vu (BUS) cua Nha cung cap: Form -> NhaCungCapBUS (kiem tra du lieu) -> NhaCungCapRepository (chay SQL).
/// Giu danh sach da nap trong bo nho de tim kiem khong phai truy van lai moi lan go.
/// </summary>
public class NhaCungCapBUS
{
    public const string ThongBaoKhongTheXoa = "Không thể xóa: nhà cung cấp này đã có phiếu nhập hàng.\nBạn chỉ có thể sửa thông tin.";

    private readonly NhaCungCapRepository _repo = new();
    private List<NhaCungCap> _danhSach = new();

    /// <summary>Danh sach nha cung cap da nap lan gan nhat (NapLai).</summary>
    public IReadOnlyList<NhaCungCap> DanhSach => _danhSach;

    // TV1: nap lai toan bo nha cung cap tu CSDL vao bo nho
    public IReadOnlyList<NhaCungCap> NapLai()
    {
        _danhSach = _repo.LayTatCa();
        return _danhSach;
    }

    // TV1: tim theo ten / SDT tren danh sach da nap, khong truy van lai CSDL
    public List<NhaCungCap> Tim(string? tuKhoa)
    {
        var tk = tuKhoa?.Trim() ?? "";
        if (tk.Length == 0) return _danhSach.ToList();
        return _danhSach.Where(n => n.TenNCC.Contains(tk, StringComparison.CurrentCultureIgnoreCase)
                                    || n.SDT?.Contains(tk, StringComparison.CurrentCultureIgnoreCase) == true).ToList();
    }

    public NhaCungCap? LayTheoMa(int maNCC) => _repo.LayTheoMa(maNCC);

    // TV1: kiem tra va chuan hoa du lieu nha cung cap; sai thi nem LoiNghiepVu kem ten truong
    public static void KiemTra(NhaCungCap ncc)
    {
        ncc.TenNCC = ncc.TenNCC?.Trim() ?? "";
        ncc.SDT = ncc.SDT?.Trim() ?? "";
        ncc.Email = ncc.Email?.Trim() ?? "";
        ncc.DiaChi = ncc.DiaChi?.Trim() ?? "";

        if (ncc.TenNCC.Length == 0) throw new LoiNghiepVu("Vui lòng nhập tên nhà cung cấp.", nameof(NhaCungCap.TenNCC));
        if (ncc.SDT.Length > 0 && !KiemTraDuLieu.LaSoDienThoai(ncc.SDT))
            throw new LoiNghiepVu("Số điện thoại chỉ gồm chữ số, dài 10–11 ký tự.", nameof(NhaCungCap.SDT));
        if (ncc.Email.Length > 0 && !KiemTraDuLieu.LaEmail(ncc.Email)) throw new LoiNghiepVu("Email không hợp lệ.", nameof(NhaCungCap.Email));
    }

    // TV1: kiem tra roi them nha cung cap, tra ve ma NCC vua tao
    public int Them(NhaCungCap ncc)
    {
        KiemTra(ncc);
        return _repo.Them(ncc);
    }

    // TV1: kiem tra roi cap nhat nha cung cap
    public bool Sua(NhaCungCap ncc)
    {
        KiemTra(ncc);
        return _repo.Sua(ncc);
    }

    // TV1: nha cung cap chua co phieu nhap moi xoa duoc
    public bool CoTheXoa(int maNCC) => _repo.CoTheXoa(maNCC);

    // TV1: xoa nha cung cap; da co phieu nhap thi nem LoiNghiepVu
    public bool Xoa(int maNCC)
    {
        if (!_repo.CoTheXoa(maNCC)) throw new LoiNghiepVu(ThongBaoKhongTheXoa);
        return _repo.Xoa(maNCC);
    }
}
