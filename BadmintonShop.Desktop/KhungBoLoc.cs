using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.CompilerServices;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: khung chung cua cac cua so bo loc theo mockup "Bản cuối – Bộ lọc" (san pham, don hang, khach hang):
// moi hang = nhan ben trai + dieu khien ben phai (+ dong goi y), ke ngang giua cac hang; chan co "Xóa bộ lọc", Hủy
// va nut "Xem N ..." dem truc tiep (khoa lai khi moc duoi > moc tren hoac khong co ket qua).
public abstract class KhungBoLoc : Form
{
    protected static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly Color Navy = Color.FromArgb(30, 58, 107);
    protected readonly TableLayoutPanel bang;
    protected readonly Button nutXem;
    private readonly Panel chan;
    private readonly FlowLayoutPanel phai;
    private readonly int caoToiThieu;
    protected bool dangNap;
    private bool dangDinhDang, dangCanGiua, dangCapNhat, dangDatMoc;
    private readonly List<(OKhoang K, Label GoiY, string? Goc)> cacKhoang = [];
    private readonly List<(OKhoang K, RadioButton[] Nut, (string Nhan, decimal? Duoi, decimal? Tren)[] Moc)> cacMoc = [];

    protected KhungBoLoc(string tieuDe, int rong, int cao)
    {
        Text = tieuDe; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.Font; BackColor = ShopTheme.Surface;
        Font = ShopTheme.Face("Segoe UI", 10f); ClientSize = new Size(S(rong), S(cao)); caoToiThieu = S(cao);

        bang = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(S(28), S(4), S(28), 0), BackColor = ShopTheme.Surface, AutoScroll = true };
        bang.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(150))); bang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bang.Paint += VeKeHang;
        bang.Scroll += (_, _) => bang.Invalidate(); bang.Layout += (_, _) => bang.Invalidate();

        // chân: Xóa bộ lọc ......  [Hủy] [Xem N ...]
        var xoa = new LinkLabel { Text = "Xóa bộ lọc", AutoSize = true, LinkColor = Navy, ActiveLinkColor = Navy, Dock = DockStyle.Left, Padding = new Padding(0, S(10), 0, 0) };
        xoa.LinkClicked += (_, _) => XoaBoLoc();
        var huy = ShopTheme.Nut(new Button { Text = "Hủy", DialogResult = DialogResult.Cancel, Margin = new Padding(0, 0, S(12), 0) }, ShopTheme.KieuNut.Phu);
        nutXem = ShopTheme.Nut(new Button { Text = "Xem", Margin = Padding.Empty }, ShopTheme.KieuNut.Chinh);
        nutXem.Click += (_, _) => { DocVaoLoc(); DialogResult = DialogResult.OK; Close(); };
        phai = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface };
        phai.Controls.AddRange([huy, nutXem]);
        chan = new Panel { Dock = DockStyle.Bottom, Height = ShopTheme.CaoNut + S(32), Padding = new Padding(S(28), S(14), S(28), S(14)), BackColor = ShopTheme.Surface };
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
    /// <summary>So dong khop voi bo loc dang chon va danh tu dem, vd (18, "đơn").</summary>
    protected abstract (int SoLuong, string DanhTu) KetQuaDem();
    protected abstract void XoaLoc();

    /// <summary>Goi cuoi ham dung cua lop con, sau khi da them het cac hang.</summary>
    protected void HoanTat()
    {
        bang.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); bang.Controls.Add(new Panel { BackColor = ShopTheme.Surface }, 0, bang.RowCount++);
        ShopTheme.Apply(this); NapLai();   // chip tạo sau Apply để giữ kiểu chip
        CapNhat();
        // chan cao theo nut that (nut lon hon khi man hinh phong to), khong bi cat
        phai.PerformLayout();
        chan.Height = Math.Max(chan.Height, phai.GetPreferredSize(Size.Empty).Height + chan.Padding.Vertical);
        // cao vua du noi dung (+ cho trong cho 2 o ngay khi bam "Tùy chọn"), khong vuot man hinh
        bang.PerformLayout();
        int can = bang.Padding.Vertical + bang.GetRowHeights().Take(bang.RowCount - 1).Sum() + chan.Height + S(56);
        ClientSize = new Size(ClientSize.Width, Math.Min(Math.Max(caoToiThieu, can), Screen.FromControl(this).WorkingArea.Height - S(80)));
    }
    /// <summary>Như bấm "Xóa bộ lọc": về mặc định, các ô hiện lại.</summary>
    internal void XoaBoLoc() { XoaLoc(); NapLai(); }
    private void NapLai() { dangNap = true; try { NapTuLoc(); } finally { dangNap = false; } CapNhat(); }

    // TV1: doc lai bo loc, to do moc duoi > moc tren, cap nhat chu va trang thai nut "Xem N ..."
    protected void CapNhat()
    {
        if (dangNap || dangCapNhat) return;
        dangCapNhat = true;
        try { CapNhatNoiDung(); } finally { dangCapNhat = false; }
    }
    private void CapNhatNoiDung()
    {
        DocVaoLoc();
        // moc nhanh sang len khi 2 o so khop dung moc do
        foreach (var (k, nut, moc) in cacMoc)
        {
            var a = LocSanPham.DocSo(k.Duoi.Text); var b = LocSanPham.DocSo(k.Tren.Text);
            int khop = Array.FindIndex(moc, m => m.Duoi == a && m.Tren == b && (a == null || k.KieuDuoi.SelectedIndex == 0) && (b == null || k.KieuTren.SelectedIndex == 1));
            for (int i = 0; i < nut.Length; i++) if (nut[i].Checked != (i == khop)) nut[i].Checked = i == khop;
        }
        bool sai = false;
        foreach (var (k, goiY, goc) in cacKhoang)
        {
            var a = LocSanPham.DocSo(k.Duoi.Text); var b = LocSanPham.DocSo(k.Tren.Text);
            bool bad = a != null && b != null && a > b;
            if (k.Duoi.Parent is ONhap o1) o1.Loi = bad;
            if (k.Tren.Parent is ONhap o2) o2.Loi = bad;
            goiY.Text = bad ? "Mốc dưới phải nhỏ hơn mốc trên." : goc ?? "";
            goiY.ForeColor = bad ? ShopTheme.Current.Danger : ShopTheme.Muted;
            goiY.Font = ShopTheme.Face(bad ? "Segoe UI Semibold" : "Segoe UI", 10f);
            goiY.Visible = bad || goc != null;
            sai |= bad;
        }
        var (soLuong, danhTu) = KetQuaDem();
        nutXem.Enabled = !sai && soLuong > 0;
        nutXem.Text = sai ? $"Xem {danhTu}" : soLuong == 0 ? $"Không có {danhTu} nào khớp" : $"Xem {soLuong.ToString("N0", Vi)} {danhTu}";
    }

    // TV1: ke ngang mo giua cac hang (khong ke duoi hang cuoi)
    private void VeKeHang(object? sender, PaintEventArgs e)
    {
        var cao = bang.GetRowHeights(); int y = bang.DisplayRectangle.Top;
        using var p = new Pen(ShopTheme.Line);
        for (int i = 0; i < cao.Length - 2; i++) { y += cao[i]; e.Graphics.DrawLine(p, bang.Padding.Left, y, bang.ClientSize.Width - bang.Padding.Right, y); }
    }

    // ---- cac khoi dung hang ----
    protected Label Hang(string nhan, Control noiDung, string? goiY = null)
    {
        int row = bang.RowCount++; bang.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bang.Controls.Add(new Label { Text = nhan, AutoSize = true, ForeColor = ShopTheme.Ink, Font = ShopTheme.Face("Segoe UI Semibold", 10.5f), Margin = new Padding(0, S(22), 0, S(14)) }, 0, row);
        var o = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = ShopTheme.Surface, Margin = new Padding(0, S(14), 0, S(14)) };
        o.Controls.Add(noiDung);
        var nhanGoiY = new Label { Text = goiY ?? "", AutoSize = true, ForeColor = ShopTheme.Muted, Margin = new Padding(0, S(6), 0, 0), Visible = goiY != null };
        o.Controls.Add(nhanGoiY);
        bang.Controls.Add(o, 1, row);
        return nhanGoiY;
    }
    // TV1: mot dong dieu khien nam ngang, canh giua theo chieu doc; o so duoc boc khung bo goc
    protected FlowLayoutPanel Dong(params Control[] c)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface, Margin = Padding.Empty };
        foreach (var x in c)
        {
            Control o = x is TextBox t ? new ONhap(t) { Width = S(150) } : x;
            o.Margin = new Padding(0, 0, S(8), 0); p.Controls.Add(o);
        }
        p.Layout += (_, _) => CanGiua(p);
        return p;
    }
    private void CanGiua(FlowLayoutPanel p)
    {
        if (dangCanGiua || p.Controls.Count == 0) return;
        dangCanGiua = true;
        try
        {
            int h = p.Controls.Cast<Control>().Max(x => x.Height);
            foreach (Control x in p.Controls) { int top = Math.Max(0, (h - x.Height) / 2); if (x.Margin.Top != top) x.Margin = new Padding(x.Margin.Left, top, x.Margin.Right, 0); }
        }
        finally { dangCanGiua = false; }
    }
    protected Label Chu(string s) => new() { Text = s, AutoSize = true, ForeColor = ShopTheme.Muted };
    protected OKieu Kieu(params string[] muc)
    {
        var c = new OKieu(muc); c.SelectedIndexChanged += (_, _) => CapNhat(); return c;
    }

    // TV1: o chon cach so sanh ("từ" / "lớn hơn"...) tu ve: chu + mui ten, khong vien nhu mockup; bam hoac Enter mo danh sach
    protected sealed class OKieu : Control
    {
        private readonly string[] muc; private int chon; private bool hot;
        public event EventHandler? SelectedIndexChanged;
        public OKieu(string[] muc)
        {
            this.muc = muc; Text = muc[0];
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.ComboBox; AccessibleName = "Cách so sánh";
            Font = ShopTheme.Face("Segoe UI", 10f);
            int w = muc.Max(m => TextRenderer.MeasureText(m, Font).Width);
            Size = new Size(w + LogicalToDeviceUnits(40), LogicalToDeviceUnits(40));
        }
        public IReadOnlyList<string> Items => muc;
        public int SelectedIndex
        {
            get => chon;
            set { if (value < 0 || value >= muc.Length || value == chon) return; chon = value; Text = muc[chon]; Invalidate(); SelectedIndexChanged?.Invoke(this, EventArgs.Empty); }
        }
        private void MoDanhSach()
        {
            var menu = new ContextMenuStrip { Font = Font, ShowImageMargin = false, ShowCheckMargin = true };
            for (int i = 0; i < muc.Length; i++) { int k = i; var it = new ToolStripMenuItem(muc[i]) { Checked = i == chon }; it.Click += (_, _) => SelectedIndex = k; menu.Items.Add(it); }
            menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
            menu.Show(this, new Point(0, Height));
        }
        protected override void OnClick(EventArgs e) { Focus(); MoDanhSach(); base.OnClick(e); }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down or Keys.Enter or Keys.Space || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) SelectedIndex = chon - 1;
            else if (e.KeyCode == Keys.Down && !e.Alt) SelectedIndex = chon + 1;
            else if (e.KeyCode is Keys.Enter or Keys.Space or Keys.F4 || (e.KeyCode == Keys.Down && e.Alt)) MoDanhSach();
            else { base.OnKeyDown(e); return; }
            e.Handled = true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var t = ShopTheme.Current; var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (hot || Focused)
            {
                using var path = ShopTheme.BoGoc(r, LogicalToDeviceUnits(8));
                using (var b = new SolidBrush(t.SurfaceAlt)) g.FillPath(b, path);
                using var p = new Pen(Focused ? Navy : ShopTheme.Line); g.DrawPath(p, path);
            }
            int le = LogicalToDeviceUnits(10), mui = LogicalToDeviceUnits(22);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(le, 0, Width - le - mui, Height), ShopTheme.Muted, flags | TextFormatFlags.Left);
            TextRenderer.DrawText(g, "", ShopTheme.IconFace(8f), new Rectangle(Width - mui - LogicalToDeviceUnits(4), 0, mui, Height), ShopTheme.Muted, flags | TextFormatFlags.HorizontalCenter);
        }
    }
    protected TextBox OSo()
    {
        var o = new TextBox { Width = S(110), PlaceholderText = "không giới hạn", TextAlign = HorizontalAlignment.Right };
        o.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
        o.TextChanged += (_, _) => { DinhDang(o); CapNhat(); };
        return o;
    }

    // ---- nut chon (RadioButton tu ve): "vien" = nut bo tron dung rieng, "doan" = mot doan trong nhom dinh lien ----
    private sealed class KieuChon { public bool Vien, Dau, Cuoi, LaTru; }
    private static readonly ConditionalWeakTable<RadioButton, KieuChon> kieuChon = new();

    protected RadioButton Phan(string chu) => TaoPhan(chu, true);
    // tuCapNhat = false: nut tu lo viec cap nhat (moc nhanh dien so truoc roi moi dem lai)
    private RadioButton TaoPhan(string chu, bool tuCapNhat)
    {
        var r = new RadioButton
        {
            Text = chu, Appearance = Appearance.Button, AutoSize = false, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter,
            Font = ShopTheme.Face("Segoe UI", 10f), Margin = Padding.Empty, Cursor = Cursors.Hand,
        };
        r.FlatAppearance.BorderSize = 0;
        r.CheckedChanged += (_, _) => { r.Invalidate(); if (r.Checked && tuCapNhat) CapNhat(); };
        r.MouseEnter += (_, _) => r.Invalidate(); r.MouseLeave += (_, _) => r.Invalidate();
        r.Paint += VeChon;
        return r;
    }
    private void DatCo(RadioButton r, int le, int cao) => r.Size = new Size(TextRenderer.MeasureText(r.Text, r.Font).Width + S(le) * 2, S(cao));

    // [Tất cả | Có | Không]: cac doan dinh lien trong mot khung bo goc
    protected FlowLayoutPanel Nhom(params RadioButton[] r)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = ShopTheme.Surface, Margin = Padding.Empty };
        for (int i = 0; i < r.Length; i++)
        {
            kieuChon.AddOrUpdate(r[i], new KieuChon { Dau = i == 0, Cuoi = i == r.Length - 1, LaTru = r.Length == 2 && i == 1 && r[i].Text == "Trừ" });
            DatCo(r[i], 16, 38); p.Controls.Add(r[i]);
        }
        return p;
    }
    // (Tất cả) (Hôm nay) (7 ngày) ...: cac nut bo tron rieng, cach nhau
    private FlowLayoutPanel NhomVien(RadioButton[] r)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = ShopTheme.Surface, Margin = Padding.Empty, MaximumSize = new Size(S(620), 0) };
        foreach (var x in r) { kieuChon.AddOrUpdate(x, new KieuChon { Vien = true }); DatCo(x, 12, 36); x.Margin = new Padding(0, 0, S(8), S(8)); p.Controls.Add(x); }
        return p;
    }

    // TV1: ve mot nut chon: nen (navy khi chon, do khi la "Trừ"), vien, chu; re chuot thi sang nen
    private void VeChon(object? sender, PaintEventArgs e)
    {
        if (sender is not RadioButton r) return;
        var t = ShopTheme.Current; var g = e.Graphics;
        var k = kieuChon.TryGetValue(r, out var kc) ? kc : new KieuChon { Dau = true, Cuoi = true };
        g.Clear(r.Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        bool hot = r.Enabled && r.ClientRectangle.Contains(r.PointToClient(Cursor.Position));
        var mauChon = k.LaTru ? t.Danger : Navy;
        var nen = r.Checked ? mauChon : hot ? t.SurfaceAlt : t.Surface;
        var rect = new Rectangle(0, 0, r.Width - 1, r.Height - 1);
        int ban = k.Vien ? rect.Height / 2 : S(8);
        int trai = k.Vien || k.Dau ? ban : 0, phai = k.Vien || k.Cuoi ? ban : 0;
        using (var path = DuongBo(rect, trai, phai))
        {
            using (var b = new SolidBrush(nen)) g.FillPath(b, path);
            using var p = new Pen(r.Checked && k.Vien ? mauChon : ShopTheme.Line); g.DrawPath(p, path);
        }
        // doan giua/cuoi: xoa canh trai de chi con 1 vach ngan (canh phai cua doan truoc)
        if (!k.Vien && !k.Dau) { using var p = new Pen(nen); g.DrawLine(p, 0, 1, 0, r.Height - 2); }
        if (r.Focused && ShowFocusCues) { using var p = new Pen(Color.FromArgb(140, r.Checked ? Color.White : Navy)) { DashStyle = DashStyle.Dot }; g.DrawRectangle(p, Rectangle.Inflate(rect, -3, -3)); }
        TextRenderer.DrawText(g, r.Text, r.Font, rect, r.Checked ? Color.White : t.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
    // khung chu nhat bo goc: ban kinh trai (tren + duoi) va phai (tren + duoi) rieng
    private static GraphicsPath DuongBo(Rectangle r, int trai, int phai)
    {
        var p = new GraphicsPath();
        if (phai > 0) { p.AddArc(r.Right - phai * 2, r.Top, phai * 2, phai * 2, 270, 90); p.AddArc(r.Right - phai * 2, r.Bottom - phai * 2, phai * 2, phai * 2, 0, 90); }
        else { p.AddLine(r.Right, r.Top, r.Right, r.Bottom); }
        if (trai > 0) { p.AddArc(r.Left, r.Bottom - trai * 2, trai * 2, trai * 2, 90, 90); p.AddArc(r.Left, r.Top, trai * 2, trai * 2, 180, 90); }
        else { p.AddLine(r.Left, r.Bottom, r.Left, r.Top); }
        p.CloseFigure();
        return p;
    }

    protected static string So(decimal? v) => v?.ToString("#,##0", Vi) ?? "";
    private void DinhDang(TextBox o)
    {
        if (dangDinhDang) return;
        var moi = So(LocSanPham.DocSo(o.Text));
        if (moi == o.Text) return;
        dangDinhDang = true; int sau = o.Text.Length - o.SelectionStart; o.Text = moi; o.SelectionStart = Math.Max(0, moi.Length - sau); dangDinhDang = false;
    }

    // ---- [Lấy | Trừ] chip "hoặc" chip … (+ chọn) ----
    protected sealed class ChonNhieu(RadioButton lay, RadioButton tru, FlowLayoutPanel chip)
    {
        public RadioButton Lay { get; } = lay; public RadioButton Tru { get; } = tru; public FlowLayoutPanel Chip { get; } = chip;
        internal FlowLayoutPanel Nhom { get; set; } = null!;
        internal HashSet<string> Chon { get; set; } = [];
        internal IReadOnlyList<string> TatCa { get; set; } = [];
    }
    protected ChonNhieu HangChonNhieu(string nhan)
    {
        var c = new ChonNhieu(Phan("Lấy"), Phan("Trừ"), new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = ShopTheme.Surface, Margin = Padding.Empty, MaximumSize = new Size(S(580), 0) });
        c.Nhom = Nhom(c.Lay, c.Tru);
        c.Tru.CheckedChanged += (_, _) => { if (!dangNap) VeChip(c); };
        Hang(nhan, c.Chip);
        return c;
    }
    protected void NapChonNhieu(ChonNhieu c, bool tru, HashSet<string> chon, IReadOnlyList<string> tatCa)
    {
        c.Chon = chon; c.TatCa = tatCa;
        (tru ? c.Tru : c.Lay).Checked = true; VeChip(c);
    }
    private static string TenHien(string ten) => ten.Length == 0 ? "(không có)" : ten;

    // TV1: chip đã chọn (× để bỏ; đỏ gạch ngang khi "Trừ"), "tất cả" khi chưa chọn, "hoặc" giữa các chip, "+ chọn" mở danh sách
    private void VeChip(ChonNhieu c)
    {
        var o = c.Chip; bool tru = c.Tru.Checked;
        o.SuspendLayout(); o.Controls.Clear();
        c.Nhom.Margin = new Padding(0, 0, S(10), S(6)); o.Controls.Add(c.Nhom);
        Label Nho(string s, bool dam) => new() { Text = s, AutoSize = true, ForeColor = ShopTheme.Muted, Font = ShopTheme.Face(dam ? "Segoe UI Semibold" : "Segoe UI", 10f), Margin = new Padding(0, S(9), S(8), S(6)) };
        if (c.Chon.Count == 0) o.Controls.Add(Nho("tất cả", false));
        bool dau = true;
        foreach (var ten in c.Chon.OrderBy(x => x, StringComparer.Create(Vi, true)).ToList())
        {
            if (!dau) o.Controls.Add(Nho("hoặc", true));
            dau = false;
            var chip = new NutVe(TenHien(ten), tru ? NutVe.Loai.ChipTru : NutVe.Loai.Chip, Navy) { Margin = new Padding(0, S(2), S(8), S(6)) };
            var k = ten; chip.Click += (_, _) => { c.Chon.Remove(k); VeChip(c); CapNhat(); };
            o.Controls.Add(chip);
        }
        var them = new NutVe("+ chọn", NutVe.Loai.Them, Navy) { Margin = new Padding(0, S(1), 0, S(6)) };
        them.Click += (_, _) => MoDanhSach(c, them);
        o.Controls.Add(them);
        o.ResumeLayout(true);
    }

    // TV1: hộp chọn nhiều dưới nút "+ chọn": ô gõ để tìm + danh sách ô đánh dấu; đóng hộp thì vẽ lại chip và đếm lại
    private void MoDanhSach(ChonNhieu c, Control neo)
    {
        var t = ShopTheme.Current; int cao1 = S(34), rong = S(300), le = S(8);
        var khung = new Panel { BackColor = t.Surface, Padding = new Padding(le), Font = Font };
        khung.Paint += (_, e) => { using var p = new Pen(ShopTheme.Line); e.Graphics.DrawRectangle(p, 0, 0, khung.Width - 1, khung.Height - 1); };
        var tim = new TextBox { PlaceholderText = "Gõ để tìm…" };
        var oTim = new ONhap(tim) { Dock = DockStyle.Top };
        var ds = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = t.Surface };
        void Loc()
        {
            ds.SuspendLayout(); ds.Controls.Clear();
            foreach (var ten in c.TatCa.Where(x => tim.Text.Trim().Length == 0 || Vi.CompareInfo.IndexOf(TenHien(x), tim.Text.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))
            {
                var cb = new CheckBox { Text = TenHien(ten), Checked = c.Chon.Contains(ten), AutoSize = false, Size = new Size(rong - le * 2 - S(24), cao1), ForeColor = t.Ink, BackColor = t.Surface, Cursor = Cursors.Hand, Margin = Padding.Empty, Padding = new Padding(S(4), 0, 0, 0) };
                var k = ten; cb.CheckedChanged += (_, _) => { if (cb.Checked) c.Chon.Add(k); else c.Chon.Remove(k); };
                ds.Controls.Add(cb);
            }
            if (ds.Controls.Count == 0) ds.Controls.Add(new Label { Text = "Không tìm thấy.", AutoSize = true, ForeColor = ShopTheme.Muted, Margin = new Padding(S(4), S(8), 0, 0) });
            ds.ResumeLayout(true);
        }
        tim.TextChanged += (_, _) => Loc(); Loc();
        khung.Controls.Add(ds); khung.Controls.Add(new Panel { Dock = DockStyle.Top, Height = S(6), BackColor = t.Surface }); khung.Controls.Add(oTim);
        khung.Size = new Size(rong, le * 2 + oTim.Height + S(6) + Math.Min(Math.Max(c.TatCa.Count, 1), 7) * cao1 + S(4));
        var host = new ToolStripControlHost(khung) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = khung.Size };
        var hop = new ToolStripDropDown { Padding = Padding.Empty, AutoClose = true };
        hop.Items.Add(host);
        hop.Opened += (_, _) => tim.Focus();
        hop.Closed += (_, _) => BeginInvoke(() => { hop.Dispose(); VeChip(c); CapNhat(); });
        hop.Show(neo, new Point(0, neo.Height + S(4)));
    }

    // TV1: chip tu ve (Control, khong phai Button de ShopTheme khong to lai): chip thuong, chip "Trừ", nut "+ chọn" vien dut
    private sealed class NutVe : Control
    {
        public enum Loai { Chip, ChipTru, Them }
        private readonly Loai loai; private readonly Color navy; private bool hot;
        public NutVe(string chu, Loai loai, Color navy)
        {
            this.loai = loai; this.navy = navy; Text = chu;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = loai == Loai.Them ? "Chọn thêm" : "Bỏ " + chu;
            Font = ShopTheme.Face(loai == Loai.Them ? "Segoe UI" : "Segoe UI Semibold", 10f, loai == Loai.ChipTru ? FontStyle.Strikeout : FontStyle.Regular);
            int w = TextRenderer.MeasureText(chu, Font).Width;
            Size = loai == Loai.Them ? new Size(w + LogicalToDeviceUnits(28), LogicalToDeviceUnits(36)) : new Size(w + LogicalToDeviceUnits(12 + 30), LogicalToDeviceUnits(34));
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
        protected override bool IsInputKey(Keys k) => k is Keys.Enter or Keys.Space || base.IsInputKey(k);
        protected override void OnPaint(PaintEventArgs e)
        {
            var t = ShopTheme.Current; var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = DuongBo(r, r.Height / 2, r.Height / 2);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (loai == Loai.Them)
            {
                using (var b = new SolidBrush(hot ? t.SurfaceAlt : t.Surface)) g.FillPath(b, path);
                using (var p = new Pen(Focused || hot ? navy : ShopTheme.Muted) { DashStyle = DashStyle.Dash }) g.DrawPath(p, path);
                TextRenderer.DrawText(g, Text, Font, r, navy, flags | TextFormatFlags.HorizontalCenter);
                return;
            }
            bool tru = loai == Loai.ChipTru;
            Color nen = tru ? t.DangerBg : t.AccentSoft, chu = tru ? t.Danger : navy;
            if (hot) nen = ShopTheme.Tron(nen, chu, 0.08f);
            using (var b = new SolidBrush(nen)) g.FillPath(b, path);
            if (Focused) { using var p = new Pen(chu); g.DrawPath(p, path); }
            int le = LogicalToDeviceUnits(12), x = LogicalToDeviceUnits(28);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(le, 0, Width - le - x, Height), chu, flags | TextFormatFlags.Left);
            TextRenderer.DrawText(g, "×", ShopTheme.Face("Segoe UI", 12f), new Rectangle(Width - x, 0, x - LogicalToDeviceUnits(4), Height), chu, flags | TextFormatFlags.HorizontalCenter);
        }
    }

    // ---- [từ ˅] [số] [đến ˅] [số] đơn vị ----
    protected sealed class OKhoang(OKieu kieuDuoi, TextBox duoi, OKieu kieuTren, TextBox tren)
    {
        public OKieu KieuDuoi { get; } = kieuDuoi; public TextBox Duoi { get; } = duoi; public OKieu KieuTren { get; } = kieuTren; public TextBox Tren { get; } = tren;
    }

    // TV1: hang nut "moc nhanh" tren 2 o so (vd "Dưới 1 triệu"): bam la dien san ca 2 o ("từ" ... "bé hơn" ...), van sua tay duoc
    protected void MocNhanh(OKhoang k, params (string Nhan, decimal? Duoi, decimal? Tren)[] moc)
    {
        var nut = moc.Select(m => TaoPhan(m.Nhan, false)).ToArray();
        var hang = NhomVien(nut);
        var khoi = cacKhoang.First(x => x.K == k).GoiY.Parent!; khoi.Controls.Add(hang); khoi.Controls.SetChildIndex(hang, 0);
        for (int i = 0; i < nut.Length; i++)
        {
            var (_, duoi, tren) = moc[i]; var r = nut[i];
            r.CheckedChanged += (_, _) =>
            {
                if (!r.Checked || dangNap || dangCapNhat || dangDatMoc) return;
                dangDatMoc = true;
                try { k.KieuDuoi.SelectedIndex = 0; k.KieuTren.SelectedIndex = 1; k.Duoi.Text = So(duoi); k.Tren.Text = So(tren); }
                finally { dangDatMoc = false; }
                CapNhat();
            };
        }
        cacMoc.Add((k, nut, moc));
    }
    protected OKhoang HangKhoang(string nhan, string donVi, string? goiY = null)
    {
        var k = new OKhoang(Kieu("từ", "lớn hơn"), OSo(), Kieu("đến", "bé hơn"), OSo());
        DangKyKhoang(k, Hang(nhan, Dong(k.KieuDuoi, k.Duoi, k.KieuTren, k.Tren, Chu(donVi)), goiY), goiY);
        return k;
    }
    /// <summary>Theo doi mot khoang so de bao loi do khi moc duoi lon hon moc tren.</summary>
    protected void DangKyKhoang(OKhoang k, Label goiY, string? goiYGoc) => cacKhoang.Add((k, goiY, goiYGoc));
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

    // ---- (Tất cả) (Hôm nay) (7 ngày) (Tháng này) (Tháng trước) (Tùy chọn) + 2 ô ngày khi Tùy chọn ----
    protected sealed class ONgay(RadioButton[] muc, DateTimePicker tu, DateTimePicker den, Label goiY, FlowLayoutPanel tuyChon)
    {
        public RadioButton[] Muc { get; } = muc; public DateTimePicker Tu { get; } = tu; public DateTimePicker Den { get; } = den;
        public Label GoiY { get; } = goiY; public FlowLayoutPanel TuyChon { get; } = tuyChon;
        public KhoangNgay Chon { get { int i = Array.FindIndex(Muc, r => r.Checked); return i < 0 ? KhoangNgay.TatCa : (KhoangNgay)i; } }
    }
    protected ONgay HangNgay(string nhan)
    {
        var muc = KhoangNgayLoc.Ten.Select(Phan).ToArray();
        DateTimePicker O() { var d = new DateTimePicker { Width = S(140), Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" }; d.ValueChanged += (_, _) => CapNhat(); return d; }
        var tu = O(); var den = O();
        var tuyChon = Dong(Chu("từ"), tu, Chu("đến"), den); tuyChon.Visible = false; tuyChon.Margin = new Padding(0, S(2), 0, 0);
        var khoi = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = ShopTheme.Surface, Margin = Padding.Empty };
        khoi.Controls.Add(NhomVien(muc)); khoi.Controls.Add(tuyChon);
        var goiY = Hang(nhan, khoi, "Mọi thời gian");
        goiY.Margin = new Padding(0, 0, 0, 0);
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
