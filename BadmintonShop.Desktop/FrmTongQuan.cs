using System.Data;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: trang Tổng quan theo bản thiết kế Figma: 4 thẻ số liệu, biểu đồ doanh thu + trạng thái đơn, đơn gần đây,
// hàng cần bổ sung và thao tác nhanh. Bộ chọn kỳ (7 ngày / 30 ngày / Năm nay) và nút Làm mới nằm ở dòng tiêu đề.
public class FrmTongQuan : Form, ITrangCoTieuDe
{
    private static readonly string[] TenKy = ["7 ngày", "30 ngày", "Năm nay"];
    // Chiều cao tối thiểu (96 dpi): thẻ số liệu, biểu đồ, hàng dưới
    private static readonly int[] CaoDong = [132, 330, 330];
    private readonly Panel cuon = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly TableLayoutPanel body = new() { ColumnCount = 1, RowCount = 3 };
    private readonly ChonDoan kyXem = new(TenKy) { AccessibleName = "Khoảng thời gian" };
    private readonly Button lamMoi;
    private readonly TheSoLieu theDoanhThu = new("", "Doanh thu hôm nay", Color.FromArgb(21, 128, 61), Color.FromArgb(232, 247, 238)),
        theCho = new("", "Đơn chờ xác nhận", Color.FromArgb(194, 65, 12), Color.FromArgb(255, 241, 230)),
        theDangBan = new("", "Sản phẩm đang bán", Color.FromArgb(29, 78, 216), Color.FromArgb(232, 240, 254)),
        theTon = new("", "Tồn thấp / hết hàng", Color.FromArgb(71, 85, 105), Color.FromArgb(241, 245, 249));
    private readonly BieuDoDoanhThu bieuDo = new();
    private readonly BieuDoTrangThai trangThai = new();
    private readonly DataGridView orders = Sv4Ui.Luoi();
    private readonly Panel dsTon = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ShopTheme.Surface };
    private readonly List<Image> anhDangDung = new();
    private DataTable? sapHet;
    private bool daKhoiTao;

    public string? PhuDe => null;
    public IReadOnlyList<Control> NutTieuDe => [kyXem, lamMoi];
    public event EventHandler? TieuDeDoi { add { } remove { } }

    // TV1: khởi tạo bố cục Tổng quan và nối nút Làm mới với chế độ tải lại bắt buộc
    public FrmTongQuan()
    {
        Text = "Tổng quan"; AutoScaleMode = AutoScaleMode.Font; BackColor = ShopTheme.Background;
        lamMoi = ShopTheme.Nut(new Button { Text = "Làm mới" }, ShopTheme.KieuNut.Phu, "");
        lamMoi.Click += (_, _) => Tai(lamMoiBatBuoc: true);
        kyXem.DaChon += (_, _) => Tai();
        body.Padding = new Padding(S(26), 0, S(22), S(12)); body.BackColor = ShopTheme.Background;
        foreach (var cao in CaoDong) body.RowStyles.Add(new RowStyle(SizeType.Absolute, S(cao)));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var the = Hang(25, 25, 25, 25);
        TheSoLieu[] cacThe = [theDoanhThu, theCho, theDangBan, theTon];
        for (int i = 0; i < cacThe.Length; i++) Dat(the, cacThe[i], i);
        theCho.NoiBat = true;
        if (PhienDangNhap.CoQuyen(ChucNang.DonHangPOS)) theCho.LienKet = () => KhungChinh?.MoTrangDonHang();

        var giua = Hang(66, 34); Dat(giua, bieuDo, 0); Dat(giua, trangThai, 1);

        var duoi = Hang(66, 34);
        Dat(duoi, DonGanDay(), 0);
        var cotPhai = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, BackColor = ShopTheme.Background, Margin = Padding.Empty };
        cotPhai.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); cotPhai.RowStyles.Add(new RowStyle(SizeType.Absolute, S(176)));
        cotPhai.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var ton = TheMuc($"Cần bổ sung (tồn ≤ {QuyTacBanHang.NguongSapHet})", dsTon);
        ton.Dock = DockStyle.Fill; ton.Margin = new Padding(0, 0, 0, S(14)); cotPhai.Controls.Add(ton, 0, 0);
        var nhanh = ThaoTacNhanh(); nhanh.Dock = DockStyle.Fill; nhanh.Margin = Padding.Empty; cotPhai.Controls.Add(nhanh, 0, 1);
        Dat(duoi, cotPhai, 1);

        body.Controls.Add(the, 0, 0); body.Controls.Add(giua, 0, 1); body.Controls.Add(duoi, 0, 2);
        body.Dock = DockStyle.Top; cuon.Controls.Add(body); Controls.Add(cuon);
        cuon.Resize += (_, _) => BoTri();
        ShopTheme.Apply(this);
    }

    private int S(int v) => LogicalToDeviceUnits(v);

    // TV1: cửa sổ cao thì chia phần dư cho biểu đồ và hàng dưới, cửa sổ thấp thì cuộn dọc
    private void BoTri()
    {
        int toiThieu = CaoDong.Sum(S) + body.Padding.Vertical, du = Math.Max(0, cuon.ClientSize.Height - toiThieu);
        body.RowStyles[1].Height = S(CaoDong[1]) + du / 2; body.RowStyles[2].Height = S(CaoDong[2]) + du - du / 2;
        body.Height = toiThieu + du;
    }

    private static TableLayoutPanel Hang(params int[] phanTram)
    {
        var hang = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = phanTram.Length, RowCount = 1, Margin = Padding.Empty, BackColor = ShopTheme.Background };
        foreach (var p in phanTram) hang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, p));
        hang.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return hang;
    }
    private void Dat(TableLayoutPanel hang, Control c, int cot)
    {
        c.Dock = DockStyle.Fill; c.Margin = new Padding(S(6), S(6), S(6), S(8)); hang.Controls.Add(c, cot, 0);
    }

    // TV1: khối "Đơn hàng gần đây": tiêu đề nằm trên nền trang, bảng nằm trong thẻ, liên kết Xem tất cả
    private Control DonGanDay()
    {
        var khoi = new Panel { BackColor = ShopTheme.Background };
        var dau = new Panel { Dock = DockStyle.Top, Height = S(40), BackColor = ShopTheme.Background };
        dau.Controls.Add(new Label { Text = "Đơn hàng gần đây", Dock = DockStyle.Left, AutoSize = true, Font = ShopTheme.Face("Segoe UI", 12.5f, FontStyle.Bold), ForeColor = ShopTheme.Ink, Padding = new Padding(0, S(6), 0, 0) });
        if (PhienDangNhap.CoQuyen(ChucNang.DonHangPOS)) dau.Controls.Add(LienKet("Xem tất cả  →", "Xem tất cả đơn hàng", m => m.MoTrangDonHang()));
        var the = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(1, S(6), 1, S(6)) };
        orders.Dock = DockStyle.Fill; the.Controls.Add(orders);
        khoi.Controls.Add(the); khoi.Controls.Add(dau);
        return khoi;
    }

    private LinkLabel LienKet(string chu, string ten, Action<FrmMain> mo)
    {
        var l = new LinkLabel { Text = chu, Dock = DockStyle.Right, AutoSize = true, LinkBehavior = LinkBehavior.HoverUnderline, Padding = new Padding(0, S(8), 0, 0),
            Font = ShopTheme.Face("Segoe UI Semibold", 10), LinkColor = ShopTheme.Accent, ActiveLinkColor = ShopTheme.Accent, VisitedLinkColor = ShopTheme.Accent, AccessibleName = ten };
        l.LinkClicked += (_, _) => { if (KhungChinh is { } main) mo(main); };
        return l;
    }

    // TV1: thẻ có tiêu đề đậm và nội dung bên dưới
    private TheTrang TheMuc(string tieuDe, Control noiDung)
    {
        var the = new TheTrang { Padding = new Padding(S(22), S(16), S(22), S(14)) };
        var dau = new Label { Text = tieuDe, Dock = DockStyle.Top, Height = S(34), Font = ShopTheme.Face("Segoe UI", 12.5f, FontStyle.Bold), ForeColor = ShopTheme.Ink, BackColor = ShopTheme.Surface, UseMnemonic = false };
        noiDung.Dock = DockStyle.Fill; the.Controls.Add(noiDung); the.Controls.Add(dau);
        return the;
    }

    // TV1: thẻ "Thao tác nhanh": 4 nút theo quyền (bán tại quầy, lập phiếu nhập, thêm sản phẩm, duyệt đánh giá)
    private TheTrang ThaoTacNhanh()
    {
        var luoi = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, BackColor = ShopTheme.Surface };
        luoi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); luoi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        luoi.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); luoi.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        (string Chu, string Icon, ChucNang Quyen, Action Lam)[] ds =
        [
            ("Bán tại quầy", "", ChucNang.DonHangPOS, () => KhungChinh?.MoTrangPOS()),
            ("Lập phiếu nhập", "", ChucNang.NhaCungCapPhieuNhap, LapPhieuNhap),
            ("Thêm sản phẩm", "", ChucNang.SanPhamDanhMucKhuyenMai, ThemSanPham),
            ("Duyệt đánh giá", "", ChucNang.ThongKeBinhLuan, () => KhungChinh?.MoTrangDanhGia()),
        ];
        int i = 0;
        foreach (var (chu, icon, quyen, lam) in ds)
        {
            var b = ShopTheme.Nut(new Button { Text = chu, Dock = DockStyle.Fill, Margin = new Padding(i % 2 == 0 ? 0 : S(6), i < 2 ? 0 : S(6), i % 2 == 0 ? S(6) : 0, 0),
                TextAlign = ContentAlignment.MiddleLeft, Enabled = PhienDangNhap.CoQuyen(quyen) }, ShopTheme.KieuNut.Phu, icon, new Size(S(140), S(46)));
            b.Click += (_, _) => lam();
            luoi.Controls.Add(b, i % 2, i / 2); i++;
        }
        return TheMuc("Thao tác nhanh", luoi);
    }

    private FrmMain? KhungChinh => Application.OpenForms.OfType<FrmMain>().FirstOrDefault();

    // TV1: chuẩn bị bảng và bố cục trước khi nạp dữ liệu lần đầu
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (DesignMode) return;
        KieuBangDon(); BoTri();
        daKhoiTao = true;
        Tai();
    }

    // TV1: kiểm tra snapshot mỗi lần Tổng quan hiện lại trong khung chính
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && daKhoiTao) Tai();
    }

    // TV1: bảng đơn gần đây: dòng cao, không kẻ sọc; trạng thái vẽ thành huy hiệu (ShopTheme)
    private void KieuBangDon()
    {
        orders.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        orders.RowTemplate.MinimumHeight = S(20); orders.RowTemplate.Height = S(52);
        orders.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        orders.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        orders.ColumnHeadersHeight = S(44);
        orders.ColumnHeadersDefaultCellStyle.BackColor = ShopTheme.Surface; orders.ColumnHeadersDefaultCellStyle.SelectionBackColor = ShopTheme.Surface;
        orders.DefaultCellStyle.SelectionBackColor = ShopTheme.AccentSoft;
        orders.ScrollBars = ScrollBars.Vertical; orders.AllowUserToResizeRows = false;
        orders.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) KhungChinh?.MoTrangDonHang(); };
    }

    // TV1: tính số ngày của kỳ đã chọn theo ngày dùng để tải snapshot
    private int SoNgay(DateTime ngay) => kyXem.Chon switch { 0 => 7, 1 => 30, _ => ngay.DayOfYear };
    private string TenKyChon() => kyXem.Chon switch { 0 => "7 ngày gần nhất", 1 => "30 ngày gần nhất", _ => "năm nay" };

    // TV1: nạp snapshot Tổng quan và hiển thị giờ lấy dữ liệu gốc cùng trạng thái dùng lại
    private async void Tai(bool lamMoiBatBuoc = false)
    {
        // Đối chiếu lại tài khoản/vai trò với CSDL mỗi lần tự tải khi màn hiện lại (quyền có thể bị hạ ở máy khác)
        if (ShopTheme.IsBusy(this) || !PhienDangNhap.CoQuyen(ChucNang.DonHangPOS) || !QuyenForm.DuQuyen(ChucNang.DonHangPOS)) return;
        bool report = PhienDangNhap.CoQuyen(ChucNang.ThongKeBinhLuan), product = PhienDangNhap.CoQuyen(ChucNang.SanPhamDanhMucKhuyenMai);
        var today = DateTime.Today; int soNgay = SoNgay(today); var ky = TenKyChon();
        lamMoi.Enabled = kyXem.Enabled = false;
        try
        {
            await ShopTheme.Load(this, () => TongQuanService.TaiTrongPhien(today, report, product, soNgay, lamMoiBatBuoc), ketQua =>
            {
                var data = ketQua.DuLieu;
                GanThe(data, report, product);
                bieuDo.Gan(data.TheoNgay, data.TongKy, data.TongKyTruoc, report, ky);
                trangThai.Gan(data.TrangThaiDon, ky);
                GanDonGanDay(data.DonGanDay);
                sapHet = product ? data.SapHet : null; VeDanhSachTon(product);
            }, status: ketQua => $"Dữ liệu lúc {ketQua.LucTai.ToLocalTime():HH:mm}" +
                (ketQua.DungLai ? " (dùng lại bộ nhớ)" : ""));
        }
        finally
        {
            if (!IsDisposed) lamMoi.Enabled = kyXem.Enabled = true;
        }
    }

    private void GanThe(TongQuanSnapshot d, bool report, bool product)
    {
        var mo = ShopTheme.Muted;
        if (!report) theDoanhThu.Gan("Theo quyền", "Cần quyền thống kê", mo);
        else
        {
            var (ghiChu, mau) = d.DoanhThuHomQua == 0 ? ("Hôm qua chưa có doanh thu", mo)
                : d.DoanhThu >= d.DoanhThuHomQua ? ($"↑ {(d.DoanhThu - d.DoanhThuHomQua) / d.DoanhThuHomQua * 100:0.#}% so với hôm qua", MauTongQuan.Tang)
                : ($"↓ {(d.DoanhThuHomQua - d.DoanhThu) / d.DoanhThuHomQua * 100:0.#}% so với hôm qua", ShopTheme.Danger);
            theDoanhThu.Gan($"{d.DoanhThu:N0} đ", ghiChu, mau);
        }
        theCho.Gan(d.ChoXacNhan.ToString("N0"), d.ChoXacNhan > 0 ? "Xử lý ngay" : "Không có đơn chờ", mo);
        if (d.ChoXacNhan == 0) theCho.LienKet = null;
        else if (PhienDangNhap.CoQuyen(ChucNang.DonHangPOS)) theCho.LienKet = () => KhungChinh?.MoTrangDonHang();
        theCho.NoiBat = d.ChoXacNhan > 0; theCho.Invalidate();
        if (!product) { theDangBan.Gan("Theo quyền", "Cần quyền sản phẩm", mo); theTon.Gan("Theo quyền", "Cần quyền sản phẩm", mo); return; }
        theDangBan.Gan(d.DangBan.ToString("N0"), $"Trên tổng {d.TongSanPham:N0} sản phẩm", mo);
        int het = d.SapHet.AsEnumerable().Count(r => r.Field<int>("SoLuongTon") == 0), sap = d.SapHet.Rows.Count - het;
        theTon.Gan(d.SapHet.Rows.Count.ToString("N0"), d.SapHet.Rows.Count == 0 ? "Kho đang ổn định" : $"{het} hết hàng · {sap} sắp hết",
            d.SapHet.Rows.Count == 0 ? MauTongQuan.Tang : ShopTheme.Danger);
    }

    private void GanDonGanDay(DataTable don)
    {
        orders.DataSource = don;
        foreach (DataGridViewColumn c in orders.Columns)
        {
            c.Visible = c.Name is "MaHD" or "KhachHang" or "NgayLap" or "TongTien" or "TrangThai";
            c.DefaultCellStyle.WrapMode = DataGridViewTriState.False; c.SortMode = DataGridViewColumnSortMode.NotSortable;
            if (!c.Visible) continue;
            (c.HeaderText, c.FillWeight, c.MinimumWidth) = c.Name switch
            {
                "MaHD" => ("Mã đơn", 50f, S(70)), "KhachHang" => ("Khách hàng", 130f, S(110)), "NgayLap" => ("Ngày lập", 110f, S(120)),
                "TongTien" => ("Tổng tiền", 90f, S(105)), _ => ("Trạng thái", 100f, S(130))
            };
            if (c.Name == "MaHD") { c.DefaultCellStyle.Format = "'#'0"; c.DefaultCellStyle.Font = ShopTheme.Face("Segoe UI Semibold", 10.5f); c.DefaultCellStyle.ForeColor = ShopTheme.Accent; }
            if (c.Name == "TongTien") c.DefaultCellStyle.Font = ShopTheme.Face("Segoe UI Semibold", 10.5f);
        }
        orders.ClearSelection();
    }

    // TV1: danh sách sản phẩm sắp hết; trống thì hiện dấu tích xanh "Tất cả sản phẩm còn đủ hàng" như bản thiết kế
    private void VeDanhSachTon(bool coQuyen)
    {
        dsTon.SuspendLayout();
        while (dsTon.Controls.Count > 0) dsTon.Controls[0].Dispose();
        foreach (var anh in anhDangDung) anh.Dispose();
        anhDangDung.Clear();
        if (!coQuyen || sapHet == null || sapHet.Rows.Count == 0)
        {
            var trong = new Panel { Dock = DockStyle.Fill, BackColor = ShopTheme.Surface };
            trong.Paint += (_, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int o = S(46), y = Math.Max(0, (trong.Height - o - S(52)) / 2); var c = new Rectangle((trong.Width - o) / 2, y, o, o);
                using (var b = new SolidBrush(Color.FromArgb(232, 247, 238))) g.FillEllipse(b, c);
                Ve.BieuTuong(g, coQuyen ? "" : "", 14, c, MauTongQuan.Tang);
                Ve.Chu(g, coQuyen ? "Tất cả sản phẩm còn đủ hàng" : "Chỉ hiển thị cho tài khoản có quyền sản phẩm", ShopTheme.Face("Segoe UI Semibold", 10.5f), new Rectangle(0, c.Bottom + S(10), trong.Width, S(22)), ShopTheme.Ink, TextFormatFlags.HorizontalCenter);
                if (coQuyen) Ve.Chu(g, "Không có sản phẩm nào dưới ngưỡng tồn kho", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(0, c.Bottom + S(32), trong.Width, S(20)), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);
            };
            dsTon.Controls.Add(trong);
        }
        else
        {
            bool nhap = PhienDangNhap.CoQuyen(ChucNang.NhaCungCapPhieuNhap);
            foreach (var row in sapHet.AsEnumerable().Take(20).Reverse()) dsTon.Controls.Add(DongTon(row, nhap));
        }
        dsTon.ResumeLayout();
    }

    private Control DongTon(DataRow row, bool nhap)
    {
        int ma = row.Field<int>("MaSP"), ton = row.Field<int>("SoLuongTon");
        string ten = row.Field<string>("TenSP")!;
        var anh = TaiAnh(row.Field<string?>("HinhAnh"));
        var dong = new Panel { Dock = DockStyle.Top, Height = S(60), BackColor = ShopTheme.Surface, AccessibleName = $"{ten}, tồn {ton}" };
        dong.Paint += (_, e) =>
        {
            var g = e.Graphics; int o = S(40), y = (dong.Height - o) / 2; var r = new Rectangle(0, y, o, o);
            if (anh != null) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(anh, r); }
            else VeChung.AnhGiuCho(g, r, ma, S(8));
            int x = o + S(12), w = dong.Width - x - (nhap ? S(110) : 0);
            Ve.Chu(g, ten, ShopTheme.Face("Segoe UI Semibold", 10), new Rectangle(x, y, w, S(20)), ShopTheme.Ink);
            Ve.Chu(g, ton == 0 ? "Hết hàng" : $"Còn {ton}", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(x, y + S(20), w, S(20)), ShopTheme.Danger);
            using var p = new Pen(ShopTheme.Line); g.DrawLine(p, 0, dong.Height - 1, dong.Width, dong.Height - 1);
        };
        if (nhap)
        {
            var nut = ShopTheme.Nut(new Button { Text = "Nhập hàng", Anchor = AnchorStyles.Right | AnchorStyles.Top, AccessibleName = "Nhập hàng " + ten }, ShopTheme.KieuNut.Nhat, null, new Size(S(100), S(34)));
            nut.Click += (_, _) => NhapHang(ma);
            dong.Controls.Add(nut); dong.Resize += (_, _) => nut.Location = new Point(dong.Width - nut.Width, (dong.Height - nut.Height) / 2);
        }
        return dong;
    }

    private Image? TaiAnh(string? khoa)
    {
        try
        {
            var path = KhoAnhSanPham.DuongDanDayDu(khoa);
            if (path == null || !File.Exists(path)) return null;
            var anh = AnhSanPham.Doc(path); anhDangDung.Add(anh); return anh;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { return null; }
    }

    private void NhapHang(int maSP)
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhaCungCapPhieuNhap)) return;
        using var frm = new FrmPhieuNhap { MaSPChonSan = maSP };
        if (frm.ShowDialog(this) == DialogResult.OK) Tai();
    }
    private void LapPhieuNhap()
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhaCungCapPhieuNhap)) return;
        using var frm = new FrmPhieuNhap();
        if (frm.ShowDialog(this) == DialogResult.OK) Tai();
    }
    private void ThemSanPham()
    {
        if (!QuyenForm.DuQuyen(ChucNang.SanPhamDanhMucKhuyenMai)) return;
        using var f = new FrmSanPhamSua { MaSanPham = 0 };
        if (f.ShowDialog(this) == DialogResult.OK) Tai();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { foreach (var anh in anhDangDung) anh.Dispose(); anhDangDung.Clear(); }
    }
}
