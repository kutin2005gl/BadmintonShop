using System.Data;
using BadmintonShop.Core.DataAccess;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Lop nghiep vu (BUS) cua Khach hang phia Desktop: tim kiem tren danh sach da nap va khoa / mo khoa tai khoan.
/// Form -> KhachHangBUS -> KhachHangRepository.
/// </summary>
public class KhachHangBUS
{
    private readonly KhachHangRepository _repo = new();

    // TV1: danh sach khach kem so don va tong mua (cho luoi Khach hang)
    public DataTable LayDanhSach() => _repo.LayDanhSach();

    // TV1: dong khach hang khop tu khoa theo ho ten / SDT / email
    public static bool KhopTuKhoa(DataRow dong, string? tuKhoa)
    {
        var tk = tuKhoa?.Trim() ?? "";
        return tk.Length == 0
            || dong.Field<string>("HoTen")?.Contains(tk, StringComparison.CurrentCultureIgnoreCase) == true
            || dong.Field<string>("SDT")?.Contains(tk, StringComparison.CurrentCultureIgnoreCase) == true
            || dong.Field<string>("Email")?.Contains(tk, StringComparison.CurrentCultureIgnoreCase) == true;
    }

    // TV1: tim khach tren bang da nap, khong truy van lai CSDL
    public static DataRow[] Tim(DataTable data, string? tuKhoa)
        => data.AsEnumerable().Where(r => KhopTuKhoa(r, tuKhoa)).ToArray();

    public bool Khoa(int maKH) => _repo.DatTrangThai(maKH, false);

    public bool MoKhoa(int maKH) => _repo.DatTrangThai(maKH, true);

    // TV1: dang hoat dong thi khoa, dang khoa thi mo
    public bool DoiTrangThai(int maKH, bool dangHoatDong) => dangHoatDong ? Khoa(maKH) : MoKhoa(maKH);
}
