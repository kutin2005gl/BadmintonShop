using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using ChiTietKM = BadmintonShop.Core.DataAccess.KhuyenMaiQuanLyRepository.ChiTietKhuyenMai;

namespace BadmintonShop.Desktop;

/// <summary>
/// Quan ly chuong trinh khuyen mai (SV3): mot chuong trinh co the co CA BA nhom uu dai —
/// tab San pham, tab Hoa don (nhieu bac), tab Voucher (co sinh ma hang loat) — dung chung ten, thoi han, trang thai.
/// Bo cuc theo ban thiet ke: tab loc + danh sach chuong trinh (co cong tac bat/tat) ben trai; ben phai la thong tin chung va 3 nhom uu dai (sua truc tiep, Delete de xoa dong).
/// </summary>
public class FrmKhuyenMai : Form, IUnsavedWork, ITrangCoTieuDe
{
    private const ChucNang Quyen = ChucNang.SanPhamDanhMucKhuyenMai;

    private readonly KhuyenMaiQuanLyRepository _repo = new();

    private static readonly string[] CacNhom = KhuyenMaiQuanLyRepository.CacLoai;

    private DataGridView luoi = null!;
    private readonly Dictionary<string, DataGridView> luoiCT = new();
    private TabControl tabs = null!;
    private TextBox ten = null!;
    private DateTimePicker tuNgay = null!, denNgay = null!;
    private CheckBox bat = null!;
    private Label nhanMa = null!, nhanChiTiet = null!;
    private HuyHieu badge = null!;
    private Button btnSinh = null!, btnXoa = null!, btnBatTat = null!;
    private readonly Button btnTao;
    private ThanhTab loc = null!, nhomTab = null!;
    private DataTable? danhSach;
    private int locCu;

    private int ma;                                   // 0 = dang them moi
    private ChiTietKM ct = new();
    private DataTable sanPham = new();
    private string original = "";
    private bool dangNap;                             // true khi code dang tu dat gia tri cho form

    public bool HasUnsavedWork => Chup() != original;

    public string? PhuDe => danhSach == null ? null
        : $"{danhSach.Rows.Count:N0} chương trình · {danhSach.AsEnumerable().Count(r => Convert.ToString(r["TrangThai"]) == "Đang áp dụng"):N0} đang áp dụng";
    public IReadOnlyList<Control> NutTieuDe => [btnTao];
    public event EventHandler? TieuDeDoi;

    // TV3: chi dung giao dien trong constructor (khong truy cap CSDL) de VS Designer / mo form khong loi
    // TV1: ghi nhận trạng thái ban đầu để lần tải đầu không hỏi bỏ thay đổi.
    public FrmKhuyenMai()
    {
        btnTao = ShopTheme.Nut(new Button { Text = "Tạo chương trình" }, ShopTheme.KieuNut.Chinh, "\uE710");
        btnTao.Click += (_, _) => { if (!HasUnsavedWork || Sv4Ui.XacNhan(this, "Bỏ thay đổi để tạo chương trình mới?")) Moi(); };
        InitializeComponent();
        original = Chup();
    }
    private int S(int v) => LogicalToDeviceUnits(v);

    private void InitializeComponent()
    {
        Text = "Chương trình khuyến mãi";
        Size = new Size(1250, 800);
        MinimumSize = new Size(900, 600);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = ShopTheme.Background;
        Padding = new Padding(S(32), 0, S(28), S(8));

        // ---- danh sách chương trình ----
        luoi = LuoiTrang.Tao();
        luoi.ColumnHeadersVisible = false;
        luoi.Columns.Add(new DataGridViewTextBoxColumn { Name = "Bat", ReadOnly = true });
        luoi.DataBindingComplete += (_, _) => DatTieuDe();
        luoi.CellPainting += VeChuongTrinh;
        luoi.CellMouseEnter += (_, e) => luoi.Cursor = e.RowIndex >= 0 && e.ColumnIndex >= 0 && luoi.Columns[e.ColumnIndex].Name == "Bat" ? Cursors.Hand : Cursors.Default;
        var theDS = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(1, S(6), 1, S(6)) };
        theDS.Controls.Add(luoi);

        loc = new ThanhTab("Tất cả", "Đang áp dụng", "Sắp diễn ra", "Đã ngừng") { Dock = DockStyle.Fill, BackColor = ShopTheme.Background };
        loc.DaChon += (_, _) => DoiBoLoc();
        var taiLai = ShopTheme.Nut(new Button { Text = "Tải lại", Dock = DockStyle.Right }, ShopTheme.KieuNut.Chu, "\uE72C");
        taiLai.Click += (_, _) => Chay(Nap);
        var thanhLoc = new Panel { Dock = DockStyle.Top, Height = S(50), BackColor = ShopTheme.Background };
        thanhLoc.Controls.Add(loc);
        thanhLoc.Controls.Add(taiLai);
        var trai = new Panel { Dock = DockStyle.Fill, BackColor = ShopTheme.Background };
        trai.Controls.Add(theDS);
        trai.Controls.Add(new Panel { Dock = DockStyle.Top, Height = S(12), BackColor = ShopTheme.Background });
        trai.Controls.Add(thanhLoc);

        // ---- ba nhóm ưu đãi (dải tab gốc được ẩn, chọn bằng thanh tab phía trên) ----
        tabs = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10), SizeMode = TabSizeMode.Fixed };
        foreach (var nhom in CacNhom)
        {
            var g = Sv4Ui.Luoi();
            g.Dock = DockStyle.Fill;
            g.AutoGenerateColumns = false;
            g.ReadOnly = false;
            g.AllowUserToAddRows = true;
            g.AllowUserToDeleteRows = true;
            g.DataError += (_, e) =>
            {
                e.ThrowException = false;
                MessageBox.Show(this, "Giá trị không hợp lệ. Hãy nhập số, hoặc chọn sản phẩm từ danh sách.",
                    "Dữ liệu chưa hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            luoiCT[nhom] = g;
            // Cột số (giảm %, ngưỡng tiền, số lượt, đã dùng) canh giữa, ngay dưới tiêu đề; chạy sau định dạng chung của Sv4Ui
            g.DataBindingComplete += (_, _) => { CanGiuaCotSo(g); KieuBangNhap(g); };
            g.ColumnAdded += (_, _) => CanGiuaCotSo(g);
            KieuBangNhap(g);
            var goiY = nhom switch { "SANPHAM" => "+  Bấm để chọn sản phẩm giảm giá", "HOADON" => "+  Thêm mốc tiền", _ => "+  Thêm mã" };
            g.CellPainting += (_, e) => VeDongThem(g, e, goiY);
            var trang = new TabPage(KhuyenMaiQuanLyRepository.TenNhom(nhom)) { Name = nhom };
            trang.Controls.Add(g);
            tabs.TabPages.Add(trang);
        }

        var phai = new Panel { Dock = DockStyle.Right, Width = S(420), Padding = new Padding(S(16), 0, 0, 0), BackColor = ShopTheme.Background };
        XayChiTiet(phai);

        Controls.Add(trai);
        Controls.Add(phai);
        ShopTheme.Apply(this);
        tabs.Appearance = TabAppearance.FlatButtons;
        tabs.ItemSize = new Size(0, 1);
        // màn hẹp thì panel chi tiết thu lại để danh sách còn đủ chỗ
        Resize += (_, _) => phai.Width = Math.Clamp(ClientSize.Width * 40 / 100, S(380), S(470));

        tabs.SelectedIndexChanged += (_, _) => CapNhatNhanTab();
        FormClosing += (_, e) =>
        {
            if (HasUnsavedWork && !Sv4Ui.XacNhan(this, "Bỏ thay đổi chương trình chưa lưu?")) e.Cancel = true;
        };
        luoi.RowValidating += (_, e) =>
        {
            if (!dangNap && HasUnsavedWork && !Sv4Ui.XacNhan(this, "Bỏ thay đổi trước khi chọn chương trình khác?")) e.Cancel = true;
        };
        luoi.SelectionChanged += (_, _) =>
        {
            if (dangNap) return;
            if (luoi.CurrentRow is { Selected: true } row && row.Cells["MaCTKM"].Value is int id) Chay(() => NapChiTiet(id));
        };
        // đăng ký sau SelectionChanged: bấm công tắc thì dòng đó đã được chọn và nạp chi tiết
        luoi.CellClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || luoi.Columns[e.ColumnIndex].Name != "Bat") return;
            if (luoi.Rows[e.RowIndex].Cells["MaCTKM"].Value is int id && id == ma) Chay(BatTat);
        };
    }

    // TV3: panel chi tiet ben phai: ten + trang thai, thong tin chung, 3 nhom uu dai va hang nut
    private void XayChiTiet(Control host)
    {
        var the = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(S(20), S(14), S(20), S(12)) };
        nhanMa = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
            Font = ShopTheme.Face("Segoe UI", 13f, FontStyle.Bold), ForeColor = ShopTheme.Ink, BackColor = ShopTheme.Surface };
        badge = new HuyHieu { Anchor = AnchorStyles.Right, Margin = new Padding(S(8), 0, 0, 0), Visible = false };
        var dau = new TableLayoutPanel { Dock = DockStyle.Top, Height = S(34), ColumnCount = 2, RowCount = 1, BackColor = ShopTheme.Surface };
        dau.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); dau.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        dau.Controls.Add(nhanMa, 0, 0); dau.Controls.Add(badge, 1, 0);

        var chu = new Font("Segoe UI", 10);
        var oTen = new TextBox { MaxLength = 150, AccessibleName = "Tên chương trình" };
        ten = oTen;
        tuNgay = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Font = chu, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(8), 0), AccessibleName = "Từ ngày" };
        denNgay = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Font = chu, Dock = DockStyle.Fill, Margin = new Padding(S(8), 0, 0, 0), AccessibleName = "Đến ngày" };
        bat = new CheckBox { Text = "Đang áp dụng", AutoSize = true, Checked = true, Font = chu, Margin = new Padding(0, S(10), 0, S(10)), BackColor = ShopTheme.Surface };

        var form = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, BackColor = ShopTheme.Surface };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var nhanTen = LuoiTrang.NhanNhap("Tên chương trình");
        var khungTen = new ONhap(oTen) { Anchor = AnchorStyles.Left | AnchorStyles.Right };
        form.Controls.Add(nhanTen, 0, 0); form.SetColumnSpan(nhanTen, 2);
        form.Controls.Add(khungTen, 0, 1); form.SetColumnSpan(khungTen, 2);
        form.Controls.Add(LuoiTrang.NhanNhap("Từ ngày"), 0, 2); form.Controls.Add(LuoiTrang.NhanNhap("Đến ngày"), 1, 2);
        form.Controls.Add(tuNgay, 0, 3); form.Controls.Add(denNgay, 1, 3);
        form.Controls.Add(bat, 0, 4); form.SetColumnSpan(bat, 2);

        nhomTab = new ThanhTab(CacNhom.Select(KhuyenMaiQuanLyRepository.TenNhom).ToArray()) { Dock = DockStyle.Top, Height = S(46), BackColor = ShopTheme.Surface };
        nhomTab.DaChon += (_, _) => tabs.SelectedIndex = nhomTab.Chon;
        tabs.SelectedIndexChanged += (_, _) => nhomTab.Chon = Math.Max(0, tabs.SelectedIndex);

        nhanChiTiet = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface, Font = ShopTheme.Face("Segoe UI", 9.5f), Padding = new Padding(0, S(8), 0, S(6)) };
        btnSinh = ShopTheme.Nut(new Button { Text = "Sinh voucher hàng loạt" }, ShopTheme.KieuNut.Nhat, "\uE710");
        btnSinh.Click += (_, _) => Chay(SinhVoucher);
        var hangSinh = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = ShopTheme.Surface };
        hangSinh.Controls.Add(btnSinh);
        the.SizeChanged += (_, _) => nhanChiTiet.MaximumSize = new Size(Math.Max(120, the.ClientSize.Width - the.Padding.Horizontal), 0);

        btnXoa = ShopTheme.Nut(new Button { Text = "Xóa" }, ShopTheme.KieuNut.Nguy, "\uE74D");
        btnXoa.Click += (_, _) => Chay(Xoa);
        btnBatTat = ShopTheme.Nut(new Button { Text = "Tạm dừng", Margin = new Padding(0, 0, S(10), 0) }, ShopTheme.KieuNut.Phu);
        btnBatTat.Click += (_, _) => Chay(BatTat);
        var luu = ShopTheme.Nut(new Button { Text = "Lưu thay đổi", Margin = Padding.Empty }, ShopTheme.KieuNut.Chinh);
        luu.Click += (_, _) => Chay(Luu);
        // DSK-10: hàng nút tự xuống dòng khi panel phải hẹp (scale 150%) thay vì nhóm Lưu đè lên nút Xóa.
        var chan = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
            FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, S(10), 0, 0), BackColor = ShopTheme.Surface };
        foreach (var nut in new Control[] { luu, btnBatTat, btnXoa })
        {
            nut.Margin = new Padding(nut == luu ? 0 : S(10), 0, 0, S(6));
            chan.Controls.Add(nut);
        }

        // DSK-10: một bảng gốc xếp dọc các khối (hàng AutoSize, riêng hàng tab chiếm phần còn lại) thay cho nhiều control Dock=Top,
        // nên chiều cao các khối luôn được tính lại đúng ở mọi mức DPI và không đè lên nhau.
        var goc = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = ShopTheme.Surface, Padding = Padding.Empty, Margin = Padding.Empty };
        goc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) goc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        goc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var c in new Control[] { dau, form, nhomTab, nhanChiTiet, hangSinh, tabs }) { c.Dock = DockStyle.Fill; c.Margin = Padding.Empty; }
        nhomTab.MinimumSize = new Size(0, S(46)); nhomTab.AutoSize = false;
        dau.MinimumSize = new Size(0, S(34));
        goc.Controls.Add(dau, 0, 0); goc.Controls.Add(form, 0, 1); goc.Controls.Add(nhomTab, 0, 2);
        goc.Controls.Add(nhanChiTiet, 0, 3); goc.Controls.Add(hangSinh, 0, 4); goc.Controls.Add(tabs, 0, 5);
        the.Controls.Add(goc);
        the.Controls.Add(chan);
        host.Controls.Add(the);
    }

    // TV3: khi form hien len - kiem tra quyen roi nap du lieu
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (DesignMode || !QuyenForm.KiemTraKhiMo(this, Quyen)) return;
        Chay(() =>
        {
            sanPham = new SanPhamRepository().LayDanhSachHienThi();
            Nap();
        });
    }

    private void Chay(Action a) => Sv4Ui.Chay(this, Quyen, a);

    // TV3: nap danh sach (chay nen), roi chuyen sang che do them moi
    private async void Nap()
    {
        if (HasUnsavedWork && !Sv4Ui.XacNhan(this, "Tải lại và bỏ thay đổi chưa lưu?")) return;
        await ShopTheme.Load(this, () => _repo.LayDanhSach(), dt =>
        {
            danhSach = dt;
            dangNap = true;
            try { GanDanhSach(); }
            finally { dangNap = false; }
            Moi();
            TieuDeDoi?.Invoke(this, EventArgs.Empty);
        }, dt => dt.Rows.Count == 0);
    }

    // Nhóm lọc của một chương trình: 1 đang áp dụng, 2 sắp diễn ra, 3 đã ngừng (kể cả hết hạn)
    private static int NhomLoc(DataRow r) => Convert.ToString(r["TrangThai"]) switch { "Đang áp dụng" => 1, "Sắp diễn ra" => 2, _ => 3 };

    private void GanDanhSach()
    {
        if (danhSach == null) return;
        var view = danhSach.Clone();
        foreach (var r in danhSach.AsEnumerable().Where(r => loc.Chon == 0 || NhomLoc(r) == loc.Chon)) view.ImportRow(r);
        for (int i = 0; i < 4; i++)
            loc.DatSo(new[] { "Tất cả", "Đang áp dụng", "Sắp diễn ra", "Đã ngừng" }[i], danhSach.AsEnumerable().Count(r => i == 0 || NhomLoc(r) == i));
        luoi.DataSource = view;
        DatTieuDe();
        luoi.ClearSelection();
        locCu = loc.Chon;
    }

    private void DoiBoLoc()
    {
        if (loc.Chon == locCu) return;
        if (HasUnsavedWork && !Sv4Ui.XacNhan(this, "Bỏ thay đổi để lọc danh sách?")) { loc.Chon = locCu; return; }
        dangNap = true;
        try { GanDanhSach(); }
        finally { dangNap = false; }
        Moi();
    }

    private void DatTieuDe()
    {
        LuoiTrang.DinhDang(luoi, 76, ("TenCTKM", "Chương trình", 100, 220, false), ("TrangThai", "Trạng thái", 0, 134, false), ("Bat", "", 0, 60, false));
        // cột mã vẫn cần để đọc dòng đang chọn
        if (luoi.Columns.Contains("MaCTKM")) luoi.Columns["MaCTKM"]!.Visible = false;
    }

    private static string NhanTrangThai(string s) => s switch { "Ngừng (hết hạn)" => "Hết hạn", _ => s };

    private void VeChuongTrinh(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null || luoi.Rows[e.RowIndex].DataBoundItem is not DataRowView v) return;
        var cot = luoi.Columns[e.ColumnIndex].Name;
        if (cot is not ("TenCTKM" or "TrangThai" or "Bat")) return;
        var r = v.Row; var t = ShopTheme.Current; var cb = e.CellBounds;
        var g = LuoiTrang.BatDau(luoi, e, cot == "TenCTKM");
        var trangThai = Convert.ToString(r["TrangThai"]) ?? "";
        if (cot == "TenCTKM")
        {
            var loai = Convert.ToString(r["Loai"]) ?? "";
            var (icon, mau, nen) = loai.Contains('+') ? ("\uE8EC", t.Accent, t.AccentSoft)
                : loai == "Hóa đơn" ? ("\uE9F9", Color.FromArgb(109, 40, 217), Color.FromArgb(241, 236, 254))
                : loai == "Voucher" ? ("\uE8C7", t.Warn, t.WarnBg) : ("\uE8EC", Color.FromArgb(29, 78, 216), Color.FromArgb(232, 240, 254));
            int o = S(44); var oIcon = new Rectangle(cb.X + S(18), cb.Y + (cb.Height - o) / 2, o, o);
            using (var p = ShopTheme.BoGoc(oIcon, S(10))) using (var b = new SolidBrush(nen)) g.FillPath(b, p);
            LuoiTrang.BieuTuong(g, icon, oIcon, mau, 13f);
            var f1 = ShopTheme.Face("Segoe UI Semibold", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
            int x = oIcon.Right + S(14), w = cb.Right - x - S(6), y = cb.Y + (cb.Height - LuoiTrang.CaoChu(g, f1) - LuoiTrang.CaoChu(g, f2) - S(4)) / 2;
            TextRenderer.DrawText(g, Convert.ToString(r["TenCTKM"]), f1, new Rectangle(x, y, w, LuoiTrang.CaoChu(g, f1)), t.Ink, LuoiTrang.Chu);
            TextRenderer.DrawText(g, $"{(loai.Length == 0 ? "Chưa có ưu đãi" : loai)} · {r["TuNgay"]} – {r["DenNgay"]} · {r["SoMuc"]} mục", f2,
                new Rectangle(x, y + LuoiTrang.CaoChu(g, f1) + S(4), w, LuoiTrang.CaoChu(g, f2)), t.Muted, LuoiTrang.Chu);
        }
        else if (cot == "TrangThai")
            LuoiTrang.Vien(g, luoi, new Rectangle(cb.X + S(4), cb.Y, cb.Width - S(6), cb.Height), NhanTrangThai(trangThai));
        else LuoiTrang.CongTac(g, luoi, cb, trangThai != "Ngừng áp dụng");
        LuoiTrang.KetThuc(e);
    }

    // TV3: chon 1 dong trong danh sach -> hien thong tin + chi tiet (ca ba nhom) de sua
    private void NapChiTiet(int id)
    {
        var k = _repo.LayCTKM(id) ?? throw new InvalidOperationException("Chương trình không còn tồn tại. Hãy tải lại.");
        var du = _repo.LayChiTietTatCa(id);
        dangNap = true;
        try
        {
            ma = k.MaCTKM;
            nhanMa.Text = k.TenCTKM;
            var trangThai = Convert.ToString(luoi.CurrentRow?.Cells["TrangThai"].Value) ?? "";
            DatTrangThaiPanel(NhanTrangThai(trangThai), k.TrangThai);
            ten.Text = k.TenCTKM;
            tuNgay.Value = k.NgayBatDau.Date;
            denNgay.Value = k.NgayKetThuc.Date;
            bat.Checked = k.TrangThai;
            ThietLapChiTiet(du);
            tabs.SelectedIndex = ChonTabCoDuLieu(CacNhom.Select(n => du.Bang(n).Rows.Count).ToArray());   // DSK-08
        }
        finally { dangNap = false; }
        original = Chup();
    }

    // TV1: chọn tab chi tiết đầu tiên có dữ liệu (voucher -> tab Voucher, hóa đơn -> tab Hóa đơn, hỗn hợp -> tab đầu có dữ liệu); không có thì tab đầu
    public static int ChonTabCoDuLieu(IReadOnlyList<int> soMuc)
    {
        for (int i = 0; i < soMuc.Count; i++) if (soMuc[i] > 0) return i;
        return 0;
    }

    private void Moi()
    {
        dangNap = true;
        try
        {
            ma = 0;
            nhanMa.Text = "Chương trình mới";
            DatTrangThaiPanel("", true);
            ten.Clear();
            tuNgay.Value = DateTime.Today;
            denNgay.Value = DateTime.Today.AddDays(30);
            bat.Checked = true;
            ThietLapChiTiet(new ChiTietKM());
            tabs.SelectedIndex = 0;
            luoi.ClearSelection();
        }
        finally { dangNap = false; }
        original = Chup();
        ten.Focus();
    }

    private void DatTrangThaiPanel(string trangThai, bool dangBat)
    {
        badge.Text = trangThai;
        badge.Visible = trangThai.Length > 0;
        btnXoa.Enabled = btnBatTat.Enabled = ma != 0;
        // Chương trình mới chưa lưu thì ẩn hẳn Xóa/Tạm dừng thay vì hiện nút mờ khó nhìn
        btnXoa.Visible = btnBatTat.Visible = ma != 0;
        btnBatTat.Text = dangBat ? "Tạm dừng" : "Bật lại";
        btnBatTat.Invalidate();
    }

    private static readonly Dictionary<string, string> MoTaNhom = new()
    {
        ["SANPHAM"] = "Giảm theo sản phẩm: luôn áp dụng khi sản phẩm đang giảm. Thêm ở dòng trống cuối bảng, xóa dòng bằng phím Delete.",
        ["HOADON"] = "Giảm theo ngưỡng tiền: mỗi dòng là một bậc, tổng tiền hàng (sau giảm sản phẩm) đạt mốc thì được giảm %. Áp dụng bậc cao nhất đạt được; không cộng dồn với voucher.",
        ["VOUCHER"] = "Voucher: mỗi dòng là một mã dùng chung có giới hạn lượt. Mã đã có người dùng thì không xóa được và số lượt không được nhỏ hơn số đã dùng.",
    };

    private void CapNhatNhanTab()
    {
        var nhom = CacNhom[Math.Max(0, tabs.SelectedIndex)];
        nhanChiTiet.Text = MoTaNhom[nhom];
        btnSinh.Visible = nhom == "VOUCHER";
        // DSK-10: ẩn cả hàng chứa nút để hàng rỗng không chiếm 1px đè lên vùng tab
        if (btnSinh.Parent != null) btnSinh.Parent.Visible = nhom == "VOUCHER";
    }

    private void CapNhatTieuDeTab()
    {
        foreach (var nhom in CacNhom)
        {
            var n = ct.Bang(nhom).Rows.Cast<DataRow>().Count(r => r.RowState != DataRowState.Deleted);
            nhomTab.DatSo(KhuyenMaiQuanLyRepository.TenNhom(nhom), n > 0 ? n : null);
        }
    }

    // TV3: dung cot + nguon du lieu cho ca ba tab
    private void ThietLapChiTiet(ChiTietKM du)
    {
        ct = du;
        foreach (var nhom in CacNhom)
        {
            var g = luoiCT[nhom];
            g.DataSource = null;
            g.Columns.Clear();
            switch (nhom)
            {
                case "SANPHAM":
                    g.Columns.Add(new DataGridViewComboBoxColumn
                    {
                        Name = "SanPham",
                        DataPropertyName = "MaSP",
                        HeaderText = "Sản phẩm",
                        FillWeight = 300,
                        DataSource = sanPham,
                        DisplayMember = "TenSP",
                        ValueMember = "MaSP",
                        FlatStyle = FlatStyle.Flat,
                    });
                    g.Columns.Add(Cot("GiamGia", "PhanTramGG", "Giảm (%)", typeof(decimal), "0.##"));
                    break;
                case "HOADON":
                    g.Columns.Add(Cot("TongTienToiThieu", "TongTienToiThieu", "Từ tổng tiền hàng (đ)", typeof(decimal), "#,##0"));
                    g.Columns.Add(Cot("GiamGia", "PhanTramGG", "Giảm (%)", typeof(decimal), "0.##"));
                    break;
                default:
                    g.Columns.Add(Cot("MaVoucher", "MaVoucher", "Mã voucher", typeof(string)));
                    g.Columns.Add(Cot("GiamGia", "PhanTramGG", "Giảm (%)", typeof(decimal), "0.##"));
                    g.Columns.Add(Cot("SoLuot", "SoLuong", "Số lượt dùng", typeof(int)));
                    g.Columns.Add(Cot("DaDung", "DaDung", "Đã dùng", typeof(int), null, chiDoc: true));
                    break;
            }
            var bang = du.Bang(nhom);
            g.DataSource = bang;
            bang.RowChanged += (_, _) => CapNhatTieuDeTab();
            bang.RowDeleted += (_, _) => CapNhatTieuDeTab();
        }
        CapNhatTieuDeTab();
        CapNhatNhanTab();
    }

    // TV1: bảng nhập chi tiết có viền + kẻ ô để thấy rõ ô nào nhập được (bảng xem chỉ kẻ ngang)
    private static void KieuBangNhap(DataGridView g)
    {
        g.BorderStyle = BorderStyle.None;
        g.BackgroundColor = ShopTheme.Background; // vùng trống dưới các dòng màu xám nhạt, tách khỏi dòng nhập màu trắng
        g.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        g.GridColor = ShopTheme.Line;
        foreach (DataGridViewColumn c in g.Columns)
            if (c is DataGridViewComboBoxColumn cb) cb.DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton;
    }

    // TV1: dòng trống cuối bảng hiện chữ gợi ý thay cho ô trắng chỉ có mũi tên nhỏ
    private static void VeDongThem(DataGridView g, DataGridViewCellPaintingEventArgs e, string goiY)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 0 || e.Graphics == null || !g.Rows[e.RowIndex].IsNewRow || g.IsCurrentCellInEditMode && g.CurrentCell?.RowIndex == e.RowIndex) return;
        e.PaintBackground(e.CellBounds, false);
        e.Paint(e.CellBounds, DataGridViewPaintParts.Border);
        var r = Rectangle.Inflate(e.CellBounds, -g.LogicalToDeviceUnits(10), 0);
        TextRenderer.DrawText(e.Graphics, goiY, ShopTheme.Face("Segoe UI", 9.5f, FontStyle.Italic), r, ShopTheme.Accent,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        e.Handled = true;
    }

    private static void CanGiuaCotSo(DataGridView g)
    {
        foreach (DataGridViewColumn c in g.Columns)
        {
            if (c is DataGridViewComboBoxColumn || c.Name == "MaVoucher") continue;
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
    }

    private static DataGridViewTextBoxColumn Cot(string tenCot, string thuocTinh, string tieuDe, Type kieu,
                                                 string? dinhDang = null, bool chiDoc = false)
    {
        var c = new DataGridViewTextBoxColumn
        {
            Name = tenCot,
            DataPropertyName = thuocTinh,
            HeaderText = tieuDe,
            ValueType = kieu,
            ReadOnly = chiDoc,
        };
        if (dinhDang != null) c.DefaultCellStyle.Format = dinhDang;
        return c;
    }

    // TV3: anh chup trang thai form de biet co thay doi chua luu hay khong
    private string Chup()
    {
        var dong = CacNhom.Select(nhom => nhom + ":" + string.Join(";", ct.Bang(nhom).Rows.Cast<DataRow>()
            .Where(r => r.RowState != DataRowState.Deleted)
            .Select(r => string.Join(",", r.ItemArray.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture))))));
        return $"{ten.Text}|{tuNgay.Value:yyyyMMdd}|{denNgay.Value:yyyyMMdd}|{bat.Checked}|{string.Join("|", dong)}";
    }

    private void KetThucSua()
    {
        foreach (var nhom in CacNhom)
        {
            luoiCT[nhom].EndEdit();
            if (luoiCT[nhom].DataSource != null) BindingContext![ct.Bang(nhom)].EndCurrentEdit();
        }
    }

    private void Luu()
    {
        KetThucSua();
        var k = new CTKM
        {
            MaCTKM = ma,
            TenCTKM = ten.Text,
            NgayBatDau = tuNgay.Value.Date,
            NgayKetThuc = denNgay.Value.Date,
            TrangThai = bat.Checked,
        };
        try { KhuyenMaiQuanLyRepository.KiemTra(k, ct); }            // bao loi ngay tren giao dien
        catch (ArgumentException ex)
        {
            // loi o tab nao thi chuyen sang tab do ("Tab Voucher: ...")
            foreach (var nhom in CacNhom)
                if (ex.Message.StartsWith($"Tab {KhuyenMaiQuanLyRepository.TenNhom(nhom)}:")) tabs.SelectedTab = tabs.TabPages[nhom];
            throw;
        }
        if (!Sv4Ui.XacNhan(this, "Lưu chương trình khuyến mãi này (cả ba nhóm ưu đãi)?")) return;
        var du = ct;
        Ghi(() => _repo.Luu(k, du));
    }

    private void BatTat()
    {
        if (ma == 0) throw new ArgumentException("Hãy chọn một chương trình trong danh sách.");
        if (HasUnsavedWork) throw new ArgumentException("Hãy lưu hoặc bỏ thay đổi trước khi đổi trạng thái.");
        var id = ma;
        var moi = !bat.Checked;
        if (!Sv4Ui.XacNhan(this, moi ? "Bật áp dụng chương trình này?" : "Ngừng áp dụng chương trình này?")) return;
        Ghi(() => _repo.DatTrangThai(id, moi));
    }

    private void Xoa()
    {
        if (ma == 0) throw new ArgumentException("Hãy chọn một chương trình trong danh sách.");
        if (!Sv4Ui.XacNhan(this, $"Xóa chương trình “{ten.Text}” cùng toàn bộ chi tiết?")) return;
        var id = ma;
        Ghi(() => _repo.Xoa(id));
    }

    // TV3: chay thao tac ghi o nen, thanh cong thi tai lai danh sach
    private async void Ghi(Action action)
    {
        var ok = await ShopTheme.Load(this, () => { action(); return true; }, _ => { original = Chup(); });
        if (ok) Nap();
    }

    // TV3: sinh N ma ngau nhien (tien to + 6 ky tu, bo ky tu de nham) vao bang chi tiet; chi luu khi bam "Lưu"
    private void SinhVoucher()
    {
        tabs.SelectedTab = tabs.TabPages["VOUCHER"];
        var bang = ct.Voucher;

        using var f = new Form
        {
            Text = "Sinh voucher hàng loạt",
            Width = 460,
            Height = 330,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
        };
        var soMa = new NumericUpDown { Minimum = 1, Maximum = 500, Value = 10 };
        var tienTo = new TextBox { MaxLength = 10, Text = "SALE" };
        var phanTram = new NumericUpDown { DecimalPlaces = 2, Minimum = 0.01m, Maximum = 100, Value = 10 };
        var luot = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = 1 };
        var p = Sv4Ui.BangNhap();
        Sv4Ui.Truong(p, "Số mã cần sinh", soMa);
        Sv4Ui.Truong(p, "Tiền tố (A-Z, 0-9)", tienTo);
        Sv4Ui.Truong(p, "Giảm (%)", phanTram);
        Sv4Ui.Truong(p, "Số lượt dùng mỗi mã", luot);
        var ok = new Button { Text = "Sinh mã", Dock = DockStyle.Bottom, Height = 40, DialogResult = DialogResult.OK };
        f.Controls.Add(p);
        f.Controls.Add(ok);
        f.AcceptButton = ok;
        ShopTheme.Apply(f);
        if (f.ShowDialog(this) != DialogResult.OK) return;

        var tt = tienTo.Text.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(tt, "^[A-Z0-9]{0,10}$"))
            throw new ArgumentException("Tiền tố chỉ gồm chữ A-Z và số, tối đa 10 ký tự.");

        KetThucSua();
        var dangCo = bang.Rows.Cast<DataRow>()
            .Where(r => r.RowState != DataRowState.Deleted && !r.IsNull("MaVoucher"))
            .Select(r => Convert.ToString(r["MaVoucher"])!.Trim().ToUpperInvariant())
            .ToHashSet();

        const string kyTu = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var so = (int)soMa.Value;
        for (var i = 0; i < so; i++)
        {
            string code;
            do
            {
                var s = new char[6];
                for (var j = 0; j < s.Length; j++) s[j] = kyTu[RandomNumberGenerator.GetInt32(kyTu.Length)];
                code = tt + (tt.Length > 0 ? "-" : "") + new string(s);
            } while (!dangCo.Add(code));

            var r = bang.NewRow();
            r["MaVoucher"] = code;
            r["PhanTramGG"] = phanTram.Value;
            r["SoLuong"] = (int)luot.Value;
            r["DaDung"] = 0;
            bang.Rows.Add(r);
        }
        MessageBox.Show(this, $"Đã thêm {so} mã vào bảng. Bấm “Lưu” để ghi vào cơ sở dữ liệu.", "Sinh voucher",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
