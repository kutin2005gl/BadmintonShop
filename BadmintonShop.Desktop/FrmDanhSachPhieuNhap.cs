using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

/// <summary>Danh sach phieu nhap: loc theo ngay / NCC, xem chi tiet, mo form lap phieu moi (SV1 - ROADMAP 3.1).
/// Bo cuc theo ban thiet ke: hang loc, danh sach phieu ben trai, chi tiet (the san pham) ben phai.</summary>
public class FrmDanhSachPhieuNhap : Form, ITrangCoTieuDe
{
    private readonly PhieuNhapRepository _pnRepo = new();
    private bool binding;
    private readonly BoNhoPhien<int,DataTable> details=new(BoNhoPhien<int,int>.ThoiHanMacDinh);

    private DateTimePicker dtpTuNgay = null!, dtpDenNgay = null!;
    private ComboBox cboNCC = null!;
    private DataGridView dgvPhieu = null!;
    private Label emptyState = null!, maPhieu = null!;
    private string? tongKet;
    private readonly Button btnLap;
    private Panel detailBody = null!;
    private FlowLayoutPanel cards = null!;
    private readonly Dictionary<string, Label> values = new();

    public string? PhuDe => tongKet;
    public IReadOnlyList<Control> NutTieuDe => [btnLap];
    public event EventHandler? TieuDeDoi;
    private int S(int v) => LogicalToDeviceUnits(v);

    // TV1: khoi tao form (chi giao dien, KHONG truy cap CSDL de VS Designer mo duoc)
    public FrmDanhSachPhieuNhap()
    {
        btnLap = ShopTheme.Nut(new Button { Text = "Lập phiếu nhập" }, ShopTheme.KieuNut.Chinh, "\uE710");
        btnLap.Click += (_, _) => LapPhieu();
        InitializeComponent();
    }

    // TV1: dung thanh loc, luoi phieu ben trai va panel chi tiet ben phai
    private void InitializeComponent()
    {
        Text = "Phiếu nhập hàng"; Size = new Size(1250, 800); MinimumSize = new Size(900, 560); AutoScaleMode = AutoScaleMode.Font;
        BackColor = ShopTheme.Background; Padding = new Padding(S(32), 0, S(28), S(16));
        dtpTuNgay = new DateTimePicker { Width = S(150), Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", ShowCheckBox = true, AccessibleName = "Từ ngày", Margin = new Padding(0, 3, 0, 0) };
        dtpDenNgay = new DateTimePicker { Width = S(150), Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", ShowCheckBox = true, AccessibleName = "Đến ngày", Margin = new Padding(0, 3, 0, 0) };
        cboNCC = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(240), AccessibleName = "Nhà cung cấp", Margin = new Padding(0, 3, 0, 0) };

        var oNgay = new KhungO("\uE787");
        oNgay.Controls.AddRange([dtpTuNgay, new Label { Text = "–", AutoSize = true, BackColor = ShopTheme.Surface, ForeColor = ShopTheme.Muted, Margin = new Padding(6, 6, 6, 0) }, dtpDenNgay]);
        var oNCC = new KhungO();
        oNCC.Controls.Add(cboNCC);
        var loc = ShopTheme.Nut(new Button { Text = "Lọc" }, ShopTheme.KieuNut.Phu, "\uE71C");
        loc.Click += (_, _) => NapDanhSach();
        var thanhLoc = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = ShopTheme.Background, Padding = new Padding(0, S(4), 0, S(12)) };
        foreach (Control c in new Control[] { oNgay, oNCC, loc }) { c.Margin = new Padding(0, 0, S(10), S(6)); thanhLoc.Controls.Add(c); }

        dgvPhieu = LuoiTrang.Tao();
        dgvPhieu.CurrentCellChanged += (_, _) => ChiTiet();
        dgvPhieu.DataBindingComplete += (_, _) => DinhDangCot();
        dgvPhieu.CellPainting += VeO;
        var theBang = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(1, S(6), 1, S(6)) };
        theBang.Controls.Add(dgvPhieu);

        var phai = new Panel { Dock = DockStyle.Right, Width = S(356), Padding = new Padding(S(16), 0, 0, 0), BackColor = ShopTheme.Background };
        XayChiTiet(phai);
        Controls.Add(theBang); Controls.Add(phai); Controls.Add(thanhLoc);
        ShopTheme.Apply(this);
        HienTrong("Chọn một phiếu nhập ở danh sách bên trái để xem chi tiết.");
    }

    // TV1: dung panel chi tiet ben phai: so phieu, thong tin phieu, danh sach the san pham nhap, tong gia tri
    private void XayChiTiet(Control host)
    {
        var the = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(S(20), S(16), S(16), S(16)) };
        emptyState = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface, Padding = new Padding(20) };
        detailBody = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = ShopTheme.Surface };
        maPhieu = new Label { Dock = DockStyle.Top, Height = S(32), UseMnemonic = false, Font = ShopTheme.Face("Segoe UI", 13.5f, FontStyle.Bold), ForeColor = ShopTheme.Ink, BackColor = ShopTheme.Surface };
        var badge = new HuyHieu { Text = "Đã nhập kho" };
        var hangBadge = new Panel { Dock = DockStyle.Top, Height = S(34), BackColor = ShopTheme.Surface };
        hangBadge.Controls.Add(badge);

        var info = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = ShopTheme.Surface, Padding = new Padding(0, 0, 0, S(6)) };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(28))); info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        int dong = 0;
        foreach (var (key, icon, ten) in new[] { ("TenNCC", "\uEC47", "Nhà cung cấp"), ("NgayNhap", "\uE787", "Ngày nhập"), ("NguoiLap", "\uE77B", "Người lập") })
        {
            var bieuTuong = new Label { Text = icon, Font = ShopTheme.IconFace(11f), AutoSize = true, ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface, Margin = new Padding(0, S(7), 0, 0), AccessibleName = ten };
            var value = new Label { AutoSize = true, UseMnemonic = false, Margin = new Padding(0, S(5), 0, S(2)), ForeColor = ShopTheme.Ink, BackColor = ShopTheme.Surface };
            info.Controls.Add(bieuTuong, 0, dong); info.Controls.Add(value, 1, dong++); values[key] = value;
        }
        info.SizeChanged += (_, _) => { foreach (var v in values.Values) v.MaximumSize = new Size(Math.Max(80, info.ClientSize.Width - S(32)), 0); };

        var tong = new Panel { Dock = DockStyle.Bottom, Height = S(60), BackColor = ShopTheme.SurfaceAlt, Padding = new Padding(S(14), 0, S(14), 0) };
        values["TongTien"] = new Label { Dock = DockStyle.Right, AutoSize = false, Width = S(200), TextAlign = ContentAlignment.MiddleRight, Font = ShopTheme.Face("Segoe UI", 14f, FontStyle.Bold), ForeColor = ShopTheme.Accent, BackColor = ShopTheme.SurfaceAlt };
        tong.Controls.Add(new Label { Text = "Tổng giá trị", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = ShopTheme.Face("Segoe UI Semibold", 10.5f), ForeColor = ShopTheme.Ink, BackColor = ShopTheme.SurfaceAlt });
        tong.Controls.Add(values["TongTien"]);

        cards = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = ShopTheme.Surface, Padding = new Padding(0, S(6), 0, 0) };
        cards.SizeChanged += (_, _) => XepThe();
        // Thứ tự thêm: Fill trước, các Top sau (Top thêm sau nằm cao hơn).
        detailBody.Controls.Add(cards); detailBody.Controls.Add(tong); detailBody.Controls.Add(LuoiTrang.Muc("Sản phẩm trong phiếu"));
        ((Control)detailBody.Controls[^1]).Dock = DockStyle.Top;
        detailBody.Controls.Add(info); detailBody.Controls.Add(hangBadge); detailBody.Controls.Add(maPhieu);
        the.Controls.Add(detailBody); the.Controls.Add(emptyState);
        host.Controls.Add(the);
    }

    private static string SoPhieu(int ma) => $"PN-{ma:000}";

    private void DinhDangCot()
    {
        LuoiTrang.DinhDang(dgvPhieu, 62, ("MaPN", "Số phiếu", 0, 100, false), ("TenNCC", "Nhà cung cấp", 190, 160, false),
            ("NguoiLap", "Người lập", 120, 110, false), ("TongTien", "Tổng tiền", 0, 140, true));
    }

    private void VeO(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null || dgvPhieu.Rows[e.RowIndex].DataBoundItem is not DataRowView v) return;
        var cot = dgvPhieu.Columns[e.ColumnIndex].Name;
        if (cot is not ("MaPN" or "TenNCC" or "TongTien")) return;
        var r = v.Row; var t = ShopTheme.Current; var cb = e.CellBounds;
        var g = LuoiTrang.BatDau(dgvPhieu, e, cot == "MaPN");
        var dam = ShopTheme.Face("Segoe UI Semibold", 10.5f);
        if (cot == "MaPN")
            TextRenderer.DrawText(g, SoPhieu(r.Field<int>("MaPN")), dam, new Rectangle(cb.X + S(18), cb.Y, cb.Width - S(20), cb.Height), t.Accent, LuoiTrang.Chu | TextFormatFlags.VerticalCenter);
        else if (cot == "TenNCC")
        {
            var f1 = ShopTheme.Face("Segoe UI", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
            int x = cb.X + S(8), w = cb.Width - S(14), y = cb.Y + (cb.Height - LuoiTrang.CaoChu(g, f1) - LuoiTrang.CaoChu(g, f2)) / 2;
            TextRenderer.DrawText(g, r.Field<string>("TenNCC"), f1, new Rectangle(x, y, w, LuoiTrang.CaoChu(g, f1)), t.Ink, LuoiTrang.Chu);
            TextRenderer.DrawText(g, $"{r.Field<DateTime>("NgayNhap"):dd/MM/yyyy HH:mm}", f2, new Rectangle(x, y + LuoiTrang.CaoChu(g, f1), w, LuoiTrang.CaoChu(g, f2)), t.Muted, LuoiTrang.Chu);
        }
        else
            TextRenderer.DrawText(g, DinhDang.Tien(r["TongTien"]), dam, new Rectangle(cb.X, cb.Y, cb.Width - S(8), cb.Height), t.Ink,
                LuoiTrang.Chu | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        LuoiTrang.KetThuc(e);
    }

    // TV1: khi form hien len - kiem tra quyen, mac dinh khong loc ngay, nap NCC + danh sach phieu
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (DesignMode || !QuyenForm.KiemTraKhiMo(this, ChucNang.NhaCungCapPhieuNhap)) return;
        dtpTuNgay.Value = DateTime.Today.AddDays(-30);
        dtpDenNgay.Value = DateTime.Today;
        dtpTuNgay.Checked = false;   // bo tick = khong loc theo ngay -> lan dau thay het phieu
        dtpDenNgay.Checked = false;
        NapNhaCungCap();
        NapDanhSach();
    }

    // TV1: nap ComboBox NCC, dong dau "Tất cả" = khong loc
    private void NapNhaCungCap()
    {
        try
        {
            var ds = new NhaCungCapRepository().LayTatCa();
            ds.Insert(0, new NhaCungCap { MaNCC = 0, TenNCC = "(Tất cả)" });
            cboNCC.DisplayMember = nameof(NhaCungCap.TenNCC);
            cboNCC.ValueMember = nameof(NhaCungCap.MaNCC);
            cboNCC.DataSource = ds;
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: nap danh sach phieu nhap theo bo loc, chon lai phieu co ma = chonMaPN (neu co)
    private void NapDanhSach(int chonMaPN = 0)
    {
        DateTime? tu = dtpTuNgay.Checked ? dtpTuNgay.Value.Date : null;
        DateTime? den = dtpDenNgay.Checked ? dtpDenNgay.Value.Date : null;
        if (tu > den) { MessageBox.Show("\"Từ ngày\" phải trước hoặc bằng \"Đến ngày\".", "Phiếu nhập", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        int? maNCC = cboNCC.SelectedValue is int m && m > 0 ? m : null;
        try
        {
            var dt = _pnRepo.LayDanhSachHienThi(tu, den, maNCC);
            binding=true;
            try { dgvPhieu.DataSource = dt; }finally { binding=false; }
            DinhDangCot();

            var tong = dt.AsEnumerable().Sum(r => r.Field<decimal>("TongTien"));
            tongKet = $"{dt.Rows.Count} phiếu · tổng giá trị nhập {DinhDang.Tien(tong)}";
            TieuDeDoi?.Invoke(this, EventArgs.Empty);

            foreach (DataGridViewRow r in dgvPhieu.Rows)
                if (chonMaPN != 0 && (int)r.Cells["MaPN"].Value == chonMaPN) { r.Selected = true; dgvPhieu.CurrentCell = r.Cells["MaPN"]; }
            ChiTiet();
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: chon 1 phieu thi hien thong tin va cac san pham nhap o panel ben phai
    private void ChiTiet()
    {
        if(binding)return;
        if (dgvPhieu.CurrentRow?.DataBoundItem is not DataRowView r)
        { HienTrong("Không có phiếu nhập trong khoảng lọc."); return; }
        var maPN = (int)r["MaPN"];
        try
        {
            var chiTiet = details.Lay(maPN,$"{DbHelper.ConnectionString}|{PhienDangNhap.MaTK}|{PhienDangNhap.VaiTro}|{DbHelper.DauHieuDuLieu}",()=>_pnRepo.LayChiTietHienThi(maPN));
            emptyState.Visible = false; detailBody.Visible = true;
            maPhieu.Text = $"Phiếu nhập {SoPhieu(maPN)}";
            values["TenNCC"].Text = $"{r["TenNCC"]}";
            values["NgayNhap"].Text = $"{r["NgayNhap"]:dd/MM/yyyy HH:mm}";
            values["NguoiLap"].Text = $"{r["NguoiLap"]}";
            values["TongTien"].Text = DinhDang.Tien(r["TongTien"]);
            DungThe(chiTiet);
        }
        catch (Exception ex) { BaoLoiHeThong(ex); }
    }

    // TV1: trang thai trong cua panel chi tiet (chua chon phieu / khong co phieu)
    private void HienTrong(string text)
    {
        emptyState.Text = text; emptyState.Visible = true; detailBody.Visible = false; XoaThe();
    }

    // TV1: bo cac the san pham cu
    private void XoaThe()
    {
        cards.SuspendLayout();
        foreach (Control c in cards.Controls.Cast<Control>().ToArray()) { cards.Controls.Remove(c); c.Dispose(); }
        cards.ResumeLayout();
    }

    // TV1: moi dong chi tiet thanh mot the: ten, ma · so luong × don gia nhap, thanh tien
    private void DungThe(DataTable chiTiet)
    {
        cards.SuspendLayout(); XoaThe();
        foreach (DataRow row in chiTiet.Rows)
        {
            var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var name = new Label { Text = Convert.ToString(row["TenSP"]), AutoSize = true, Font = new Font("Segoe UI", 10, FontStyle.Bold), Margin = new Padding(0, 0, 0, 2) };
            var line = new Label { Text = $"Mã {row["MaSP"]}  ·  {row["SoLuong"]} {row["DonViTinh"]} × {Convert.ToDecimal(row["DonGia"]):#,##0} đ", AutoSize = true, ForeColor = ShopTheme.Muted, Font = new Font("Segoe UI", 9), Margin = new Padding(0, 0, 0, 4) };
            var money = new Label { Text = $"{Convert.ToDecimal(row["ThanhTien"]):#,##0} đ", AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold), ForeColor = ShopTheme.Green, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            table.Controls.Add(name, 0, 0); table.Controls.Add(line, 0, 1); table.Controls.Add(money, 0, 2);
            var card = new Panel { Name = "TheSanPham", Tag = row, BackColor = ShopTheme.Surface, Padding = new Padding(S(54), S(4), 0, S(8)), Margin = new Padding(0, 0, 0, S(8)) };
            int maSP = Convert.ToInt32(row["MaSP"]);
            card.Paint += (_, e) => VeChung.AnhGiuCho(e.Graphics, new Rectangle(0, S(4), S(42), S(42)), maSP, S(8));
            card.Controls.Add(table); cards.Controls.Add(card);
        }
        cards.ResumeLayout(); XepThe();
    }

    // TV1: the luon rong bang vung cuon; ten san pham dai tu xuong dong
    private void XepThe()
    {
        if (cards.Controls.Count == 0) return;
        cards.SuspendLayout();
        cards.AutoScroll = false;
        int w = Math.Max(120, cards.ClientSize.Width - cards.Padding.Horizontal);
        foreach (var card in cards.Controls.OfType<Panel>())
        {
            var table = (TableLayoutPanel)card.Controls[0]; int inner = w - card.Padding.Horizontal - 2;
            foreach (var l in table.Controls.OfType<Label>()) l.MaximumSize = new Size(inner, 0);
            card.Width = w; table.PerformLayout(); card.Height = table.PreferredSize.Height + card.Padding.Vertical + 2;
        }
        cards.AutoScroll = true;
        cards.ResumeLayout();
    }

    // TV1: mo form lap phieu nhap moi, luu xong thi nap lai va chon phieu vua tao
    private void LapPhieu()
    {
        using var frm = new FrmPhieuNhap();
        if (frm.ShowDialog(this) != DialogResult.OK) return;
        dtpDenNgay.Checked = false;   // phieu moi co the nam ngoai khoang dang loc
        NapDanhSach(frm.MaPNVuaLuu);
    }

    // TV1: bao loi he thong (mat ket noi CSDL, ...)
    private static void BaoLoiHeThong(Exception ex)
        => MessageBox.Show(LoiCsdl.ThongBao(ex), "Lỗi",
                           MessageBoxButtons.OK, MessageBoxIcon.Error);
}
