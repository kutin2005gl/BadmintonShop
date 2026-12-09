using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Lop nghiep vu (BUS) cua Hoa don: Form -> HoaDonBUS (kiem tra nghiep vu) -> HoaDonRepository (chay SQL).
/// Repository van giu kiem tra cua minh lam lop bao ve thu hai. Transaction POS, chong ban trung
/// va trigger tru / hoan ton kho nam o Repository + CSDL, khong doi.
/// </summary>
public class HoaDonBUS
{
    private readonly HoaDonRepository _repo = new();

    public bool HoTroPOS() => _repo.HoTroPOS();

    // SV4: tim / loc theo khoang ngay, trang thai, loai ban, tu khoa (ma don, ten / SDT / email khach)
    public DataTable LayDanhSachHienThi(DateTime tu, DateTime den, string? trangThai = null, string? loaiBan = null, string? tuKhoa = null)
        => _repo.LayDanhSachHienThi(tu, den, trangThai, loaiBan, tuKhoa);

    public HoaDon? LayTheoMa(int maHD) => _repo.LayTheoMa(maHD);

    public int DemChoXacNhan() => _repo.DemChoXacNhan();

    // SV4: chi tiet hoa don (sub form) cua mot hoa don
    public DataTable LayChiTietHienThi(int maHD) => _repo.LayChiTietHienThi(maHD);

    // SV4: chi di Cho xac nhan -> Da xac nhan -> Dang giao -> Hoan thanh; chi huy khi Cho xac nhan / Da xac nhan
    public static void KiemTraChuyen(string hienTai, string moi)
    {
        if (!QuyTacBanHang.DuocChuyen(hienTai, moi))
            throw new LoiNghiepVu("Sai luồng trạng thái. Chỉ hủy khi Chờ xác nhận hoặc Đã xác nhận.");
    }

    // SV4: ly do huy sau khi trim dai 1-500 ky tu
    public static string KiemTraLyDoHuy(string? lyDo) => QuyTacBanHang.BatBuoc(lyDo, 500, "Lý do hủy");

    // SV4: doi trang thai don Online; truyen trang thai dang thay de khong ghi de thay doi tu may khac
    public void ChuyenTrangThai(int maHD, string hienTai, string moi, string? lyDo = null)
    {
        KiemTraQuyen.YeuCau(ChucNang.DonHangPOS);
        KiemTraChuyen(hienTai, moi);
        if (moi == "Đã hủy") lyDo = KiemTraLyDoHuy(lyDo);
        _repo.ChuyenTrangThai(maHD, hienTai, moi, lyDo);
    }

    // SV4: "xoa" hoa don = huy kem ly do; trigger hoan lai ton kho
    public void Huy(int maHD, string hienTai, string? lyDo) => ChuyenTrangThai(maHD, hienTai, "Đã hủy", lyDo);

    // SV4: kiem tra tien khach dua truoc khi hoi xac nhan thanh toan
    public static void KiemTraThanhToan(KetQuaGioHang baoGia, decimal tienKhachDua)
    {
        if (tienKhachDua < baoGia.TongThanhToan) throw new LoiNghiepVu("Khách chưa đưa đủ tiền.");
        QuyTacBanHang.KiemTraTien(tienKhachDua);
    }

    // SV4: them hoa don tai quay (POS); ma hoa don do CSDL tu sinh nen khong trung
    public int ThanhToan(int maNV, KetQuaGioHang baoGia, decimal tienKhachDua, Guid maYeuCau)
    {
        KiemTraQuyen.YeuCau(ChucNang.DonHangPOS);
        KiemTraThanhToan(baoGia, tienKhachDua);
        return _repo.ThanhToanPOS(maNV, baoGia, tienKhachDua, maYeuCau);
    }
}
