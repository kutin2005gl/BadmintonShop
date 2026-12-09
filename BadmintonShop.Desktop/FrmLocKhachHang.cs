using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: cửa sổ "Bộ lọc khách hàng" theo mockup Bản cuối – Bộ lọc: tỉnh/thành (Lấy / Trừ), ngày tạo tài khoản, có email, có SĐT,
// tổng chi tiêu, số đơn đã mua. Nút "Xem N khách" đếm trực tiếp trên danh sách đã nạp; Hủy giữ bộ lọc cũ.
public sealed class FrmLocKhachHang : KhungBoLoc
{
    private readonly LocKhach loc;
    private readonly IReadOnlyList<string> tatCaTinh;
    private readonly Func<LocKhach, int> dem;
    private readonly ChonNhieu tinh;
    private readonly ONgay ngay;
    private readonly RadioButton[] email, sdt;
    private readonly OKhoang chiTieu, soDon;

    /// <summary>Bộ lọc người dùng chọn khi bấm "Xem N khách".</summary>
    public LocKhach KetQua => loc;

    public FrmLocKhachHang(LocKhach hienTai, IReadOnlyList<string> cacTinh, Func<LocKhach, int> demKhop) : base("Bộ lọc khách hàng", 800, 560)
    {
        loc = hienTai.SaoChep(); tatCaTinh = cacTinh; dem = demKhop;
        tinh = HangChonNhieu("Tỉnh/Thành");
        ngay = HangNgay("Ngày tạo tài khoản");
        email = HangCoKhong("Có email");
        sdt = HangCoKhong("Có SĐT");
        chiTieu = HangKhoang("Tổng chi tiêu", "đ", "Chỉ tính đơn đã hoàn thành");
        MocNhanh(chiTieu, ("Dưới 1 triệu", null, 1_000_000), ("1 – 5 triệu", 1_000_000, 5_000_000), ("5 – 10 triệu", 5_000_000, 10_000_000), ("Trên 10 triệu", 10_000_000, null));
        soDon = HangKhoang("Số đơn hoàn thành", "đơn", "Chỉ tính đơn đã hoàn thành");
        HoanTat();
    }

    protected override void NapTuLoc()
    {
        NapChonNhieu(tinh, loc.TruTinh, loc.Tinh, tatCaTinh);
        NapNgay(ngay, loc.NgayTao, loc.TuNgay, loc.DenNgay);
        NapCoKhong(email, loc.CoEmail); NapCoKhong(sdt, loc.CoSdt);
        NapKhoang(chiTieu, loc.ChiTieu); NapKhoang(soDon, loc.SoDon);
    }
    protected override void DocVaoLoc()
    {
        loc.TruTinh = tinh.Tru.Checked;
        (loc.NgayTao, loc.TuNgay, loc.DenNgay) = DocNgay(ngay);
        loc.CoEmail = DocCoKhong(email); loc.CoSdt = DocCoKhong(sdt);
        DocKhoang(chiTieu, loc.ChiTieu); DocKhoang(soDon, loc.SoDon);
    }
    protected override (int SoLuong, string DanhTu) KetQuaDem() => (dem(loc), "khách");
    protected override void XoaLoc() => loc.XoaHet();
}
