using System.Globalization;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: khung chung cua cac cua so bo loc theo mockup "Bản cuối – Bộ lọc" (san pham, don hang, khach hang):
// moi hang = nhan ben trai + dieu khien ben phai (+ dong goi y), chan co "Xóa bộ lọc", Hủy va nut "Xem N ..." dem truc tiep.
public abstract class KhungBoLoc : Form
{
    protected static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly Color Navy = Color.FromArgb(30, 41, 82);
    protected readonly TableLayoutPanel bang;
    protected readonly Button nutXem;
    protected bool dangNap;
    private bool dangDinhDang;

    protected KhungBoLoc(string tieuDe, int rong, int cao)
    {
        Text = tieuDe; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.Font; BackColor = ShopTheme.Surface;
        Font = ShopTheme.Face("Segoe UI", 10f); ClientSize = new Size(S(rong), S(cao));

        bang = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(S(20), S(12), S(20), 0), BackColor = ShopTheme.Surface, AutoScroll = true };
        bang.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(150))); bang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // chân: Xóa bộ lọc ......  [Hủy] [Xem N ...]
        var xoa = new LinkLabel { Text = "Xóa bộ lọc", AutoSize = true, LinkColor = ShopTheme.Ink, Dock = DockStyle.Left, Padding = new Padding(0, S(10), 0, 0) };
        xoa.LinkClicked += (_, _) => XoaBoLoc();
        var huy = ShopTheme.Nut(new Button { Text = "Hủy", DialogResult = DialogResult.Cancel, Margin = new Padding(0, 0, S(10), 0) }, ShopTheme.KieuNut.Phu);
        nutXem = ShopTheme.Nut(new Button { Text = "Xem", Margin = Padding.Empty }, ShopTheme.KieuNut.Chinh);
        nutXem.Click += (_, _) => { DocVaoLoc(); DialogResult = DialogResult.OK; Close(); };
        var phai = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface };
        phai.Controls.AddRange([huy, nutXem]);
        var chan = new Panel { Dock = DockStyle.Bottom, Height = ShopTheme.CaoNut + S(28), Padding = new Padding(S(20), S(12), S(20), S(12)), BackColor = ShopTheme.Surface };
        chan.Controls.Add(xoa); chan.Controls.Add(phai);
        chan.Paint += (_, e) => { using var p = new Pen(ShopTheme.Line); e.Graphics.DrawLine(p, 0, 0, chan.Width, 0); };
        Controls.Add(bang); Controls.Add(chan);
        AcceptButton = nutXem; CancelButton = huy;
    }
    protected int S(int v) => LogicalToDeviceUnits(v);

    /// <summary>Dua gia tri bo loc vao cac o.</summary>
    protected abstract void NapTuLoc();
    /// <summary>Doc cac o vao bo loc.</summary>
    protected abstract void DocVaoLoc();
    /// <summary>Chu tren nut ap dung, vd "Xem 18 đơn".</summary>
    protected abstract string ChuNutXem();
    protected abstract void XoaLoc();

    /// <summary>Goi cuoi ham dung cua lop con, sau khi da them het cac hang.</summary>
    protected void HoanTat()
    {
        bang.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); bang.Controls.Add(new Panel { BackColor = ShopTheme.Surface }, 0, bang.RowCount++);
        ShopTheme.Apply(this); NapLai();   // chip tạo sau Apply để giữ kiểu chip
        foreach (var r in Tim(this).OfType<RadioButton>()) ToMau(r);
        CapNhat();
    }
    /// <summary>Như bấm "Xóa bộ lọc": về mặc định, các ô hiện lại.</summary>
    internal void XoaBoLoc() { XoaLoc(); NapLai(); }
    private void NapLai() { dangNap = true; try { NapTuLoc(); } finally { dangNap = false; } CapNhat(); }
    private static IEnumerable<Control> Tim(Control c) => c.Controls.Cast<Control>().SelectMany(x => Tim(x).Prepend(x));

    protected void CapNhat()
    {
        if (dangNap) return;
        DocVaoLoc();
        nutXem.Text = ChuNutXem();
    }

    // ---- cac khoi dung hang ----
    protected Label Hang(string nhan, Control noiDung, string? goiY = null)
    {
        int row = bang.RowCount++; bang.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bang.Controls.Add(new Label { Text = nhan, AutoSize = true, ForeColor = ShopTheme.Ink, Font = ShopTheme.Face("Segoe UI Semibold", 10f), Margin = new Padding(0, S(14), 0, S(12)) }, 0, row);
        var o = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = ShopTheme.Surface, Margin = new Padding(0, S(8), 0, S(8)) };
        o.Controls.Add(noiDung);
        var nhanGoiY = new Label { Text = goiY ?? "", AutoSize = true, ForeColor = ShopTheme.Muted, Font = ShopTheme.Face("Segoe UI", 8.5f), Margin = new Padding(0, S(2), 0, 0), Visible = goiY != null };
        o.Controls.Add(nhanGoiY);
        bang.Controls.Add(o, 1, row);
        return nhanGoiY;
    }
    protected FlowLayoutPanel Dong(params Control[] c)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface, Margin = Padding.Empty };
        foreach (var x in c) { x.Margin = new Padding(0, 0, S(8), 0); p.Controls.Add(x); }
        return p;
    }
    protected Label Chu(string s) => new() { Text = s, AutoSize = true, ForeColor = ShopTheme.Muted, Padding = new Padding(0, S(6), 0, 0) };
    protected ComboBox Kieu(params string[] muc)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(86), FlatStyle = FlatStyle.Flat };
        c.Items.AddRange(muc); c.SelectedIndex = 0; c.SelectedIndexChanged += (_, _) => CapNhat(); return c;
    }
    protected TextBox OSo()
    {
        var o = new TextBox { Width = S(110), PlaceholderText = "không giới hạn", TextAlign = HorizontalAlignment.Right };
        o.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
        o.TextChanged += (_, _) => { DinhDang(o); CapNhat(); };
        return o;
    }
    protected RadioButton Phan(string chu)
    {
        var r = new RadioButton
        {
            Text = chu, Appearance = Appearance.Button, AutoSize = true, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter,
            MinimumSize = new Size(S(52), S(30)), Margin = Padding.Empty, Cursor = Cursors.Hand,
        };
        r.CheckedChanged += (_, _) => { ToMau(r); if (r.Checked) CapNhat(); };
        return r;
    }
    protected FlowLayoutPanel Nhom(params RadioButton[] r)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface, Margin = new Padding(0, 0, S(10), 0) };
        foreach (var x in r) { x.FlatAppearance.BorderColor = ShopTheme.Line; p.Controls.Add(x); ToMau(x); }
        return p;
    }
    private static void ToMau(RadioButton r)
    {
        r.BackColor = r.Checked ? Navy : ShopTheme.Surface;
        r.ForeColor = r.Checked ? Color.White : ShopTheme.Ink;
        r.FlatAppearance.CheckedBackColor = Navy;
    }
    protected static string So(decimal? v) => v?.ToString("#,##0", Vi) ?? "";
    private void DinhDang(TextBox o)
    {
        if (dangDinhDang) return;
        var moi = So(LocSanPham.DocSo(o.Text));
        if (moi == o.Text) return;
        dangDinhDang = true; int sau = o.Text.Length - o.SelectionStart; o.Text = moi; o.SelectionStart = Math.Max(0, moi.Length - sau); dangDinhDang = false;
    }

    // ---- [Lấy | Trừ] chip… "+ chọn" ----
    protected sealed class ChonNhieu(RadioButton lay, RadioButton tru, FlowLayoutPanel chip)
    {
        public RadioButton Lay { get; } = lay; public RadioButton Tru { get; } = tru; public FlowLayoutPanel Chip { get; } = chip;
    }
    protected ChonNhieu HangChonNhieu(string nhan)
    {
        var c = new ChonNhieu(Phan("Lấy"), Phan("Trừ"), new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = ShopTheme.Surface, Margin = Padding.Empty, MaximumSize = new Size(S(420), 0) });
        Hang(nhan, Dong(Nhom(c.Lay, c.Tru), c.Chip));
        return c;
    }
    protected void NapChonNhieu(ChonNhieu c, bool tru, HashSet<string> chon, IReadOnlyList<string> tatCa)
    {
        (tru ? c.Tru : c.Lay).Checked = true; VeChip(c.Chip, chon, tatCa);
    }
    // chip đã chọn (× để bỏ), "tất cả" khi chưa chọn, "hoặc" giữa các chip, "+ chọn" mở danh sách chọn nhiều
    private void VeChip(FlowLayoutPanel o, HashSet<string> chon, IReadOnlyList<string> tatCa)
    {
        o.SuspendLayout(); o.Controls.Clear();
        if (chon.Count == 0) o.Controls.Add(new Label { Text = "tất cả", AutoSize = true, ForeColor = ShopTheme.Muted, Margin = new Padding(0, S(6), S(8), 0) });
        bool dau = true;
        foreach (var ten in chon.OrderBy(x => x, StringComparer.Create(Vi, true)))
        {
            if (!dau) o.Controls.Add(new Label { Text = "hoặc", AutoSize = true, ForeColor = ShopTheme.Muted, Margin = new Padding(0, S(6), S(6), 0) });
            dau = false;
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

    // ---- [từ ˅] [số] [đến ˅] [số] đơn vị ----
    protected sealed class OKhoang(ComboBox kieuDuoi, TextBox duoi, ComboBox kieuTren, TextBox tren)
    {
        public ComboBox KieuDuoi { get; } = kieuDuoi; public TextBox Duoi { get; } = duoi; public ComboBox KieuTren { get; } = kieuTren; public TextBox Tren { get; } = tren;
    }
    protected OKhoang HangKhoang(string nhan, string donVi, string? goiY = null)
    {
        var k = new OKhoang(Kieu("từ", "lớn hơn"), OSo(), Kieu("đến", "bé hơn"), OSo());
        Hang(nhan, Dong(k.KieuDuoi, k.Duoi, k.KieuTren, k.Tren, Chu(donVi)), goiY);
        return k;
    }
    protected static void NapKhoang(OKhoang o, KhoangSo k)
    {
        o.KieuDuoi.SelectedIndex = k.DuoiNghiem ? 1 : 0; o.KieuTren.SelectedIndex = k.TrenNghiem ? 1 : 0;
        o.Duoi.Text = So(k.Duoi); o.Tren.Text = So(k.Tren);
    }
    protected static void DocKhoang(OKhoang o, KhoangSo k)
    {
        k.Duoi = LocSanPham.DocSo(o.Duoi.Text); k.DuoiNghiem = o.KieuDuoi.SelectedIndex == 1;
        k.Tren = LocSanPham.DocSo(o.Tren.Text); k.TrenNghiem = o.KieuTren.SelectedIndex == 1;
    }

    // ---- [Tất cả | Hôm nay | 7 ngày | Tháng này | Tháng trước | Tùy chọn] + 2 ô ngày khi Tùy chọn ----
    protected sealed class ONgay(RadioButton[] muc, DateTimePicker tu, DateTimePicker den, Label goiY, FlowLayoutPanel tuyChon)
    {
        public RadioButton[] Muc { get; } = muc; public DateTimePicker Tu { get; } = tu; public DateTimePicker Den { get; } = den;
        public Label GoiY { get; } = goiY; public FlowLayoutPanel TuyChon { get; } = tuyChon;
        public KhoangNgay Chon { get { int i = Array.FindIndex(Muc, r => r.Checked); return i < 0 ? KhoangNgay.TatCa : (KhoangNgay)i; } }
    }
    protected ONgay HangNgay(string nhan)
    {
        var muc = KhoangNgayLoc.Ten.Select(Phan).ToArray();
        DateTimePicker O() { var d = new DateTimePicker { Width = S(130), Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" }; d.ValueChanged += (_, _) => CapNhat(); return d; }
        var tu = O(); var den = O();
        var tuyChon = Dong(Chu("từ"), tu, Chu("đến"), den); tuyChon.Visible = false; tuyChon.Margin = new Padding(0, S(6), 0, 0);
        var khoi = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = ShopTheme.Surface, Margin = Padding.Empty };
        khoi.Controls.Add(Nhom(muc)); khoi.Controls.Add(tuyChon);
        var goiY = Hang(nhan, khoi, "Mọi thời gian");
        var o = new ONgay(muc, tu, den, goiY, tuyChon);
        foreach (var r in muc) r.CheckedChanged += (_, _) => tuyChon.Visible = o.Chon == KhoangNgay.TuyChon;
        return o;
    }
    protected static void NapNgay(ONgay o, KhoangNgay k, DateTime? tu, DateTime? den)
    {
        o.Muc[(int)k].Checked = true; o.TuyChon.Visible = k == KhoangNgay.TuyChon;
        o.Tu.Value = tu ?? DateTime.Today.AddDays(-30); o.Den.Value = den ?? DateTime.Today;
    }
    protected static (KhoangNgay K, DateTime? Tu, DateTime? Den) DocNgay(ONgay o)
    {
        var k = o.Chon; var tu = k == KhoangNgay.TuyChon ? o.Tu.Value.Date : (DateTime?)null; var den = k == KhoangNgay.TuyChon ? o.Den.Value.Date : (DateTime?)null;
        o.GoiY.Text = KhoangNgayLoc.MoTa(k, DateTime.Today, tu, den); o.GoiY.Visible = true;
        return (k, tu, den);
    }

    // ---- [Tất cả | Có | Không] ----
    protected RadioButton[] HangCoKhong(string nhan, string tatCa = "Tất cả", string co = "Có", string khong = "Không", string? goiY = null)
    {
        var r = new[] { Phan(tatCa), Phan(co), Phan(khong) };
        Hang(nhan, Nhom(r), goiY);
        return r;
    }
    protected static void NapCoKhong(RadioButton[] r, bool? v) => r[v == null ? 0 : v.Value ? 1 : 2].Checked = true;
    protected static bool? DocCoKhong(RadioButton[] r) => r[0].Checked ? null : r[1].Checked;
}
