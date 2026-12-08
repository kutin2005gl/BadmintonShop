using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

/// <summary>Quan ly nha cung cap: tim kiem, them, sua, xoa (SV1 - ROADMAP 2.3).</summary>
public partial class FrmNhaCungCap : Form, ITrangCoTieuDe
{
    private readonly NhaCungCapBUS _bus = new();
    private int _maDangChon;   // 0 = dang o che do them moi
    private Label nhanMa = null!, nhanPhu = null!;
    private readonly Dictionary<int, int> soPhieu = new();   // MaNCC -> so phieu nhap (chi de hien thi)
    private Button nutThemMoi = null!;
    private int tongNCC = -1;

    public string? PhuDe => tongNCC < 0 ? null : $"{tongNCC:N0} nhà cung cấp";
    public IReadOnlyList<Control> NutTieuDe => [nutThemMoi];
    public event EventHandler? TieuDeDoi;
    private int S(int v) => LogicalToDeviceUnits(v);

    // TV1: khoi tao form (chi giao dien, KHONG truy cap CSDL de VS Designer mo duoc)
    public FrmNhaCungCap()
    {
        InitializeComponent();
        DungBoCuc();
    }

    // Bố cục theo bản thiết kế: ô tìm trên, danh sách trong thẻ bên trái, panel thông tin bên phải
    private void DungBoCuc()
    {
        Text = "Nhà cung cấp";
        BackColor = ShopTheme.Background; Padding = new Padding(S(32), 0, S(28), S(16));
        nutThemMoi = ShopTheme.Nut(new Button { Text = "Thêm nhà cung cấp" }, ShopTheme.KieuNut.Chinh, "");
        nutThemMoi.Click += (_, _) => LamMoiForm();

        txtTimKiem.PlaceholderText = "Tìm tên hoặc số điện thoại";
        var oTim = new ONhap(txtTimKiem) { Width = S(340), Margin = new Padding(0, 0, S(10), S(6)) };
        ShopTheme.Nut(btnTim, ShopTheme.KieuNut.Nhat, ""); btnTim.Margin = new Padding(0, 0, 0, S(6));
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = ShopTheme.Background, Padding = new Padding(0, S(4), 0, S(12)) };
        bar.Controls.AddRange(new Control[] { oTim, btnTim });

        dgvNCC.Dock = DockStyle.Fill;
        ShopTheme.StyleGrid(dgvNCC);
        dgvNCC.ScrollBars = ScrollBars.Vertical; dgvNCC.AllowUserToResizeRows = false;
        dgvNCC.ColumnHeadersDefaultCellStyle.BackColor = ShopTheme.Surface; dgvNCC.ColumnHeadersDefaultCellStyle.SelectionBackColor = ShopTheme.Surface;
        dgvNCC.Columns.Add(new DataGridViewTextBoxColumn { Name = "SoPhieu", ReadOnly = true });
        dgvNCC.DataBindingComplete += (_, _) => DinhDangCot();
        dgvNCC.CellPainting += VeO;
        var theBang = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(1, S(6), 1, S(6)) };
        theBang.Controls.Add(dgvNCC);

        nhanMa = new Label { Height = S(30), AutoEllipsis = true, UseMnemonic = false, Font = ShopTheme.Face("Segoe UI", 13f, FontStyle.Bold), ForeColor = ShopTheme.Ink, BackColor = ShopTheme.Surface };
        nhanPhu = new Label { Height = S(22), ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface };
        var bieu = LuoiTrang.Bieu(
            ("Tên nhà cung cấp *", new ONhap(txtTen), true),
            ("Số điện thoại", new ONhap(txtSDT), false),
            ("Email", new ONhap(txtEmail), false),
            ("Địa chỉ", new ONhap(txtDiaChi), true));

        ShopTheme.Nut(btnXoa, ShopTheme.KieuNut.Nguy, ""); btnXoa.Dock = DockStyle.Left;
        ShopTheme.Nut(btnLamMoi, ShopTheme.KieuNut.Phu); btnLamMoi.Margin = new Padding(0, 0, S(10), 0);
        btnThem.Text = "Thêm"; ShopTheme.Nut(btnThem, ShopTheme.KieuNut.Chinh); btnThem.Margin = Padding.Empty;
        btnSua.Text = "Lưu thay đổi"; ShopTheme.Nut(btnSua, ShopTheme.KieuNut.Chinh); btnSua.Margin = Padding.Empty;
        var nutPhai = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface };
        nutPhai.Controls.AddRange(new Control[] { btnLamMoi, btnThem, btnSua });
        var hangNut = new Panel { Height = ShopTheme.CaoNut + S(28), Padding = new Padding(0, S(18), 0, 0), BackColor = ShopTheme.Surface };
        hangNut.Controls.Add(btnXoa); hangNut.Controls.Add(nutPhai);

        var phai = LuoiTrang.PanelPhai(396, nhanMa, nhanPhu, bieu, hangNut);
        Controls.Add(theBang); Controls.Add(phai); Controls.Add(bar);
        ShopTheme.Apply(this);
    }

    // TV1: khi form hien len - kiem tra quyen roi nap danh sach nha cung cap
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (DesignMode || !QuyenForm.KiemTraKhiMo(this, ChucNang.NhaCungCapPhieuNhap)) return;
        NapLuoi();
        LamMoiForm();
    }

    // TV1: nap lai danh sach nha cung cap tu CSDL (khi mo form va sau moi thao tac ghi), roi loc theo o tim
    private void NapLuoi()
    {
        try
        {
            soPhieu.Clear();
            foreach (var g in new PhieuNhapRepository().LayTatCa().GroupBy(p => p.MaNCC)) soPhieu[g.Key] = g.Count();
            tongNCC = _bus.NapLai().Count;
            TieuDeDoi?.Invoke(this, EventArgs.Empty);
            HienKetQuaTim();
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: loc danh sach da nap theo tu khoa (trong bo nho, khong truy van lai CSDL)
    private void HienKetQuaTim()
    {
        dgvNCC.DataSource = _bus.Tim(txtTimKiem.Text);
        DinhDangCot();
        dgvNCC.ClearSelection();
    }

    private void DinhDangCot()
    {
        LuoiTrang.DinhDang(dgvNCC, 68, ("TenNCC", "Nhà cung cấp", 230, 220, false), ("SDT", "Liên hệ", 140, 150, false), ("SoPhieu", "Phiếu nhập", 0, 110, true));
    }

    private void VeO(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null || dgvNCC.Rows[e.RowIndex].DataBoundItem is not NhaCungCap n) return;
        var cot = dgvNCC.Columns[e.ColumnIndex].Name;
        if (cot is not ("TenNCC" or "SDT" or "SoPhieu")) return;
        var t = ShopTheme.Current; var cb = e.CellBounds;
        var g = LuoiTrang.BatDau(dgvNCC, e, cot == "TenNCC");
        var f1 = ShopTheme.Face("Segoe UI Semibold", 10.5f); var f = ShopTheme.Face("Segoe UI", 10f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
        void HaiDong(int x, int w, string chinh, string? phu, Font fChinh)
        {
            bool co = !string.IsNullOrWhiteSpace(phu);
            int y = cb.Y + (cb.Height - LuoiTrang.CaoChu(g, fChinh) - (co ? LuoiTrang.CaoChu(g, f2) : 0)) / 2;
            TextRenderer.DrawText(g, chinh, fChinh, new Rectangle(x, y, w, LuoiTrang.CaoChu(g, fChinh)), t.Ink, LuoiTrang.Chu);
            if (co) TextRenderer.DrawText(g, phu, f2, new Rectangle(x, y + LuoiTrang.CaoChu(g, fChinh), w, LuoiTrang.CaoChu(g, f2)), t.Muted, LuoiTrang.Chu);
        }
        switch (cot)
        {
            case "TenNCC":
            {
                int o = S(42); var icon = new Rectangle(cb.X + S(18), cb.Y + (cb.Height - o) / 2, o, o);
                using (var p = ShopTheme.BoGoc(icon, S(9))) using (var b = new SolidBrush(t.AccentSoft)) g.FillPath(b, p);
                LuoiTrang.BieuTuong(g, "", icon, t.Accent, 13f);
                HaiDong(icon.Right + S(14), cb.Right - icon.Right - S(20), n.TenNCC, n.DiaChi, f1);
                break;
            }
            case "SDT":
                HaiDong(cb.X + S(8), cb.Width - S(12), string.IsNullOrWhiteSpace(n.SDT) ? "—" : n.SDT!, n.Email, f);
                break;
            default:
                TextRenderer.DrawText(g, soPhieu.GetValueOrDefault(n.MaNCC).ToString("N0"), f, new Rectangle(cb.X, cb.Y, cb.Width - S(8), cb.Height), t.Ink,
                    LuoiTrang.Chu | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                break;
        }
        LuoiTrang.KetThuc(e);
    }

    // Nút theo chế độ: thêm mới chỉ có "Thêm"; đang sửa có "Lưu thay đổi" và "Xóa"
    private void DatCheDo(bool themMoi)
    {
        btnThem.Enabled = themMoi;
        btnSua.Enabled = btnXoa.Enabled = !themMoi;
        btnThem.Visible = themMoi;
        btnSua.Visible = !themMoi;
    }

    // TV1: xoa trang o nhap, chuyen ve che do them moi
    private void LamMoiForm()
    {
        _maDangChon = 0;
        nhanMa.Text = "Nhà cung cấp mới";
        nhanPhu.Text = "Chưa có mã";
        txtTen.Clear(); txtDiaChi.Clear(); txtSDT.Clear(); txtEmail.Clear();
        DatCheDo(true);
        dgvNCC.ClearSelection();
        txtTen.Focus();
    }

    // TV1: chon 1 dong tren luoi thi do du lieu xuong o nhap
    private void dgvNCC_SelectionChanged(object? sender, EventArgs e)
    {
        if (dgvNCC.CurrentRow?.DataBoundItem is not NhaCungCap n || !dgvNCC.CurrentRow.Selected) return;
        _maDangChon = n.MaNCC;
        nhanMa.Text = n.TenNCC;
        nhanPhu.Text = $"Mã NCC {n.MaNCC} · {soPhieu.GetValueOrDefault(n.MaNCC):N0} phiếu nhập";
        txtTen.Text = n.TenNCC;
        txtDiaChi.Text = n.DiaChi ?? "";
        txtSDT.Text = n.SDT ?? "";
        txtEmail.Text = n.Email ?? "";
        DatCheDo(false);
    }

    // TV1: tim kiem theo ten / SDT
    private void btnTim_Click(object? sender, EventArgs e) { HienKetQuaTim(); LamMoiForm(); }

    // TV1: Enter trong o tim kiem = bam Tim
    private void txtTimKiem_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        btnTim_Click(sender, e);
    }

    // TV1: doc o nhap thanh doi tuong NhaCungCap va nho NhaCungCapBUS kiem tra; sai thi bao loi va tra ve null
    private NhaCungCap? DocVaKiemTra()
    {
        var ncc = new NhaCungCap
        {
            MaNCC = _maDangChon,
            TenNCC = txtTen.Text,
            DiaChi = txtDiaChi.Text,
            SDT = txtSDT.Text,
            Email = txtEmail.Text,
        };
        try { NhaCungCapBUS.KiemTra(ncc); }
        catch (LoiNghiepVu ex) { BaoLoi(ex.Message, OCuaTruong(ex.Truong)); return null; }
        return ncc;
    }

    // TV1: o nhap tuong ung voi truong bi loi do BUS bao
    private TextBox OCuaTruong(string? truong) => truong switch
    {
        nameof(NhaCungCap.SDT) => txtSDT,
        nameof(NhaCungCap.Email) => txtEmail,
        nameof(NhaCungCap.DiaChi) => txtDiaChi,
        _ => txtTen,
    };

    // TV1: them nha cung cap moi
    private void btnThem_Click(object? sender, EventArgs e)
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhaCungCapPhieuNhap)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        var ncc = DocVaKiemTra();
        if (ncc == null) return;
        try
        {
            _bus.Them(ncc);
            NapLuoi(); LamMoiForm();
            ThongBao("Đã thêm nhà cung cấp.");
        }
        catch (LoiNghiepVu ex) { BaoLoi(ex.Message, OCuaTruong(ex.Truong)); }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: luu thay doi nha cung cap dang chon
    private void btnSua_Click(object? sender, EventArgs e)
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhaCungCapPhieuNhap)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        var ncc = DocVaKiemTra();
        if (ncc == null) return;
        try
        {
            _bus.Sua(ncc);
            NapLuoi(); LamMoiForm();
            ThongBao("Đã cập nhật nhà cung cấp.");
        }
        catch (LoiNghiepVu ex) { BaoLoi(ex.Message, OCuaTruong(ex.Truong)); }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: xoa nha cung cap dang chon, chan neu da co phieu nhap
    private void btnXoa_Click(object? sender, EventArgs e)
    {
        if (!QuyenForm.DuQuyen(ChucNang.NhaCungCapPhieuNhap)) return;   // CDX-03: doi chieu lai tai khoan / vai tro tai thao tac ghi
        if (_maDangChon == 0) return;
        try
        {
            if (!_bus.CoTheXoa(_maDangChon))
            {
                MessageBox.Show(NhaCungCapBUS.ThongBaoKhongTheXoa,
                                "Nhà cung cấp", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show($"Xóa nhà cung cấp \"{txtTen.Text}\"?", "Xác nhận xóa",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _bus.Xoa(_maDangChon);
            NapLuoi(); LamMoiForm();
            ThongBao("Đã xóa nhà cung cấp.");
        }
        catch (LoiNghiepVu ex) { MessageBox.Show(ex.Message, "Nhà cung cấp", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: bo chon, quay ve che do them moi
    private void btnLamMoi_Click(object? sender, EventArgs e) => LamMoiForm();

    // TV1: hien thong bao thanh cong
    private static void ThongBao(string s)
        => MessageBox.Show(s, "Nhà cung cấp", MessageBoxButtons.OK, MessageBoxIcon.Information);

    // TV1: bao loi nhap lieu va dua con tro ve o can sua
    private static void BaoLoi(string s, TextBox o)
    {
        MessageBox.Show(s, "Nhà cung cấp", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        o.Focus();
    }

    // TV1: bao loi he thong (mat ket noi CSDL, ...)
    private static void BaoLoiHeThong(Exception ex)
        => MessageBox.Show(LoiCsdl.ThongBao(ex), "Lỗi",
                           MessageBoxButtons.OK, MessageBoxIcon.Error);
}
