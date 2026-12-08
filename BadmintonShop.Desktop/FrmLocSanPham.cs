using System.Globalization;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: cửa sổ "Bộ lọc sản phẩm" theo mockup Bản cuối – Bộ lọc: giá bán, danh mục, thương hiệu (Lấy / Trừ), tồn kho, đang bán.
// Đếm trực tiếp số sản phẩm khớp trên nút "Xem N sản phẩm"; bấm nút đó mới áp dụng, Hủy giữ bộ lọc cũ.
public sealed class FrmLocSanPham : Form
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private readonly Func<LocSanPham, int> dem;
    private readonly IReadOnlyList<string> tatCaDanhMuc, tatCaThuongHieu;
    private readonly LocSanPham loc;
    private bool dangNap;

    private ComboBox giaDuoiKieu = null!, giaTrenKieu = null!, tonDuoiKieu = null!, tonTrenKieu = null!;
    private TextBox giaDuoi = null!, giaTren = null!, tonDuoi = null!, tonTren = null!;
    private RadioButton dmLay = null!, dmTru = null!, thLay = null!, thTru = null!, banTatCa = null!, banCo = null!, banKhong = null!;
    private FlowLayoutPanel chipDm = null!, chipTh = null!;
    private Button nutXem = null!;

    /// <summary>Bộ lọc người dùng chọn khi bấm "Xem N sản phẩm".</summary>
    public LocSanPham KetQua => loc;

    public FrmLocSanPham(LocSanPham hienTai, IReadOnlyList<string> danhMuc, IReadOnlyList<string> thuongHieu, Func<LocSanPham, int> demKhop)
    {
        loc = hienTai.SaoChep(); tatCaDanhMuc = danhMuc; tatCaThuongHieu = thuongHieu; dem = demKhop;
        Text = "Bộ lọc sản phẩm"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.Font; BackColor = ShopTheme.Surface;
        Font = ShopTheme.Face("Segoe UI", 10f); ClientSize = new Size(S(640), S(470));
        XayGiaoDien(); NapTuLoc(); ShopTheme.Apply(this); CapNhat();
    }
    private int S(int v) => LogicalToDeviceUnits(v);

    private void XayGiaoDien()
    {
        var bang = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(S(20), S(12), S(20), 0), BackColor = ShopTheme.Surface, AutoScroll = true };
        bang.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(120))); bang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // Giá bán: [lớn hơn ˅] [200.000]  [bé hơn ˅] [400.000] đ
        giaDuoiKieu = Kieu("lớn hơn", "từ"); giaTrenKieu = Kieu("bé hơn", "đến");
        giaDuoi = OSo(); giaTren = OSo();
        Hang(bang, "Giá bán", Dong(giaDuoiKieu, giaDuoi, giaTrenKieu, giaTren, Chu("đ")), "Bỏ trống một ô nghĩa là không giới hạn");

        // Danh mục / Thương hiệu: [Lấy | Trừ]  chip…  + chọn
        (dmLay, dmTru) = (Phan("Lấy"), Phan("Trừ")); chipDm = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = ShopTheme.Surface, Margin = Padding.Empty, MaximumSize = new Size(S(380), 0) };
        Hang(bang, "Danh mục", Dong(Nhom(dmLay, dmTru), chipDm));
        (thLay, thTru) = (Phan("Lấy"), Phan("Trừ")); chipTh = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = ShopTheme.Surface, Margin = Padding.Empty, MaximumSize = new Size(S(380), 0) };
        Hang(bang, "Thương hiệu", Dong(Nhom(thLay, thTru), chipTh));

        // Tồn kho: [từ ˅] [không giới hạn] đến [đến ˅] [không giới hạn] cái
        tonDuoiKieu = Kieu("từ", "lớn hơn"); tonTrenKieu = Kieu("đến", "bé hơn");
        tonDuoi = OSo(); tonTren = OSo();
        Hang(bang, "Tồn kho", Dong(tonDuoiKieu, tonDuoi, tonTrenKieu, tonTren, Chu("cái")));

        // Đang bán: [Tất cả | Có | Không]
        (banTatCa, banCo, banKhong) = (Phan("Tất cả"), Phan("Có"), Phan("Không"));
        Hang(bang, "Đang bán", Nhom(banTatCa, banCo, banKhong));
        bang.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); bang.Controls.Add(new Panel { BackColor = ShopTheme.Surface }, 0, bang.RowCount++);

        // chân: Xóa bộ lọc ......  [Hủy] [Xem N sản phẩm]
        var xoa = new LinkLabel { Text = "Xóa bộ lọc", AutoSize = true, LinkColor = ShopTheme.Ink, Dock = DockStyle.Left, Padding = new Padding(0, S(10), 0, 0) };
        xoa.LinkClicked += (_, _) => { loc.XoaHet(); NapTuLoc(); CapNhat(); };
        var huy = ShopTheme.Nut(new Button { Text = "Hủy", DialogResult = DialogResult.Cancel, Margin = new Padding(0, 0, S(10), 0) }, ShopTheme.KieuNut.Phu);
        nutXem = ShopTheme.Nut(new Button { Text = "Xem sản phẩm", Margin = Padding.Empty }, ShopTheme.KieuNut.Chinh);
        nutXem.Click += (_, _) => { DocVaoLoc(); DialogResult = DialogResult.OK; Close(); };
        var phai = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface };
        phai.Controls.AddRange([huy, nutXem]);
        var chan = new Panel { Dock = DockStyle.Bottom, Height = ShopTheme.CaoNut + S(28), Padding = new Padding(S(20), S(12), S(20), S(12)), BackColor = ShopTheme.Surface };
        chan.Controls.Add(xoa); chan.Controls.Add(phai);
        chan.Paint += (_, e) => { using var p = new Pen(ShopTheme.Line); e.Graphics.DrawLine(p, 0, 0, chan.Width, 0); };
        Controls.Add(bang); Controls.Add(chan);
        AcceptButton = nutXem; CancelButton = huy;

        foreach (var o in new[] { giaDuoi, giaTren, tonDuoi, tonTren }) o.TextChanged += (_, _) => { DinhDang(o); CapNhat(); };
        foreach (var c in new[] { giaDuoiKieu, giaTrenKieu, tonDuoiKieu, tonTrenKieu }) c.SelectedIndexChanged += (_, _) => CapNhat();
        foreach (var r in new[] { dmLay, dmTru, thLay, thTru, banTatCa, banCo, banKhong }) r.CheckedChanged += (_, _) => { ToMau(r); if (r.Checked) CapNhat(); };
    }

    private void Hang(TableLayoutPanel bang, string nhan, Control noiDung, string? goiY = null)
    {
        int row = bang.RowCount++; bang.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bang.Controls.Add(new Label { Text = nhan, AutoSize = true, ForeColor = ShopTheme.Ink, Font = ShopTheme.Face("Segoe UI Semibold", 10f), Margin = new Padding(0, S(14), 0, S(12)) }, 0, row);
        var o = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = ShopTheme.Surface, Margin = new Padding(0, S(8), 0, S(8)) };
        o.Controls.Add(noiDung);
        if (goiY != null) o.Controls.Add(new Label { Text = goiY, AutoSize = true, ForeColor = ShopTheme.Muted, Font = ShopTheme.Face("Segoe UI", 8.5f), Margin = new Padding(0, S(2), 0, 0) });
        bang.Controls.Add(o, 1, row);
    }
    private FlowLayoutPanel Dong(params Control[] c)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface, Margin = Padding.Empty };
        foreach (var x in c) { x.Margin = new Padding(0, 0, S(8), 0); p.Controls.Add(x); }
        return p;
    }
    private Label Chu(string s) => new() { Text = s, AutoSize = true, ForeColor = ShopTheme.Muted, Padding = new Padding(0, S(6), 0, 0) };
    private ComboBox Kieu(params string[] muc)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(86), FlatStyle = FlatStyle.Flat };
        c.Items.AddRange(muc); c.SelectedIndex = 0; return c;
    }
    private TextBox OSo()
    {
        var o = new TextBox { Width = S(110), PlaceholderText = "không giới hạn", TextAlign = HorizontalAlignment.Right };
        o.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
        return o;
    }
    private RadioButton Phan(string chu) => new()
    {
        Text = chu, Appearance = Appearance.Button, AutoSize = true, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter,
        MinimumSize = new Size(S(52), S(30)), Margin = Padding.Empty, Cursor = Cursors.Hand,
    };
    private FlowLayoutPanel Nhom(params RadioButton[] r)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface, Margin = new Padding(0, 0, S(10), 0) };
        foreach (var x in r) { x.FlatAppearance.BorderColor = ShopTheme.Line; p.Controls.Add(x); ToMau(x); }
        return p;
    }
    private static void ToMau(RadioButton r)
    {
        r.BackColor = r.Checked ? Color.FromArgb(30, 41, 82) : ShopTheme.Surface;
        r.ForeColor = r.Checked ? Color.White : ShopTheme.Ink;
        r.FlatAppearance.CheckedBackColor = Color.FromArgb(30, 41, 82);
    }

    // chip danh mục / thương hiệu đã chọn (× để bỏ), "tất cả" khi chưa chọn, "+ chọn" mở danh sách
    private void VeChip(FlowLayoutPanel o, HashSet<string> chon, IReadOnlyList<string> tatCa)
    {
        o.SuspendLayout(); o.Controls.Clear();
        if (chon.Count == 0) o.Controls.Add(new Label { Text = "tất cả", AutoSize = true, ForeColor = ShopTheme.Muted, Margin = new Padding(0, S(6), S(8), 0) });
        foreach (var ten in chon.OrderBy(x => x, StringComparer.Create(Vi, true)))
        {
            var chip = new Button { Text = (ten.Length == 0 ? "(không có)" : ten) + "  ×", AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(232, 240, 254), ForeColor = Color.FromArgb(29, 78, 216), Margin = new Padding(0, 0, S(6), S(4)), Cursor = Cursors.Hand };
            chip.FlatAppearance.BorderSize = 0;
            var k = ten; chip.Click += (_, _) => { chon.Remove(k); VeChip(o, chon, tatCa); CapNhat(); };
            o.Controls.Add(chip);
        }
        var them = new LinkLabel { Text = "+ chọn", AutoSize = true, LinkColor = ShopTheme.Accent, Margin = new Padding(0, S(6), 0, 0) };
        them.LinkClicked += (_, _) =>
        {
            var menu = new ContextMenuStrip { Font = Font };
            foreach (var ten in tatCa)
            {
                var it = new ToolStripMenuItem(ten.Length == 0 ? "(không có)" : ten) { Checked = chon.Contains(ten), CheckOnClick = true };
                var k = ten; it.CheckedChanged += (_, _) => { if (it.Checked) chon.Add(k); else chon.Remove(k); };
                menu.Items.Add(it);
            }
            menu.Closing += (_, e) => { if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true; };   // chọn nhiều mục không đóng menu
            menu.Closed += (_, _) => { BeginInvoke(() => { menu.Dispose(); VeChip(o, chon, tatCa); CapNhat(); }); };
            menu.Show(them, new Point(0, them.Height));
        };
        o.Controls.Add(them);
        o.ResumeLayout(true);
    }

    private void NapTuLoc()
    {
        dangNap = true;
        giaDuoiKieu.SelectedIndex = loc.GiaDuoiNghiem ? 0 : 1; giaTrenKieu.SelectedIndex = loc.GiaTrenNghiem ? 0 : 1;
        tonDuoiKieu.SelectedIndex = loc.TonDuoiNghiem ? 1 : 0; tonTrenKieu.SelectedIndex = loc.TonTrenNghiem ? 1 : 0;
        giaDuoi.Text = So(loc.GiaDuoi); giaTren.Text = So(loc.GiaTren); tonDuoi.Text = So(loc.TonDuoi); tonTren.Text = So(loc.TonTren);
        (loc.TruDanhMuc ? dmTru : dmLay).Checked = true; (loc.TruThuongHieu ? thTru : thLay).Checked = true;
        (loc.DangBan == null ? banTatCa : loc.DangBan.Value ? banCo : banKhong).Checked = true;
        VeChip(chipDm, loc.DanhMuc, tatCaDanhMuc); VeChip(chipTh, loc.ThuongHieu, tatCaThuongHieu);
        dangNap = false;
    }
    private static string So(decimal? v) => v?.ToString("#,##0", Vi) ?? "";

    // đọc các ô vào bộ lọc (danh sách danh mục / thương hiệu đã cập nhật trực tiếp khi chọn chip)
    private void DocVaoLoc()
    {
        loc.GiaDuoi = LocSanPham.DocSo(giaDuoi.Text); loc.GiaDuoiNghiem = giaDuoiKieu.SelectedIndex == 0;
        loc.GiaTren = LocSanPham.DocSo(giaTren.Text); loc.GiaTrenNghiem = giaTrenKieu.SelectedIndex == 0;
        loc.TonDuoi = LocSanPham.DocSo(tonDuoi.Text) is decimal a && a <= int.MaxValue ? (int)a : null; loc.TonDuoiNghiem = tonDuoiKieu.SelectedIndex == 1;
        loc.TonTren = LocSanPham.DocSo(tonTren.Text) is decimal b && b <= int.MaxValue ? (int)b : null; loc.TonTrenNghiem = tonTrenKieu.SelectedIndex == 1;
        loc.TruDanhMuc = dmTru.Checked; loc.TruThuongHieu = thTru.Checked;
        loc.DangBan = banTatCa.Checked ? null : banCo.Checked;
    }

    private void CapNhat()
    {
        if (dangNap) return;
        DocVaoLoc();
        int n = dem(loc);
        nutXem.Text = $"Xem {n:N0} sản phẩm";
    }

    private bool dangDinhDang;
    private void DinhDang(TextBox o)
    {
        if (dangDinhDang) return;
        var moi = So(LocSanPham.DocSo(o.Text));
        if (moi == o.Text) return;
        dangDinhDang = true; int sau = o.Text.Length - o.SelectionStart; o.Text = moi; o.SelectionStart = Math.Max(0, moi.Length - sau); dangDinhDang = false;
    }
}
