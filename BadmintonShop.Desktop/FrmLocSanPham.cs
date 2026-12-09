using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: cửa sổ "Bộ lọc sản phẩm" theo mockup Bản cuối – Bộ lọc: giá bán, danh mục, thương hiệu (Lấy / Trừ), tồn kho, đang bán.
// Đếm trực tiếp số sản phẩm khớp trên nút "Xem N sản phẩm"; bấm nút đó mới áp dụng, Hủy giữ bộ lọc cũ.
public sealed class FrmLocSanPham : KhungBoLoc
{
    private readonly Func<LocSanPham, int> dem;
    private readonly IReadOnlyList<string> tatCaDanhMuc, tatCaThuongHieu;
    private readonly LocSanPham loc;
    private readonly OKhoang gia, ton;
    private readonly ChonNhieu danhMuc, thuongHieu;
    private readonly RadioButton[] dangBan;

    /// <summary>Bộ lọc người dùng chọn khi bấm "Xem N sản phẩm".</summary>
    public LocSanPham KetQua => loc;

    public FrmLocSanPham(LocSanPham hienTai, IReadOnlyList<string> danhMucCo, IReadOnlyList<string> thuongHieuCo, Func<LocSanPham, int> demKhop) : base("Bộ lọc sản phẩm", 800, 470)
    {
        loc = hienTai.SaoChep(); tatCaDanhMuc = danhMucCo; tatCaThuongHieu = thuongHieuCo; dem = demKhop;
        // Giá bán: [lớn hơn ˅] [200.000]  [bé hơn ˅] [400.000] đ
        gia = new OKhoang(Kieu("lớn hơn", "từ"), OSo(), Kieu("bé hơn", "đến"), OSo());
        const string goiYGia = "Bỏ trống một ô nghĩa là không giới hạn";
        DangKyKhoang(gia, Hang("Giá bán", Dong(gia.KieuDuoi, gia.Duoi, gia.KieuTren, gia.Tren, Chu("đ")), goiYGia), goiYGia);
        danhMuc = HangChonNhieu("Danh mục");
        thuongHieu = HangChonNhieu("Thương hiệu");
        ton = HangKhoang("Tồn kho", "cái");
        dangBan = HangCoKhong("Đang bán");
        HoanTat();
    }

    protected override void NapTuLoc()
    {
        gia.KieuDuoi.SelectedIndex = loc.GiaDuoiNghiem ? 0 : 1; gia.KieuTren.SelectedIndex = loc.GiaTrenNghiem ? 0 : 1;
        ton.KieuDuoi.SelectedIndex = loc.TonDuoiNghiem ? 1 : 0; ton.KieuTren.SelectedIndex = loc.TonTrenNghiem ? 1 : 0;
        gia.Duoi.Text = So(loc.GiaDuoi); gia.Tren.Text = So(loc.GiaTren); ton.Duoi.Text = So(loc.TonDuoi); ton.Tren.Text = So(loc.TonTren);
        NapChonNhieu(danhMuc, loc.TruDanhMuc, loc.DanhMuc, tatCaDanhMuc);
        NapChonNhieu(thuongHieu, loc.TruThuongHieu, loc.ThuongHieu, tatCaThuongHieu);
        NapCoKhong(dangBan, loc.DangBan);
    }

    // đọc các ô vào bộ lọc (danh sách danh mục / thương hiệu đã cập nhật trực tiếp khi chọn chip)
    protected override void DocVaoLoc()
    {
        loc.GiaDuoi = LocSanPham.DocSo(gia.Duoi.Text); loc.GiaDuoiNghiem = gia.KieuDuoi.SelectedIndex == 0;
        loc.GiaTren = LocSanPham.DocSo(gia.Tren.Text); loc.GiaTrenNghiem = gia.KieuTren.SelectedIndex == 0;
        loc.TonDuoi = LocSanPham.DocSo(ton.Duoi.Text) is decimal a && a <= int.MaxValue ? (int)a : null; loc.TonDuoiNghiem = ton.KieuDuoi.SelectedIndex == 1;
        loc.TonTren = LocSanPham.DocSo(ton.Tren.Text) is decimal b && b <= int.MaxValue ? (int)b : null; loc.TonTrenNghiem = ton.KieuTren.SelectedIndex == 1;
        loc.TruDanhMuc = danhMuc.Tru.Checked; loc.TruThuongHieu = thuongHieu.Tru.Checked;
        loc.DangBan = DocCoKhong(dangBan);
    }
    protected override (int SoLuong, string DanhTu) KetQuaDem() => (dem(loc), "sản phẩm");
    protected override void XoaLoc() => loc.XoaHet();
}
