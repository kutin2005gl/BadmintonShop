using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

public partial class FrmMain
{
    private sealed record NavItem(string Group, string Glyph, string Text, Action Action, Type? Page);

    private readonly Dictionary<Type, Form> pages = new();
    private readonly Dictionary<Type, NavButton> navigation = new();
    private readonly List<NavItem> navItems = new();
    private Panel workspace = null!;
    private Label screenTitle = null!, screenSub = null!;
    private FlowLayoutPanel headerActions = null!;
    private ITrangCoTieuDe? trangTieuDe;
    private readonly System.Windows.Forms.Timer demTimer = new() { Interval = 60_000 };
    private bool dangDem;
    private Form? currentPage;
    private Type? currentType;
    private bool daXacNhanDong;

    // TV1: dựng danh sách mục điều hướng theo quyền, rồi dựng khung
    private void TaoKhungMoi()
    {
        Controls.Remove(lblChao); Controls.Remove(menuStrip); Controls.Remove(statusStrip);
        MainMenuStrip = null;
        Font = new Font("Segoe UI", 10);
        MinimumSize = new Size(900, 600);
        workspace = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        workspace.Resize += (_, _) => BoTriTrang();
        Controls.Add(workspace);

        void Add(string group, string glyph, string text, Action action, Type? type = null) => navItems.Add(new NavItem(group, glyph, text, action, type));
        // Mã icon: Segoe MDL2 Assets (Home, Shop, Bullets, Tag, Cart, Document, People, Download, Package, Chart, Star, Contact, Lock, Restore, Power)
        if (PhienDangNhap.CoQuyen(ChucNang.DonHangPOS)) Add("CỬA HÀNG", "", "Tổng quan", () => HienTrang(typeof(FrmTongQuan), () => new FrmTongQuan()), typeof(FrmTongQuan));
        if (PhienDangNhap.CoQuyen(ChucNang.SanPhamDanhMucKhuyenMai))
        {
            Add("CỬA HÀNG", "", "Sản phẩm", () => mnuDsSanPham_Click(this, EventArgs.Empty), typeof(FrmSanPham));
            Add("CỬA HÀNG", "", "Danh mục", () => mnuDanhMuc_Click(this, EventArgs.Empty), typeof(FrmDanhMuc));
            Add("CỬA HÀNG", "", "Khuyến mãi", () => mnuKhuyenMai.PerformClick(), typeof(FrmKhuyenMai));
        }
        if (PhienDangNhap.CoQuyen(ChucNang.DonHangPOS))
        {
            Add("BÁN HÀNG", "", "Đơn hàng", () => mnuDonHang_Click(this, EventArgs.Empty), typeof(FrmDonHang));
            Add("BÁN HÀNG", "", "Bán tại quầy", () => mnuPOS_Click(this, EventArgs.Empty), typeof(FrmPOS));
            Add("BÁN HÀNG", "", "Khách hàng", () => MoForm<FrmKhachHang>(ChucNang.DonHangPOS), typeof(FrmKhachHang));
        }
        if (PhienDangNhap.CoQuyen(ChucNang.NhaCungCapPhieuNhap))
        {
            Add("NHẬP HÀNG", "", "Phiếu nhập", () => mnuPhieuNhap_Click(this, EventArgs.Empty), typeof(FrmDanhSachPhieuNhap));
            Add("NHẬP HÀNG", "", "Nhà cung cấp", () => mnuNhaCungCap_Click(this, EventArgs.Empty), typeof(FrmNhaCungCap));
        }
        if (PhienDangNhap.CoQuyen(ChucNang.ThongKeBinhLuan))
        {
            Add("BÁO CÁO", "", "Thống kê", () => mnuThongKe_Click(this, EventArgs.Empty), typeof(FrmThongKe));
            // SV2: Quản lý đánh giá sản phẩm
            Add("BÁO CÁO", "", "Đánh giá", () => mnuQuanLyDanhGia_Click(this, EventArgs.Empty), typeof(FrmQuanLyDanhGia));
        }
        if (PhienDangNhap.CoQuyen(ChucNang.NhanVienTaiKhoan)) Add("HỆ THỐNG", "", "Nhân viên & tài khoản", () => mnuNhanVien_Click(this, EventArgs.Empty), typeof(FrmNhanVien));
        Add("HỆ THỐNG", "", "Đổi mật khẩu", () => mnuDoiMatKhau_Click(this, EventArgs.Empty));
        if (PhienDangNhap.CoQuyen(ChucNang.SaoLuuPhucHoi)) Add("HỆ THỐNG", "", "Sao lưu & phục hồi", () => mnuSaoLuu_Click(this, EventArgs.Empty));

        // Trang đầu: mục điều hướng đầu tiên mà vai trò được phép (Tổng quan nếu có quyền, thủ kho thì Phiếu nhập)
        Shown += (_, _) => navItems.FirstOrDefault(n => n.Page != null)?.Action();
        FormClosing += (_, e) => { if (!daXacNhanDong && !ChoPhepDong()) e.Cancel = true; };
        DungKhung();
    }

    // TV1: mo trang don hang tu lien ket tren trang tong quan
    internal void MoTrangDonHang() => mnuDonHang_Click(this, EventArgs.Empty);

    // TV1: mo trang san pham tu lien ket tren trang tong quan
    internal void MoTrangSanPham() => mnuDsSanPham_Click(this, EventArgs.Empty);

    // TV1: dựng khung chính theo bản thiết kế: thanh bên trắng bên trái, tiêu đề + mô tả trang nằm trên nền trang
    private void DungKhung()
    {
        var t = ShopTheme.Current;
        BackColor = t.Bg; ForeColor = t.Ink; workspace.BackColor = t.Bg;

        var header = new Panel { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(100), BackColor = t.Bg, Padding = new Padding(LogicalToDeviceUnits(32), LogicalToDeviceUnits(22), LogicalToDeviceUnits(28), LogicalToDeviceUnits(4)) };
        var hang = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = t.Bg, Margin = Padding.Empty };
        hang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); hang.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var chu = new Panel { Dock = DockStyle.Fill, BackColor = t.Bg, Margin = Padding.Empty };
        screenSub = new Label { Dock = DockStyle.Top, AutoSize = false, Height = LogicalToDeviceUnits(26), AutoEllipsis = true, BackColor = t.Bg, ForeColor = t.Muted,
            Font = ShopTheme.Face("Segoe UI", 11f), TextAlign = ContentAlignment.TopLeft, UseMnemonic = false };
        screenTitle = new Label { Dock = DockStyle.Top, AutoSize = false, Height = LogicalToDeviceUnits(44), AutoEllipsis = true, BackColor = t.Bg, ForeColor = t.Ink,
            Font = ShopTheme.TitleFace(21), TextAlign = ContentAlignment.BottomLeft, Text = "Tổng quan", UseMnemonic = false };
        chu.Controls.Add(screenSub); chu.Controls.Add(screenTitle);
        headerActions = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = t.Bg, Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Margin = new Padding(8, LogicalToDeviceUnits(6), 0, 0) };
        hang.Controls.Add(chu, 0, 0); hang.Controls.Add(headerActions, 1, 0);
        header.Controls.Add(hang);

        DungThanhBen(header, t);
        Controls.SetChildIndex(workspace, 0);

        demTimer.Tick += (_, _) => CapNhatSoDem();
        Shown += (_, _) => { CapNhatSoDem(); demTimer.Start(); };
        FormClosed += (_, _) => demTimer.Dispose();
    }

    // TV1: đưa nút và dòng mô tả của trang lên dòng tiêu đề; bỏ nút của trang trước (không hủy, trang vẫn giữ trong bộ nhớ)
    private void GanTieuDe(Form page, Type type)
    {
        if (trangTieuDe != null) trangTieuDe.TieuDeDoi -= TieuDeTrangDoi;
        headerActions.SuspendLayout();
        foreach (Control c in headerActions.Controls.Cast<Control>().ToArray()) headerActions.Controls.Remove(c);
        trangTieuDe = page as ITrangCoTieuDe;
        if (trangTieuDe != null)
        {
            foreach (var c in trangTieuDe.NutTieuDe) { c.Margin = new Padding(LogicalToDeviceUnits(10), 0, 0, 0); headerActions.Controls.Add(c); }
            trangTieuDe.TieuDeDoi += TieuDeTrangDoi;
        }
        headerActions.ResumeLayout();
        screenSub.Text = trangTieuDe?.PhuDe ?? PhuDe(type);
    }
    private void TieuDeTrangDoi(object? sender, EventArgs e)
    {
        if (sender is ITrangCoTieuDe tr && ReferenceEquals(tr, trangTieuDe) && currentType != null) screenSub.Text = tr.PhuDe ?? PhuDe(currentType);
    }

    // TV1: mo trang ban tai quay tu nut "Tao don tai quay" o trang don hang
    internal void MoTrangPOS() => mnuPOS_Click(this, EventArgs.Empty);

    // TV1: mo trang danh gia tu the Thao tac nhanh o trang tong quan
    internal void MoTrangDanhGia() => mnuQuanLyDanhGia_Click(this, EventArgs.Empty);

    // TV1: dòng mô tả dưới tiêu đề từng trang (theo bản thiết kế)
    private static string PhuDe(Type type)
    {
        var hom = DateTime.Today;
        return type.Name switch
        {
            nameof(FrmTongQuan) => $"{ShopTheme.Vietnamese.TextInfo.ToTitleCase(hom.ToString("dddd", ShopTheme.Vietnamese))}, {hom:dd/MM/yyyy} · Tình hình cửa hàng hôm nay",
            nameof(FrmSanPham) => "Tồn kho chỉ xem, nhập hàng qua Phiếu nhập",
            nameof(FrmDanhMuc) => "Nhóm sản phẩm hiển thị trên web và quầy bán",
            nameof(FrmKhuyenMai) => "Giảm giá theo sản phẩm, theo hóa đơn và mã voucher",
            nameof(FrmDonHang) => "Xử lý đơn online và đơn tại quầy",
            nameof(FrmPOS) => $"Ca làm việc: {PhienDangNhap.HoTen}",
            nameof(FrmKhachHang) => "Thông tin và lịch sử mua hàng của khách",
            nameof(FrmDanhSachPhieuNhap) => "Nhập hàng vào kho từ nhà cung cấp",
            nameof(FrmNhaCungCap) => "Danh sách đối tác cung cấp hàng",
            nameof(FrmThongKe) => "Doanh thu, chi nhập hàng và tình hình bán",
            nameof(FrmQuanLyDanhGia) => "Duyệt đánh giá sản phẩm của khách",
            nameof(FrmNhanVien) => "Hồ sơ nhân viên và tài khoản đăng nhập",
            _ => ""
        };
    }

    // TV1: tiêu đề trang; trang Tổng quan chào người dùng theo buổi như bản thiết kế
    private static string TieuDe(Type type, Form page)
    {
        if (type == typeof(FrmTongQuan))
        {
            int h = DateTime.Now.Hour;
            var buoi = h < 11 ? "sáng" : h < 13 ? "trưa" : h < 18 ? "chiều" : "tối";
            return $"Chào buổi {buoi}, {PhienDangNhap.HoTen}";
        }
        if (type == typeof(FrmPOS)) return "Bán tại quầy";
        if (type == typeof(FrmQuanLyDanhGia)) return "Đánh giá sản phẩm";
        return page.Text.Replace("&&", "&");
    }

    // TV1: đếm đơn chờ xác nhận và đánh giá chờ duyệt cho số đếm trên thanh bên (chạy nền, lỗi CSDL thì bỏ qua)
    private async void CapNhatSoDem()
    {
        if (dangDem || IsDisposed) return;
        dangDem = true;
        try
        {
            bool don = navigation.ContainsKey(typeof(FrmDonHang)), dg = navigation.ContainsKey(typeof(FrmQuanLyDanhGia));
            var (soDon, soDg) = await Task.Run(() => (don ? new BadmintonShop.Core.DataAccess.HoaDonRepository().DemChoXacNhan() : 0,
                                                      dg ? new BadmintonShop.Core.DataAccess.DanhGiaRepository().DemChoDuyet() : 0));
            if (IsDisposed) return;
            if (navigation.TryGetValue(typeof(FrmDonHang), out var b1)) b1.Badge = soDon;
            if (navigation.TryGetValue(typeof(FrmQuanLyDanhGia), out var b2)) b2.Badge = soDg;
        }
        catch (Exception ex) { LifecycleDiagnostics.Record("Badge count failed: " + ex.GetBaseException().Message); }
        finally { dangDem = false; }
    }

    // TV1: thanh điều hướng dọc bên trái: logo, nhóm mục, thẻ người dùng ở đáy
    private void DungThanhBen(Panel header, ThemeDef t)
    {
        int s(int v) => LogicalToDeviceUnits(v);
        var side = new Panel { Dock = DockStyle.Left, Width = s(256), BackColor = t.NavBg };
        side.Paint += (_, e) => { using var p = new Pen(t.Line); e.Graphics.DrawLine(p, side.Width - 1, 0, side.Width - 1, side.Height); };
        var clip = new Panel { Dock = DockStyle.Fill, BackColor = t.NavBg };
        var links = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = t.NavBg, Padding = new Padding(0, 0, s(8), s(8)) };
        // DSK-04: thanh cuộn dọc hiện khi cửa sổ thấp (không còn giấu ra ngoài); nút co theo vùng nhìn thấy
        void SizeLinks() => links.SetBounds(0, 0, clip.Width, clip.Height);
        clip.Resize += (_, _) => SizeLinks(); clip.Controls.Add(links); SizeLinks();
        links.MouseEnter += (_, _) => links.Focus();
        var brand = new ChuThuongHieu { Dock = DockStyle.Top };
        var user = new TheNguoiDung(PhienDangNhap.HoTen, PhanQuyen.TenVaiTro(PhienDangNhap.VaiTro), () => mnuDangXuat_Click(this, EventArgs.Empty)) { Dock = DockStyle.Bottom };
        string? last = null;
        foreach (var item in navItems)
        {
            if (item.Group != last)
            {
                last = item.Group;
                links.Controls.Add(new Label { Text = item.Group, AutoSize = true, ForeColor = Mix(t.NavMuted, t.NavBg, 0.15f), BackColor = t.NavBg, Margin = new Padding(s(22), s(14), 0, s(4)), Font = ShopTheme.Face("Segoe UI Semibold", 8.5f) });
            }
            var b = new NavButton(item.Glyph, item.Text) { Width = side.Width - s(18), Height = s(42), Margin = new Padding(0, 1, 0, 1) };
            b.Click += (_, _) => item.Action();
            links.Controls.Add(b); if (item.Page != null) navigation[item.Page] = b;
        }
        // Co chiều cao nút theo chiều cao cửa sổ để thanh điều hướng không phải cuộn (tối thiểu 34px)
        void Fit()
        {
            var buttons = links.Controls.OfType<NavButton>().ToList(); if (buttons.Count == 0) return;
            int fixedPart = links.Controls.Cast<Control>().Where(c => c is not NavButton).Sum(c => c.Height + c.Margin.Vertical) + links.Padding.Vertical;
            int per = (links.ClientSize.Height - fixedPart) / buttons.Count - buttons[0].Margin.Vertical;
            foreach (var b in buttons) b.Height = Math.Clamp(per, s(34), s(42));
        }
        // TV1: khớp bề rộng nút với vùng nhìn thấy (trừ thanh cuộn khi có)
        void FitWidth() { int w = Math.Max(s(60), links.ClientSize.Width - links.Padding.Right); foreach (var nb in links.Controls.OfType<NavButton>()) if (nb.Width != w) nb.Width = w; }
        links.Resize += (_, _) => { Fit(); FitWidth(); };
        links.ClientSizeChanged += (_, _) => FitWidth();
        side.Controls.Add(clip); side.Controls.Add(user); side.Controls.Add(brand);
        Controls.Add(header); Controls.Add(side);
    }

    // TV1: tô sáng mục điều hướng của trang đang xem
    private void MarkActive()
    {
        foreach (var (page, button) in navigation) button.Active = page == currentType;
    }

    // TV1: trộn hai màu theo tỉ lệ, dùng cho chữ phụ trên thanh trên
    private static Color Mix(Color a, Color b, float toB) => Color.FromArgb((int)(a.R + (b.R - a.R) * toB), (int)(a.G + (b.G - a.G) * toB), (int)(a.B + (b.B - a.B) * toB));

    private bool ChoPhepDong()
    {
        if (pages.Values.Any(ShopTheme.IsBusy)) { MessageBox.Show(this, "Có tác vụ đang chạy. Vui lòng chờ hoàn tất trước khi đóng hoặc đăng xuất."); return false; }
        return !pages.Values.OfType<IUnsavedWork>().Any(x => x.HasUnsavedWork) || Sv4Ui.XacNhan(this, "Có dữ liệu chưa lưu hoặc giỏ hàng chưa thanh toán. Đóng ứng dụng và bỏ dữ liệu này?");
    }
    private void HienTrang(Type type, Func<Form> create)
    {
        if(IsDisposed || Disposing)return;
        LifecycleDiagnostics.Record("NAV begin "+type.Name);
        if (!pages.TryGetValue(type, out var page) || page.IsDisposed)
        {
            page = create(); pages[type] = page;
            var ownedPage=page;
            void RemoveClosed(object? sender,EventArgs args)
            {
                if(pages.TryGetValue(type,out var cached) && ReferenceEquals(cached,ownedPage))pages.Remove(type);
                if(ReferenceEquals(currentPage,ownedPage))currentPage=null;
            }
            page.FormClosed+=RemoveClosed;page.Disposed+=RemoveClosed;
            ShopTheme.Apply(page); page.TopLevel = false; page.FormBorderStyle = FormBorderStyle.None;
            page.AutoScroll = true; workspace.Controls.Add(page);
        }
        if(currentPage is { IsDisposed:false,Disposing:false })currentPage.Hide(); currentPage = page; currentType = type;
        screenTitle.Text = TieuDe(type, page);
        GanTieuDe(page, type);
        MarkActive();
        CapNhatSoDem();
        BoTriTrang(); page.Show(); page.BringToFront();
        LifecycleDiagnostics.Record("NAV shown "+type.Name);
    }
    private void BoTriTrang()
    {
        if (IsDisposed || Disposing || currentPage == null || currentPage.IsDisposed || currentPage.Disposing) return;
        workspace.AutoScrollPosition = Point.Empty;
        var min = currentPage.MinimumSize;
        // Tinh theo kich thuoc ca vung (khong theo ClientSize) de thanh cuon cu khong bi ket lai khi thu nho cua so
        int canRong = Math.Max(780, min.Width), canCao = Math.Max(540, min.Height);
        int truDoc = canCao > workspace.Height - 2 ? SystemInformation.VerticalScrollBarWidth : 0;
        int truNgang = canRong > workspace.Width - 2 ? SystemInformation.HorizontalScrollBarHeight : 0;
        currentPage.Bounds = new Rectangle(0, 0, Math.Max(workspace.Width - 2 - truDoc, canRong), Math.Max(workspace.Height - 2 - truNgang, canCao));
        workspace.PerformLayout();
    }
}
