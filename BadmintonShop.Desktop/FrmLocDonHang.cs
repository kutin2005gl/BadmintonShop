using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: cửa sổ "Bộ lọc đơn hàng" theo mockup Bản cuối – Bộ lọc: ngày đặt, trạng thái (Lấy / Trừ), tổng tiền, thanh toán.
// Nút "Xem N đơn" đếm trực tiếp trên danh sách đã nạp; Hủy giữ bộ lọc cũ.
public sealed class FrmLocDonHang : KhungBoLoc
{
    private readonly LocDonHang loc;
    private readonly IReadOnlyList<string> tatCaTrangThai;
    private readonly Func<LocDonHang, int> dem;
    private readonly ONgay ngay;
    private readonly ChonNhieu trangThai;
    private readonly OKhoang tien;
    private readonly RadioButton[] thanhToan;

    /// <summary>Bộ lọc người dùng chọn khi bấm "Xem N đơn".</summary>
    public LocDonHang KetQua => loc;

    public FrmLocDonHang(LocDonHang hienTai, IReadOnlyList<string> cacTrangThai, Func<LocDonHang, int> demKhop) : base("Bộ lọc đơn hàng", 800, 450)
    {
        loc = hienTai.SaoChep(); tatCaTrangThai = cacTrangThai; dem = demKhop;
        ngay = HangNgay("Ngày đặt");
        trangThai = HangChonNhieu("Trạng thái");
        tien = HangKhoang("Tổng tiền", "đ", "Bỏ trống một ô nghĩa là không giới hạn");
        // mốc theo phân bố tổng tiền đơn thật (phụ kiện < 1 tr, vợt tầm trung 1–5 tr, đơn lớn > 5 tr)
        MocNhanh(tien, ("Dưới 1 triệu", null, 1_000_000), ("1 – 2 triệu", 1_000_000, 2_000_000), ("2 – 5 triệu", 2_000_000, 5_000_000), ("Trên 5 triệu", 5_000_000, null));
        thanhToan = HangCoKhong("Thanh toán", co: "Đã thanh toán", khong: "Chưa thanh toán");
        HoanTat();
    }

    protected override void NapTuLoc()
    {
        NapNgay(ngay, loc.NgayDat, loc.TuNgay, loc.DenNgay);
        NapChonNhieu(trangThai, loc.TruTrangThai, loc.TrangThai, tatCaTrangThai);
        NapKhoang(tien, loc.TongTien);
        NapCoKhong(thanhToan, loc.DaThanhToan);
    }
    protected override void DocVaoLoc()
    {
        (loc.NgayDat, loc.TuNgay, loc.DenNgay) = DocNgay(ngay);
        loc.TruTrangThai = trangThai.Tru.Checked;
        DocKhoang(tien, loc.TongTien);
        loc.DaThanhToan = DocCoKhong(thanhToan);
    }
    protected override (int SoLuong, string DanhTu) KetQuaDem() => (dem(loc), "đơn");
    protected override void XoaLoc() => loc.XoaHet();
}
