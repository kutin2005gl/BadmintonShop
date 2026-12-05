using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

/// <summary>Quan ly nhan vien va tai khoan dang nhap cua nhan vien - SV1, ROADMAP 2.4. Chi ADMIN.
/// Bo cuc theo ban thiet ke: o tim + danh sach nhan vien ben trai; ben phai la ho so va tai khoan cua nguoi dang chon.</summary>
public class FrmNhanVien : Form, ITrangCoTieuDe
{
    private static readonly string[] ChucVuGoiY = { "Quản lý", "Nhân viên bán hàng", "Kho" };
    private static readonly string[] DanhSachVaiTro = { VaiTro.Admin, VaiTro.QuanLy, VaiTro.NhanVien, VaiTro.Kho };

    private readonly NhanVienRepository _nvRepo = new();
    private readonly TaiKhoanRepository _tkRepo = new();
    private int _maNVDangChon;   // 0 = che do them moi
    private int _maTKDangChon;   // 0 = nhan vien dang chon chua co tai khoan
    private Dictionary<int, DataRow> _taiKhoan = new();   // MaNV -> tai khoan

    private DataGridView dgvNV = null!;
    private TextBox txtHoTen = null!, txtSDT = null!, txtEmail = null!, txtDiaChi = null!, txtLuong = null!, txtTenDN = null!, txtMatKhau = null!;
    private ComboBox cboChucVu = null!, cboVaiTroCap = null!, cboVaiTroDoi = null!;
    private DateTimePicker dtpNgayVaoLam = null!, dtpNgaySinh = null!;
    private bool coNgaySinh, dangDatNgaySinh;

    // Đặt ngày sinh: null = chưa có (ô trống), có ngày = hiện dd/MM/yyyy
    private void DatNgaySinh(DateTime? ngay)
    {
        dangDatNgaySinh = true;
        try
        {
            coNgaySinh = ngay.HasValue;
            dtpNgaySinh.Value = ngay ?? new DateTime(2000, 1, 1);
            dtpNgaySinh.CustomFormat = coNgaySinh ? "dd/MM/yyyy" : " ";
        }
        finally { dangDatNgaySinh = false; }
    }
    private Button btnThemNV = null!, btnSuaNV = null!, btnXoaNV = null!, btnKhoaMo = null!;
    private Label maNV = null!, nhanPhu = null!, lblChuaLuu = null!, lblTenTK = null!;
    private HuyHieu badge = null!;
    private Control anh = null!;
    private OTimKiem txtTimKiem = null!;
    private Panel panelRoot = null!, tkDaCo = null!, tkCapMoi = null!;
    private readonly Button nutMoi;
    private string? phuDe;

    public string? PhuDe => phuDe;
    public IReadOnlyList<Control> NutTieuDe => [nutMoi];
    public event EventHandler? TieuDeDoi;
    private int S(int v) => LogicalToDeviceUnits(v);

    // TV1: khoi tao form (chi giao dien, KHONG truy cap CSDL de VS Designer mo duoc)
    public FrmNhanVien()
    {
        nutMoi = ShopTheme.Nut(new Button { Text = "Nhân viên mới" }, ShopTheme.KieuNut.Chinh, "\uE710");
        nutMoi.Click += (_, _) => LamMoiNhanVien();
        InitializeComponent();
    }

    // TV1: dung thanh tim kiem, luoi nhan vien ben trai va panel chi tiet ben phai
    private void InitializeComponent()
    {
        Text = "Nhân viên && tài khoản"; Size = new Size(1250, 800); MinimumSize = new Size(900, 560); AutoScaleMode = AutoScaleMode.Font;
        BackColor = ShopTheme.Background; Padding = new Padding(S(32), 0, S(28), S(16));
        txtTimKiem = new OTimKiem("Tìm tên, SĐT hoặc email, rồi nhấn Enter") { Width = S(340), Margin = new Padding(0, 0, S(10), S(6)) };
        txtTimKiem.Hop.KeyDown += txtTimKiem_KeyDown;
        var tim = ShopTheme.Nut(new Button { Text = "Tìm", Margin = new Padding(0, 0, 0, S(6)) }, ShopTheme.KieuNut.Nhat, "\uE721");
        tim.Click += (_, _) => Tim();
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = ShopTheme.Background, Padding = new Padding(0, S(4), 0, S(12)) };
        bar.Controls.AddRange([txtTimKiem, tim]);

        dgvNV = LuoiTrang.Tao();
        dgvNV.SelectionChanged += dgvNV_SelectionChanged;
        dgvNV.CellFormatting += dgvNV_CellFormatting;
        dgvNV.DataBindingComplete += (_, _) => DinhDangCot();
        dgvNV.CellPainting += VeO;
        var theBang = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(1, S(6), 1, S(6)) };
        theBang.Controls.Add(dgvNV);

        var phai = XayChiTiet();
        Controls.Add(theBang); Controls.Add(phai); Controls.Add(bar);
        ShopTheme.Apply(this);
    }

    // TV1: panel ben phai: ho so nhan vien (main) va tai khoan dang nhap (sub)
    private Panel XayChiTiet()
    {
        // đầu panel: ảnh chữ tắt, tên, chức vụ, trạng thái tài khoản
        maNV = new Label { AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Font = ShopTheme.Face("Segoe UI", 13f, FontStyle.Bold), ForeColor = ShopTheme.Ink, BackColor = ShopTheme.Surface };
        nhanPhu = new Label { AutoSize = false, AutoEllipsis = true, UseMnemonic = false, ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface };
        badge = new HuyHieu { Visible = false };
        anh = new Panel { BackColor = ShopTheme.Surface };
        anh.Paint += (_, e) => VeChung.AnhDaiDien(e.Graphics, new Rectangle(0, 0, anh.Width - 1, anh.Height - 1), maNV.Text);
        var dau = new Panel { Height = S(86), BackColor = ShopTheme.Surface };
        dau.Controls.AddRange([anh, maNV, nhanPhu, badge]);
        dau.Resize += (_, _) =>
        {
            anh.SetBounds(0, S(4), S(52), S(52));
            maNV.SetBounds(S(64), S(4), dau.Width - S(64), S(28));
            nhanPhu.SetBounds(S(64), S(32), dau.Width - S(64), S(22));
            badge.Location = new Point(S(64), S(58));
        };
        maNV.TextChanged += (_, _) => anh.Invalidate();

        txtHoTen = new TextBox { MaxLength = 100 };
        txtSDT = new TextBox { MaxLength = 11 };
        txtEmail = new TextBox { MaxLength = 100 };
        txtDiaChi = new TextBox { MaxLength = 255 };
        cboChucVu = new ComboBox { MaxLength = 50 };
        cboChucVu.Items.AddRange(ChucVuGoiY);
        txtLuong = new TextBox();
        // Ngày sinh không bắt buộc: không dùng dấu tích; chưa có thì ô để trống, chọn ngày thì hiện, phím Delete xóa về trống
        dtpNgaySinh = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = " " };
        dtpNgaySinh.ValueChanged += (_, _) => { if (!dangDatNgaySinh) DatNgaySinh(dtpNgaySinh.Value); };
        dtpNgaySinh.CloseUp += (_, _) => DatNgaySinh(dtpNgaySinh.Value);
        dtpNgaySinh.KeyDown += (_, e) => { if (e.KeyCode is Keys.Delete or Keys.Back) { DatNgaySinh(null); e.SuppressKeyPress = true; } };
        dtpNgayVaoLam = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
        var hoSo = LuoiTrang.Bieu(
            ("Họ tên *", new ONhap(txtHoTen), true),
            ("Điện thoại", new ONhap(txtSDT), false), ("Email", new ONhap(txtEmail), false),
            ("Địa chỉ", new ONhap(txtDiaChi), true),
            ("Chức vụ *", cboChucVu, false), ("Lương (đ)", new ONhap(txtLuong), false),
            ("Ngày sinh", dtpNgaySinh, false), ("Ngày vào làm", dtpNgayVaoLam, false));

        btnThemNV = Nut("Thêm nhân viên", ShopTheme.KieuNut.Chinh, ThemNhanVien);
        btnSuaNV = Nut("Lưu hồ sơ", ShopTheme.KieuNut.Chinh, SuaNhanVien);
        btnXoaNV = Nut("Xóa nhân viên", ShopTheme.KieuNut.Nguy, XoaNhanVien, "\uE74D");
        var nutHoSo = HangNut(btnThemNV, btnSuaNV, btnXoaNV);

        // sub: chua luu nhan vien / da co tai khoan / cap tai khoan moi
        lblChuaLuu = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface, Padding = new Padding(0, 8, 0, 4), Text = "Lưu nhân viên trước rồi cấp tài khoản." };

        lblTenTK = new Label { AutoSize = false, Height = S(30), TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, BackColor = ShopTheme.Surface, Font = ShopTheme.Face("Segoe UI Semibold", 10.5f) };
        cboVaiTroDoi = ChonVaiTro();
        var daCo = LuoiTrang.Bieu(("Tên đăng nhập", lblTenTK, false), ("Vai trò", cboVaiTroDoi, false));
        btnKhoaMo = Nut("Khóa tài khoản", ShopTheme.KieuNut.Nguy, KhoaMo, "\uE72E");
        var nutTK = LuoiNut(Nut("Đổi vai trò", ShopTheme.KieuNut.Phu, DoiVaiTro, "\uE70F"), Nut("Đặt lại mật khẩu", ShopTheme.KieuNut.Phu, ResetMatKhau, "\uE8D7"), btnKhoaMo);
        tkDaCo = new Panel { Dock = DockStyle.Top, AutoSize = true, BackColor = ShopTheme.Surface };
        tkDaCo.Controls.Add(nutTK); tkDaCo.Controls.Add(daCo);

        txtTenDN = new TextBox { MaxLength = 50 };
        txtMatKhau = new TextBox { UseSystemPasswordChar = true };
        cboVaiTroCap = ChonVaiTro();
        cboVaiTroCap.SelectedIndex = 2;
        var capMoi = LuoiTrang.Bieu(("Tên đăng nhập", new ONhap(txtTenDN), false), ("Mật khẩu", new ONhap(txtMatKhau), false), ("Vai trò", cboVaiTroCap, false));
        var nutCap = HangNut(Nut("Cấp tài khoản", ShopTheme.KieuNut.Chinh, CapTaiKhoan));
        tkCapMoi = new Panel { Dock = DockStyle.Top, AutoSize = true, BackColor = ShopTheme.Surface };
        tkCapMoi.Controls.Add(nutCap); tkCapMoi.Controls.Add(capMoi);

        var khungTK = new Panel { AutoSize = true, BackColor = ShopTheme.Surface };
        // Dock Top: thêm sau nằm cao hơn
        khungTK.Controls.Add(tkCapMoi); khungTK.Controls.Add(tkDaCo); khungTK.Controls.Add(lblChuaLuu);

        var host = LuoiTrang.PanelPhai(412, dau, LuoiTrang.Muc("Hồ sơ"), hoSo, nutHoSo, LuoiTrang.Muc("Tài khoản đăng nhập"), khungTK);
        panelRoot = (Panel)host.Controls[0];
        return host;
    }

    private static Button Nut(string chu, ShopTheme.KieuNut kieu, Action lam, string? icon = null)
    {
        var b = ShopTheme.Nut(new Button { Text = chu, Margin = new Padding(0, 0, 8, 8) }, kieu, icon);
        b.Click += (_, _) => lam();
        return b;
    }
    private static FlowLayoutPanel HangNut(params Control[] nut)
    {
        var p = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(0, 14, 0, 0), BackColor = ShopTheme.Surface };
        p.Controls.AddRange(nut);
        return p;
    }
    // lưới nút 2 cột, mỗi nút rộng bằng nửa panel
    private static TableLayoutPanel LuoiNut(params Button[] nut)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, RowCount = (nut.Length + 1) / 2, BackColor = ShopTheme.Surface, Padding = new Padding(0, 14, 0, 0) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < t.RowCount; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, ShopTheme.CaoNut + 12));
        for (int i = 0; i < nut.Length; i++)
        {
            nut[i].AutoSize = false; nut[i].Dock = DockStyle.Fill; nut[i].Margin = new Padding(i % 2 == 0 ? 0 : 4, 0, i % 2 == 0 ? 4 : 0, 8);
            t.Controls.Add(nut[i], i % 2, i / 2);
        }
        t.Height = t.RowCount * (ShopTheme.CaoNut + 12) + 14;
        return t;
    }
    // ô chọn vai trò: giá trị là mã vai trò, hiển thị tên tiếng Việt
    private static ComboBox ChonVaiTro()
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
        c.Format += (_, e) => e.Value = PhanQuyen.TenVaiTro(e.ListItem as string);
        c.Items.AddRange(DanhSachVaiTro);
        return c;
    }

    // TV1: khi form hien len - kiem tra quyen (chi ADMIN) roi nap danh sach
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (DesignMode || !QuyenForm.KiemTraKhiMo(this, ChucNang.NhanVienTaiKhoan)) return;
        NapLuoiNhanVien();
        LamMoiNhanVien();
    }

    // ===================== NHAN VIEN =====================

    // TV1: nap lai tai khoan va luoi nhan vien theo tu khoa tim kiem
    private void NapLuoiNhanVien()
    {
        try
        {
            _taiKhoan = _tkRepo.LayDanhSachHienThi().AsEnumerable().ToDictionary(r => r.Field<int>("MaNV"));
            var tuKhoa = txtTimKiem.Hop.Text.Trim();
            foreach (var cot in new[] { "TenDangNhap", "VaiTro" })
                if (!dgvNV.Columns.Contains(cot))
                    dgvNV.Columns.Add(new DataGridViewTextBoxColumn { Name = cot, ReadOnly = true });
            var ds = _nvRepo.LayTatCa(tuKhoa);
            dgvNV.DataSource = ds;
            DinhDangCot();
            dgvNV.ClearSelection();
            if (tuKhoa.Length == 0)
            {
                phuDe = $"{ds.Count:N0} nhân viên · {_taiKhoan.Values.Count(r => (bool)r["TrangThai"]):N0} tài khoản đang hoạt động";
                TieuDeDoi?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    private void DinhDangCot()
    {
        LuoiTrang.DinhDang(dgvNV, 62, ("HoTen", "Nhân viên", 180, 190, false), ("SDT", "Điện thoại", 100, 112, false),
            ("TenDangNhap", "Tài khoản", 100, 100, false), ("VaiTro", "Vai trò", 105, 126, false));
    }

    private void VeO(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null || dgvNV.Rows[e.RowIndex].DataBoundItem is not NhanVien nv) return;
        var cot = dgvNV.Columns[e.ColumnIndex].Name;
        if (cot is not ("HoTen" or "TenDangNhap" or "VaiTro")) return;
        var t = ShopTheme.Current; var cb = e.CellBounds;
        var g = LuoiTrang.BatDau(dgvNV, e, cot == "HoTen");
        _taiKhoan.TryGetValue(nv.MaNV, out var tk);
        var f = ShopTheme.Face("Segoe UI", 10f);
        var o = new Rectangle(cb.X + S(8), cb.Y, cb.Width - S(10), cb.Height);
        if (cot == "HoTen")
        {
            int d = S(38); var avatar = new Rectangle(cb.X + S(16), cb.Y + (cb.Height - d) / 2, d, d);
            VeChung.AnhDaiDien(g, avatar, nv.HoTen);
            var f1 = ShopTheme.Face("Segoe UI Semibold", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
            int x = avatar.Right + S(12), w = cb.Right - x - S(6), y = cb.Y + (cb.Height - LuoiTrang.CaoChu(g, f1) - LuoiTrang.CaoChu(g, f2)) / 2;
            TextRenderer.DrawText(g, nv.HoTen, f1, new Rectangle(x, y, w, LuoiTrang.CaoChu(g, f1)), t.Ink, LuoiTrang.Chu);
            TextRenderer.DrawText(g, nv.ChucVu, f2, new Rectangle(x, y + LuoiTrang.CaoChu(g, f1), w, LuoiTrang.CaoChu(g, f2)), t.Muted, LuoiTrang.Chu);
        }
        else if (tk == null)
            TextRenderer.DrawText(g, "—", f, o, t.Muted, LuoiTrang.Chu | TextFormatFlags.VerticalCenter);
        else if (cot == "TenDangNhap")
            TextRenderer.DrawText(g, "@" + tk["TenDangNhap"], f, o, t.Ink, LuoiTrang.Chu | TextFormatFlags.VerticalCenter);
        else
        {
            var vaiTro = (string)tk["VaiTro"];
            var (chu, nen) = vaiTro == VaiTro.Admin ? (t.Danger, t.DangerBg)
                : vaiTro == VaiTro.QuanLy ? (Color.FromArgb(109, 40, 217), Color.FromArgb(241, 236, 254))
                : vaiTro == VaiTro.Kho ? (t.Warn, t.WarnBg) : (Color.FromArgb(29, 78, 216), Color.FromArgb(232, 240, 254));
            var fv = ShopTheme.Face("Segoe UI Semibold", 9.5f);
            var ten = PhanQuyen.TenVaiTro(vaiTro);
            int h = fv.Height + S(8), w = Math.Min(o.Width, TextRenderer.MeasureText(g, ten, fv, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + S(22));
            var vien = new Rectangle(o.X, cb.Y + (cb.Height - h) / 2, w, h);
            using (var path = ShopTheme.BoGoc(vien, h / 2)) using (var b = new SolidBrush(nen)) g.FillPath(b, path);
            TextRenderer.DrawText(g, ten, fv, vien, chu, LuoiTrang.Chu | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        LuoiTrang.KetThuc(e);
    }

    // TV1: dien cot tai khoan / vai tro cua tung nhan vien tren luoi
    private void dgvNV_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var cot = dgvNV.Columns[e.ColumnIndex].Name;
        if (cot is not ("TenDangNhap" or "VaiTro") || dgvNV.Rows[e.RowIndex].DataBoundItem is not NhanVien nv) return;
        e.Value = _taiKhoan.TryGetValue(nv.MaNV, out var tk) ? tk[cot] : "—";
        e.FormattingApplied = true;
    }

    // TV1: xoa trang o nhap, quay ve che do them nhan vien moi
    private void LamMoiNhanVien()
    {
        _maNVDangChon = 0;
        txtHoTen.Clear(); nhanPhu.Text = "Chưa lưu"; txtSDT.Clear(); txtEmail.Clear(); txtDiaChi.Clear(); txtLuong.Clear();
        cboChucVu.Text = "";
        dtpNgayVaoLam.Value = DateTime.Today;
        DatNgaySinh(null);
        maNV.Text = "Nhân viên mới";
        btnThemNV.Visible = true;
        btnSuaNV.Visible = btnXoaNV.Visible = false;
        dgvNV.ClearSelection();
        HienTaiKhoan();
        txtHoTen.Focus();
    }

    // TV1: chon 1 dong nhan vien thi do du lieu sang panel ben phai
    private void dgvNV_SelectionChanged(object? sender, EventArgs e)
    {
        // doc dong dang duoc chon: CurrentRow co the chua doi kip khi su kien nay ban ra
        if (dgvNV.SelectedRows.Count != 1 || dgvNV.SelectedRows[0].DataBoundItem is not NhanVien nv) return;
        _maNVDangChon = nv.MaNV;
        txtHoTen.Text = nv.HoTen;
        txtSDT.Text = nv.SDT ?? "";
        txtEmail.Text = nv.Email ?? "";
        txtDiaChi.Text = nv.DiaChi ?? "";
        cboChucVu.Text = nv.ChucVu;
        txtLuong.Text = nv.Luong?.ToString("0", CultureInfo.InvariantCulture) ?? "";
        dtpNgayVaoLam.Value = nv.NgayVaoLam;
        DatNgaySinh(nv.NgaySinh);
        maNV.Text = nv.HoTen;
        nhanPhu.Text = $"{nv.ChucVu} · từ {nv.NgayVaoLam:dd/MM/yyyy}";
        btnThemNV.Visible = false;
        btnSuaNV.Visible = btnXoaNV.Visible = true;
        HienTaiKhoan();
    }

    // TV1: chon lai nhan vien theo ma sau khi nap lai luoi
    private void ChonNhanVien(int ma)
    {
        foreach (DataGridViewRow r in dgvNV.Rows)
            if (r.DataBoundItem is NhanVien nv && nv.MaNV == ma)
            { dgvNV.CurrentCell = r.Cells["HoTen"]; r.Selected = true; dgvNV_SelectionChanged(this, EventArgs.Empty); return; }
        LamMoiNhanVien();
    }

    // TV1: tim nhan vien theo ten / SDT / email
    private void Tim() { NapLuoiNhanVien(); LamMoiNhanVien(); }

    // TV1: Enter trong o tim kiem = bam Tim
    private void txtTimKiem_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        Tim();
    }

    // TV1: doc o nhap va kiem tra, tra ve null (kem thong bao) neu khong hop le
    private NhanVien? DocVaKiemTraNhanVien()
    {
        var ten = txtHoTen.Text.Trim();
        var sdt = txtSDT.Text.Trim();
        var email = txtEmail.Text.Trim();
        var chucVu = cboChucVu.Text.Trim();
        decimal? luong = null;

        if (ten.Length == 0) { BaoLoi("Vui lòng nhập họ tên nhân viên.", txtHoTen); return null; }
        if (sdt.Length > 0 && !KiemTraDuLieu.LaSoDienThoai(sdt)) { BaoLoi("Số điện thoại chỉ gồm chữ số, dài 10–11 ký tự.", txtSDT); return null; }
        if (email.Length > 0 && !KiemTraDuLieu.LaEmail(email)) { BaoLoi("Email không hợp lệ.", txtEmail); return null; }
        if (chucVu.Length == 0) { BaoLoi("Vui lòng nhập hoặc chọn chức vụ.", cboChucVu); return null; }
        if (txtLuong.Text.Trim().Length > 0)
        {
            if (!decimal.TryParse(txtLuong.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var l) || l < 0)
            { BaoLoi("Lương phải là số không âm (chỉ nhập chữ số).", txtLuong); return null; }
            luong = l;
        }
        if (dtpNgayVaoLam.Value.Date > DateTime.Today) { BaoLoi("Ngày vào làm không được ở tương lai.", dtpNgayVaoLam); return null; }

        DateTime? ngaySinh = coNgaySinh ? dtpNgaySinh.Value.Date : null;
        if (ngaySinh.HasValue)
        {
            if (ngaySinh.Value > DateTime.Today.AddYears(-16)) { BaoLoi("Nhân viên phải đủ 16 tuổi.", dtpNgaySinh); return null; }
            if (ngaySinh.Value > dtpNgayVaoLam.Value.Date) { BaoLoi("Ngày sinh phải trước ngày vào làm.", dtpNgaySinh); return null; }
        }

        return new NhanVien
        {
            MaNV = _maNVDangChon, HoTen = ten, SDT = sdt, Email = email,
            DiaChi = txtDiaChi.Text.Trim(), ChucVu = chucVu, Luong = luong, NgaySinh = ngaySinh,
            NgayVaoLam = dtpNgayVaoLam.Value.Date,
        };
    }

    // TV1: them nhan vien moi
    private void ThemNhanVien()
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhanVienTaiKhoan)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        var nv = DocVaKiemTraNhanVien();
        if (nv == null) return;
        try
        {
            var ma = _nvRepo.Them(nv);
            NapLuoiNhanVien(); ChonNhanVien(ma);
            ThongBao("Đã thêm nhân viên.");
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: luu thay doi nhan vien dang chon
    private void SuaNhanVien()
    {
        var nv = DocVaKiemTraNhanVien();
        if (nv == null) return;
        try
        {
            _nvRepo.Sua(nv);
            NapLuoiNhanVien(); ChonNhanVien(nv.MaNV);
            ThongBao("Đã cập nhật nhân viên.");
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: xoa nhan vien dang chon, chan neu da co tai khoan / phieu nhap / hoa don
    private void XoaNhanVien()
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhanVienTaiKhoan)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        if (_maNVDangChon == 0) return;
        try
        {
            if (!_nvRepo.CoTheXoa(_maNVDangChon))
            {
                MessageBox.Show("Không thể xóa: nhân viên này đã có tài khoản, phiếu nhập hoặc hóa đơn.\n" +
                                "Hãy khóa tài khoản thay vì xóa nhân viên.",
                                "Nhân viên", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show($"Xóa nhân viên \"{txtHoTen.Text}\"?", "Xác nhận xóa",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _nvRepo.Xoa(_maNVDangChon);
            NapLuoiNhanVien(); LamMoiNhanVien();
            ThongBao("Đã xóa nhân viên.");
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // ===================== TAI KHOAN CUA NHAN VIEN DANG CHON =====================

    // TV1: hien dung phan tai khoan: chua luu / da co (doi quyen, khoa, reset) / cap moi; badge theo trang thai
    private void HienTaiKhoan()
    {
        DataRow? tk = null;
        if (_maNVDangChon != 0) _taiKhoan.TryGetValue(_maNVDangChon, out tk);
        _maTKDangChon = tk == null ? 0 : (int)tk["MaTK"];
        panelRoot.SuspendLayout();
        lblChuaLuu.Visible = _maNVDangChon == 0;
        tkDaCo.Visible = tk != null;
        tkCapMoi.Visible = _maNVDangChon != 0 && tk == null;
        txtTenDN.Clear(); txtMatKhau.Clear();
        if (tk != null)
        {
            var hoatDong = (bool)tk["TrangThai"];
            lblTenTK.Text = (string)tk["TenDangNhap"];
            cboVaiTroDoi.SelectedItem = (string)tk["VaiTro"];
            btnKhoaMo.Text = hoatDong ? "Khóa tài khoản" : "Mở khóa";
            DatTrangThai(hoatDong ? "Đang hoạt động" : "Đã khóa");
            btnKhoaMo.Invalidate();
        }
        else DatTrangThai(_maNVDangChon == 0 ? "" : "Chưa có tài khoản");
        panelRoot.ResumeLayout(true);
    }

    private void DatTrangThai(string chu) { badge.Text = chu; badge.Visible = chu.Length > 0; }

    // TV1: cap tai khoan moi cho nhan vien dang chon
    private void CapTaiKhoan()
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhanVienTaiKhoan)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        var maNhanVien = _maNVDangChon;
        if (maNhanVien == 0) return;
        var ten = txtTenDN.Text.Trim();
        var mk = txtMatKhau.Text;

        if (ten.Length < 3 || ten.Length > 50 || ten.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_' && c != '.'))
        { BaoLoi("Tên đăng nhập dài 3–50 ký tự, chỉ gồm chữ không dấu, số, dấu _ hoặc dấu chấm.", txtTenDN); return; }
        if (!MatKhauHelper.LaMatKhauManh(mk))
        { BaoLoi("Mật khẩu chưa đủ mạnh: tối thiểu 8 ký tự, có chữ hoa, chữ thường và chữ số.", txtMatKhau); return; }
        if (cboVaiTroCap.SelectedItem is not string vaiTro) return;

        try
        {
            if (_tkRepo.TenDangNhapDaTonTai(ten)) { BaoLoi("Tên đăng nhập đã được dùng.", txtTenDN); return; }
            if (_tkRepo.LayTheoMaNV(maNhanVien) != null) { ThongBaoLoi("Nhân viên này đã có tài khoản."); return; }
            _tkRepo.Them(new TaiKhoan { TenDangNhap = ten, VaiTro = vaiTro, MaNV = maNhanVien, TrangThai = true }, mk);
            NapLuoiNhanVien(); ChonNhanVien(maNhanVien);
            ThongBao($"Đã cấp tài khoản \"{ten}\" ({vaiTro}).");
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: doi vai tro tai khoan dang chon (khong cho ADMIN ha quyen chinh minh)
    private void DoiVaiTro()
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhanVienTaiKhoan)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        if (_maTKDangChon == 0 || cboVaiTroDoi.SelectedItem is not string vaiTro) return;
        if (_maTKDangChon == PhienDangNhap.MaTK && vaiTro != PhienDangNhap.VaiTro)
        {
            ThongBaoLoi("Bạn không thể tự đổi vai trò của chính mình.");
            return;
        }
        try
        {
            var ma = _maNVDangChon;
            _tkRepo.DoiVaiTro(_maTKDangChon, vaiTro);
            NapLuoiNhanVien(); ChonNhanVien(ma);
            ThongBao("Đã đổi vai trò. Quyền mới có hiệu lực ở thao tác kế tiếp của người đó; menu cập nhật khi họ đăng nhập lại.");
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: khoa / mo khoa tai khoan dang chon (khong cho ADMIN tu khoa chinh minh)
    private void KhoaMo()
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhanVienTaiKhoan)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        if (!_taiKhoan.TryGetValue(_maNVDangChon, out var tk)) return;
        var dangHoatDong = (bool)tk["TrangThai"];
        if (dangHoatDong && _maTKDangChon == PhienDangNhap.MaTK)
        {
            ThongBaoLoi("Bạn không thể tự khóa tài khoản của chính mình.");
            return;
        }
        try
        {
            var ma = _maNVDangChon;
            _tkRepo.DoiTrangThai(_maTKDangChon, !dangHoatDong);
            NapLuoiNhanVien(); ChonNhanVien(ma);
            ThongBao(dangHoatDong ? "Đã khóa tài khoản." : "Đã mở khóa tài khoản.");
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: reset mat khau tai khoan dang chon bang mat khau ngau nhien, hien 1 lan cho ADMIN
    private void ResetMatKhau()
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhanVienTaiKhoan)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        if (!_taiKhoan.TryGetValue(_maNVDangChon, out var tk)) return;
        var ten = (string)tk["TenDangNhap"];
        if (MessageBox.Show($"Đặt lại mật khẩu cho \"{ten}\"?", "Xác nhận",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            var mkMoi = TaoMatKhauNgauNhien();
            _tkRepo.DatMatKhau(_maTKDangChon, mkMoi);
            MessageBox.Show($"Mật khẩu mới của \"{ten}\":\n\n{mkMoi}\n\nHãy gửi cho nhân viên và nhắc đổi mật khẩu sau khi đăng nhập.",
                            "Đã đặt lại mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: sinh mat khau 10 ky tu co chu hoa, chu thuong va chu so (thoa LaMatKhauManh)
    private static string TaoMatKhauNgauNhien()
    {
        const string hoa = "ABCDEFGHJKLMNPQRSTUVWXYZ", thuong = "abcdefghijkmnpqrstuvwxyz", so = "23456789";
        var tatCa = hoa + thuong + so;
        var kyTu = new List<char> { hoa[RandomNumberGenerator.GetInt32(hoa.Length)],
                                    thuong[RandomNumberGenerator.GetInt32(thuong.Length)],
                                    so[RandomNumberGenerator.GetInt32(so.Length)] };
        while (kyTu.Count < 10) kyTu.Add(tatCa[RandomNumberGenerator.GetInt32(tatCa.Length)]);
        return new string(kyTu.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray());
    }

    // ===================== DUNG CHUNG =====================

    // TV1: hien thong bao thanh cong
    private static void ThongBao(string s)
        => MessageBox.Show(s, "Nhân viên & tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Information);

    // TV1: hien thong bao khong thuc hien duoc
    private static void ThongBaoLoi(string s)
        => MessageBox.Show(s, "Nhân viên & tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    // TV1: bao loi nhap lieu va dua con tro ve o can sua
    private static void BaoLoi(string s, Control o)
    {
        ThongBaoLoi(s);
        o.Focus();
    }

    // TV1: bao loi he thong (mat ket noi CSDL, ...)
    private static void BaoLoiHeThong(Exception ex)
        => MessageBox.Show(LoiCsdl.ThongBao(ex), "Lỗi",
                           MessageBoxButtons.OK, MessageBoxIcon.Error);
}
