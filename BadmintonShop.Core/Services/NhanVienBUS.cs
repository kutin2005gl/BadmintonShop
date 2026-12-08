using System.Globalization;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Lop nghiep vu (BUS) cua Nhan vien: Form -> NhanVienBUS (kiem tra du lieu) -> NhanVienRepository (chay SQL).
/// Giu danh sach da nap trong bo nho de tim kiem khong phai truy van lai moi lan go.
/// </summary>
public class NhanVienBUS
{
    public const string ThongBaoKhongTheXoa = "Không thể xóa: nhân viên này đã có tài khoản, phiếu nhập hoặc hóa đơn.\n" +
                                              "Hãy khóa tài khoản thay vì xóa nhân viên.";

    private readonly NhanVienRepository _repo = new();
    private List<NhanVien> _danhSach = new();

    /// <summary>Danh sach nhan vien da nap lan gan nhat (NapLai).</summary>
    public IReadOnlyList<NhanVien> DanhSach => _danhSach;

    // TV1: nap lai toan bo nhan vien tu CSDL vao bo nho (goi khi mo form va sau moi lan Them / Sua / Xoa)
    public IReadOnlyList<NhanVien> NapLai()
    {
        _danhSach = _repo.LayTatCa();
        return _danhSach;
    }

    // TV1: tim theo ho ten / SDT / email tren danh sach da nap, khong truy van lai CSDL
    public List<NhanVien> Tim(string? tuKhoa)
    {
        var tk = tuKhoa?.Trim() ?? "";
        if (tk.Length == 0) return _danhSach.ToList();
        return _danhSach.Where(nv => Chua(nv.HoTen, tk) || Chua(nv.SDT, tk) || Chua(nv.Email, tk)).ToList();
    }

    private static bool Chua(string? s, string tk) => s?.Contains(tk, StringComparison.CurrentCultureIgnoreCase) == true;

    public NhanVien? LayTheoMa(int maNV) => _repo.LayTheoMa(maNV);

    /// <summary>
    /// Kiem tra va chuan hoa (cat khoang trang) du lieu nhan vien; sai thi nem LoiNghiepVu kem ten truong.
    /// luongNhap: chuoi lay tu o nhap Luong (null = dung san nv.Luong).
    /// </summary>
    public static void KiemTra(NhanVien nv, string? luongNhap = null)
    {
        nv.HoTen = nv.HoTen?.Trim() ?? "";
        nv.SDT = nv.SDT?.Trim() ?? "";
        nv.Email = nv.Email?.Trim() ?? "";
        nv.DiaChi = nv.DiaChi?.Trim() ?? "";
        nv.ChucVu = nv.ChucVu?.Trim() ?? "";

        if (nv.HoTen.Length == 0) throw new LoiNghiepVu("Vui lòng nhập họ tên nhân viên.", nameof(NhanVien.HoTen));
        if (nv.SDT.Length > 0 && !KiemTraDuLieu.LaSoDienThoai(nv.SDT))
            throw new LoiNghiepVu("Số điện thoại chỉ gồm chữ số, dài 10–11 ký tự.", nameof(NhanVien.SDT));
        if (nv.Email.Length > 0 && !KiemTraDuLieu.LaEmail(nv.Email)) throw new LoiNghiepVu("Email không hợp lệ.", nameof(NhanVien.Email));
        if (nv.ChucVu.Length == 0) throw new LoiNghiepVu("Vui lòng nhập hoặc chọn chức vụ.", nameof(NhanVien.ChucVu));

        const string loiLuong = "Lương phải là số không âm (chỉ nhập chữ số).";
        if (luongNhap != null)
        {
            var s = luongNhap.Trim();
            if (s.Length == 0) nv.Luong = null;
            else if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var l)) nv.Luong = l;
            else throw new LoiNghiepVu(loiLuong, nameof(NhanVien.Luong));
        }
        if (nv.Luong < 0) throw new LoiNghiepVu(loiLuong, nameof(NhanVien.Luong));

        if (nv.NgayVaoLam == default) nv.NgayVaoLam = DateTime.Today;
        nv.NgayVaoLam = nv.NgayVaoLam.Date;
        if (nv.NgayVaoLam > DateTime.Today) throw new LoiNghiepVu("Ngày vào làm không được ở tương lai.", nameof(NhanVien.NgayVaoLam));

        if (nv.NgaySinh.HasValue)
        {
            nv.NgaySinh = nv.NgaySinh.Value.Date;
            if (nv.NgaySinh.Value > DateTime.Today.AddYears(-16)) throw new LoiNghiepVu("Nhân viên phải đủ 16 tuổi.", nameof(NhanVien.NgaySinh));
            if (nv.NgaySinh.Value > nv.NgayVaoLam) throw new LoiNghiepVu("Ngày sinh phải trước ngày vào làm.", nameof(NhanVien.NgaySinh));
        }
    }

    // TV1: kiem tra roi them nhan vien moi, tra ve ma NV vua tao
    public int Them(NhanVien nv)
    {
        KiemTra(nv);
        return _repo.Them(nv);
    }

    // TV1: kiem tra roi cap nhat nhan vien
    public bool Sua(NhanVien nv)
    {
        KiemTra(nv);
        return _repo.Sua(nv);
    }

    // TV1: nhan vien chua co tai khoan / phieu nhap / hoa don moi xoa duoc
    public bool CoTheXoa(int maNV) => _repo.CoTheXoa(maNV);

    // TV1: xoa nhan vien; da phat sinh du lieu lien quan thi nem LoiNghiepVu
    public bool Xoa(int maNV)
    {
        if (!_repo.CoTheXoa(maNV)) throw new LoiNghiepVu(ThongBaoKhongTheXoa);
        return _repo.Xoa(maNV);
    }
}
