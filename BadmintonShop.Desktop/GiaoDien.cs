using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: trang muốn đặt nút ở dòng tiêu đề (góc phải) và đổi dòng mô tả theo dữ liệu (vd "28 đơn trong 12 tháng gần nhất")
internal interface ITrangCoTieuDe
{
    string? PhuDe { get; }
    IReadOnlyList<Control> NutTieuDe { get; }
    event EventHandler? TieuDeDoi;
}

// TV1: thẻ trắng bo góc có viền mảnh như bản thiết kế; nội dung đặt trong Padding
internal sealed class TheTrang : Panel
{
    public int BanKinh { get; set; } = 12;
    public TheTrang()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Background; Padding = new Padding(1);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? t.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = ShopTheme.BoGoc(r, LogicalToDeviceUnits(BanKinh));
        using (var b = new SolidBrush(t.Surface)) g.FillPath(b, path);
        using (var p = new Pen(t.Line)) g.DrawPath(p, path);
    }
}

// TV1: ô tìm kiếm có kính lúp, viền bo góc; TextBox thật nằm bên trong (Hop.Text dùng như TextBox)
internal sealed class OTimKiem : Panel
{
    public TextBox Hop { get; }
    private readonly string icon;
    public OTimKiem(string goiY, string icon = "")
    {
        this.icon = icon;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Hop = new TextBox { BorderStyle = BorderStyle.None, PlaceholderText = goiY, BackColor = ShopTheme.Surface, ForeColor = ShopTheme.Ink, Font = ShopTheme.Face("Segoe UI", 10.5f) };
        Controls.Add(Hop); Height = ShopTheme.CaoNut + 4; Width = 320; Margin = new Padding(0, 0, 10, 0); Cursor = Cursors.IBeam;
        Hop.GotFocus += (_, _) => Invalidate(); Hop.LostFocus += (_, _) => Invalidate();
        Click += (_, _) => Hop.Focus();
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int left = LogicalToDeviceUnits(38);
        Hop.SetBounds(left, (Height - Hop.PreferredHeight) / 2, Math.Max(10, Width - left - LogicalToDeviceUnits(10)), Hop.PreferredHeight);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Bg); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = ShopTheme.BoGoc(r, LogicalToDeviceUnits(8));
        using (var b = new SolidBrush(t.Surface)) g.FillPath(b, path);
        using (var p = new Pen(Hop.Focused ? t.Accent : t.Line)) g.DrawPath(p, path);
        TextRenderer.DrawText(g, icon, ShopTheme.IconFace(11.5f), new Rectangle(LogicalToDeviceUnits(12), 0, LogicalToDeviceUnits(20), Height), t.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }
}

// TV1: khung viền bo góc bọc các control nhập (khoảng ngày, ô chọn) để cùng kiểu với ô tìm kiếm
internal sealed class KhungO : FlowLayoutPanel
{
    private readonly string? icon;
    public KhungO(string? icon = null)
    {
        this.icon = icon;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; WrapContents = false; BackColor = ShopTheme.Surface;
        Padding = new Padding(icon == null ? 8 : 36, 4, 8, 2); Margin = new Padding(0, 0, 10, 0); MinimumSize = new Size(0, ShopTheme.CaoNut + 4);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Bg); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = ShopTheme.BoGoc(r, LogicalToDeviceUnits(8));
        using (var b = new SolidBrush(t.Surface)) g.FillPath(b, path);
        using (var p = new Pen(ContainsFocus ? t.Accent : t.Line)) g.DrawPath(p, path);
        if (icon != null) TextRenderer.DrawText(g, icon, ShopTheme.IconFace(11.5f), new Rectangle(LogicalToDeviceUnits(12), 0, LogicalToDeviceUnits(20), Height), t.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }
    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        e.Control!.GotFocus += (_, _) => Invalidate(); e.Control.LostFocus += (_, _) => Invalidate();
    }
}

// TV1: thanh tab gạch chân có số đếm ("Chờ xác nhận 4"); tab chọn có số trong viên navy
internal sealed class ThanhTab : Control
{
    private readonly List<(string Ten, int? So)> tabs = new();
    private readonly List<Rectangle> vung = new();
    private int chon, hover = -1;
    public event EventHandler? DaChon;
    public int Chon { get => chon; set { if (value == chon) return; chon = value; Invalidate(); DaChon?.Invoke(this, EventArgs.Empty); } }
    public string TenChon => tabs.Count == 0 ? "" : tabs[chon].Ten;

    public ThanhTab(params string[] ten)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        foreach (var t in ten) tabs.Add((t, null));
        Height = LogicalToDeviceUnits(50); BackColor = ShopTheme.Background; Cursor = Cursors.Hand; TabStop = true; AccessibleRole = AccessibleRole.PageTabList;
    }
    public void DatSo(string ten, int? so) { int i = tabs.FindIndex(x => x.Ten == ten); if (i >= 0) { tabs[i] = (ten, so); Invalidate(); } }

    protected override void OnMouseMove(MouseEventArgs e) { int h = vung.FindIndex(r => r.Contains(e.Location)); if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { int h = vung.FindIndex(r => r.Contains(e.Location)); if (h >= 0) { Focus(); Chon = h; } base.OnMouseClick(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left && chon > 0) Chon--; else if (e.KeyCode == Keys.Right && chon < tabs.Count - 1) Chon++;
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        using (var p = new Pen(t.Line)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        vung.Clear(); int x = 0;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        Font f = null!, fc = null!, fs = null!; int tong = 0;
        // khoảng cách giữa các tab co lại khi thanh hẹp (tối thiểu 16px); vẫn thiếu chỗ thì thu nhỏ chữ
        foreach (var co in new[] { 11f, 10f, 9f })
        {
            f = ShopTheme.Face("Segoe UI", co); fc = ShopTheme.Face("Segoe UI Semibold", co); fs = ShopTheme.Face("Segoe UI Semibold", co - 1.5f); tong = 0;
            for (int i = 0; i < tabs.Count; i++)
            {
                tong += TextRenderer.MeasureText(g, tabs[i].Ten, i == chon ? fc : f, Size.Empty, flags).Width;
                if (tabs[i].So is int n0) tong += s(8) + Math.Max(s(22), TextRenderer.MeasureText(g, n0.ToString(), fs, Size.Empty, flags).Width + s(12));
            }
            if (tong + s(16) * (tabs.Count - 1) <= Width) break;
        }
        int khoang = tabs.Count < 2 ? 0 : Math.Clamp((Width - tong) / (tabs.Count - 1), s(16), s(40));
        for (int i = 0; i < tabs.Count; i++)
        {
            var (ten, so) = tabs[i]; bool sel = i == chon;
            var font = sel ? fc : f;
            int tw = TextRenderer.MeasureText(g, ten, font, Size.Empty, flags).Width;
            string? ss = so?.ToString(ShopTheme.Vietnamese);
            int sw = ss == null ? 0 : Math.Max(s(22), TextRenderer.MeasureText(g, ss, fs, Size.Empty, flags).Width + s(12));
            int w = tw + (ss == null ? 0 : s(8) + sw);
            var r = new Rectangle(x, 0, w, Height); vung.Add(Rectangle.Inflate(r, s(10), 0));
            var ink = sel ? t.Accent : i == hover ? t.Ink : t.Muted;
            int mid = Height / 2 - s(2);
            TextRenderer.DrawText(g, ten, font, new Rectangle(x, 0, tw + 2, mid * 2), ink, flags);
            if (ss != null)
            {
                int bh = s(20); var br = new Rectangle(x + tw + s(8), mid - bh / 2, sw, bh);
                if (sel) { using var path = ShopTheme.BoGoc(br, bh / 2); using var b = new SolidBrush(t.Accent); g.FillPath(b, path); }
                TextRenderer.DrawText(g, ss, fs, br, sel ? t.OnAccent : t.Muted, flags | TextFormatFlags.HorizontalCenter);
            }
            if (sel) { using var b = new SolidBrush(t.Accent); using var path = ShopTheme.BoGoc(new Rectangle(x, Height - s(4), w, s(4)), s(2)); g.FillPath(b, path); }
            if (sel && Focused) { using var p = new Pen(Color.FromArgb(90, t.Accent)) { DashStyle = DashStyle.Dot }; g.DrawRectangle(p, Rectangle.Inflate(r, s(4), -s(8))); }
            x += w + khoang;
        }
    }
}

// TV1: vẽ dùng chung cho các màn: ảnh đại diện chữ viết tắt, ô ảnh sản phẩm giữ chỗ, dòng chữ hai tầng
internal static class VeChung
{
    // Màu nền nhạt xoay vòng cho ô ảnh sản phẩm (chưa có ảnh thật) như bản thiết kế
    private static readonly Color[] NenAnh = { Color.FromArgb(234, 240, 250), Color.FromArgb(253, 238, 233), Color.FromArgb(232, 246, 238), Color.FromArgb(240, 237, 252), Color.FromArgb(254, 243, 226) };
    public static Color MauAnh(int ma) => NenAnh[Math.Abs(ma) % NenAnh.Length];

    public static void AnhGiuCho(Graphics g, Rectangle r, int ma, int banKinh)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = ShopTheme.BoGoc(r, banKinh)) using (var b = new SolidBrush(MauAnh(ma))) g.FillPath(b, path);
        TextRenderer.DrawText(g, "", ShopTheme.IconFace(Math.Max(9f, r.Height / 4.2f)), r, Color.FromArgb(148, 163, 184),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    public static void AnhDaiDien(Graphics g, Rectangle r, string ten, bool dam = false)
    {
        var t = ShopTheme.Current; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var b = new SolidBrush(dam ? t.Accent : t.AccentSoft)) g.FillEllipse(b, r);
        TextRenderer.DrawText(g, TheNguoiDung.VietTat(ten), ShopTheme.Face("Segoe UI Semibold", Math.Max(8f, r.Height / 3.6f)), r, dam ? t.OnAccent : t.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    // Ô lưới hai dòng: dòng chính đậm/thường và dòng phụ nhỏ màu xám (vd tên khách + SĐT); icon tùy chọn bên trái
    public static void HaiDong(DataGridViewCellPaintingEventArgs e, string chinh, string? phu, Font fChinh, Color mauChinh, Color? mauPhu = null,
        bool phai = false, string? icon = null)
    {
        var t = ShopTheme.Current; var g = e.Graphics!; var cb = e.CellBounds;
        var fPhu = ShopTheme.Face("Segoe UI", 9.5f);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.NoClipping | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | (phai ? TextFormatFlags.Right : TextFormatFlags.Left);
        int pad = 10, x = cb.X + pad, w = cb.Width - pad * 2;
        if (icon != null && !phai)
        {
            TextRenderer.DrawText(g, icon, ShopTheme.IconFace(11f), new Rectangle(x, cb.Y, 20, cb.Height / 2 + (phu == null ? cb.Height / 2 : 6)), t.Muted, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
            x += 26; w -= 26;
        }
        int h1 = LuoiTrang.CaoChu(g, fChinh) + 3, h2 = phu == null ? 0 : LuoiTrang.CaoChu(g, fPhu) + 5, y = cb.Y + (cb.Height - h1 - h2) / 2;
        TextRenderer.DrawText(g, chinh, fChinh, new Rectangle(x, y, w, h1), mauChinh, flags);
        if (phu != null) TextRenderer.DrawText(g, phu, fPhu, new Rectangle(x, y + h1 + 2, w, LuoiTrang.CaoChu(g, fPhu) + 3), mauPhu ?? t.Muted, flags);
    }
}

// TV1: bộ chọn dạng phân đoạn ("7 ngày | 30 ngày | Năm nay"): nền xám nhạt, mục chọn là viên trắng/xanh nhạt chữ navy
internal sealed class ChonDoan : Control
{
    private readonly string[] muc;
    private readonly List<Rectangle> vung = new();
    private int chon, hover = -1;
    public event EventHandler? DaChon;
    public int Chon { get => chon; set { if (value == chon || value < 0 || value >= muc.Length) return; chon = value; Invalidate(); DaChon?.Invoke(this, EventArgs.Empty); } }
    public ChonDoan(params string[] muc)
    {
        this.muc = muc;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Font = ShopTheme.Face("Segoe UI", 10.5f); Cursor = Cursors.Hand; TabStop = true; AccessibleRole = AccessibleRole.PageTabList;
        Size = GetPreferredSize(Size.Empty);
    }
    public override Size GetPreferredSize(Size proposed)
    {
        int w = muc.Sum(m => TextRenderer.MeasureText(m, ShopTheme.Face("Segoe UI Semibold", Font.Size)).Width + LogicalToDeviceUnits(28)) + LogicalToDeviceUnits(10);
        return new Size(w, ShopTheme.CaoNut + LogicalToDeviceUnits(4));
    }
    protected override void OnMouseMove(MouseEventArgs e) { int h = vung.FindIndex(r => r.Contains(e.Location)); if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { int h = vung.FindIndex(r => r.Contains(e.Location)); if (h >= 0) { Focus(); Chon = h; } base.OnMouseClick(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left) Chon = chon - 1; else if (e.KeyCode == Keys.Right) Chon = chon + 1; base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Bg); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = ShopTheme.BoGoc(r, s(10))) using (var b = new SolidBrush(t.Surface)) g.FillPath(b, p);
        using (var p = ShopTheme.BoGoc(r, s(10))) using (var pen = new Pen(t.Line)) g.DrawPath(pen, p);
        vung.Clear(); int x = s(5);
        for (int i = 0; i < muc.Length; i++)
        {
            bool sel = i == chon; var f = sel ? ShopTheme.Face("Segoe UI Semibold", Font.Size) : Font;
            int w = TextRenderer.MeasureText(muc[i], ShopTheme.Face("Segoe UI Semibold", Font.Size)).Width + s(28);
            var o = new Rectangle(x, s(5), w, Height - s(10)); vung.Add(o);
            if (sel || i == hover) { using var p = ShopTheme.BoGoc(o, s(7)); using var b = new SolidBrush(sel ? t.AccentSoft : t.SurfaceAlt); g.FillPath(b, p); }
            TextRenderer.DrawText(g, muc[i], f, o, sel ? t.Accent : t.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (sel && Focused) { using var p = new Pen(Color.FromArgb(110, t.Accent)) { DashStyle = DashStyle.Dot }; g.DrawRectangle(p, Rectangle.Inflate(o, -2, -2)); }
            x += w;
        }
    }
}

// TV1: ô chọn kiểu bản thiết kế ("Mọi danh mục ˅"): hộp trắng bo góc, chữ trái, mũi tên phải; bấm mở danh sách mục
internal sealed class ChonMuc : Control
{
    private readonly List<string> muc = new();
    private int chon; private bool hover;
    public event EventHandler? DaChon;
    public IReadOnlyList<string> Muc => muc;
    public int Chon
    {
        get => chon;
        set { if (muc.Count == 0) return; value = Math.Clamp(value, 0, muc.Count - 1); if (value == chon) return; chon = value; Text = muc[chon]; Invalidate(); DaChon?.Invoke(this, EventArgs.Empty); }
    }
    public string TenChon => muc.Count == 0 ? "" : muc[chon];
    public ChonMuc(params string[] items)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        Font = ShopTheme.Face("Segoe UI", 10.5f); Cursor = Cursors.Hand; TabStop = true; AccessibleRole = AccessibleRole.ComboBox;
        Height = ShopTheme.CaoNut + 4; Margin = new Padding(0, 0, 10, 0);
        DatMuc(items);
    }
    // Đổi danh sách mục; giữ mục đang chọn nếu còn, không phát sự kiện
    public void DatMuc(IEnumerable<string> items, string? giu = null)
    {
        muc.Clear(); muc.AddRange(items);
        chon = giu == null ? 0 : Math.Max(0, muc.IndexOf(giu));
        Text = AccessibleName = TenChon;
        int w = muc.Count == 0 ? 0 : muc.Max(m => TextRenderer.MeasureText(m, Font).Width);
        Width = Math.Clamp(w + LogicalToDeviceUnits(52), LogicalToDeviceUnits(124), LogicalToDeviceUnits(210));
        Invalidate();
    }
    private void Mo()
    {
        var menu = new ContextMenuStrip { ShowCheckMargin = true, ShowImageMargin = false, Font = Font };
        for (int i = 0; i < muc.Count; i++)
        {
            int k = i; var it = new ToolStripMenuItem(muc[i]) { Checked = i == chon };
            it.Click += (_, _) => Chon = k; menu.Items.Add(it);
        }
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.MinimumSize = new Size(Width, 0);
        menu.Show(this, new Point(0, Height + LogicalToDeviceUnits(2)));
    }
    protected override void OnClick(EventArgs e) { Focus(); Mo(); base.OnClick(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down or Keys.Enter or Keys.Space || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Up) Chon = chon - 1; else if (e.KeyCode == Keys.Down && !e.Alt) Chon = chon + 1;
        else if (e.KeyCode is Keys.Enter or Keys.Space or Keys.F4 || e.KeyCode == Keys.Down && e.Alt) Mo();
        base.OnKeyDown(e);
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Bg); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = ShopTheme.BoGoc(r, s(8)))
        {
            using (var b = new SolidBrush(Enabled ? t.Surface : t.SurfaceAlt)) g.FillPath(b, path);
            using var p = new Pen(Focused ? t.Accent : hover ? Color.FromArgb(160, 180, 210) : t.Line); g.DrawPath(p, path);
        }
        bool macDinh = chon == 0;
        TextRenderer.DrawText(g, TenChon, Font, new Rectangle(s(14), 0, Width - s(48), Height), Enabled ? (macDinh ? t.Ink : t.Accent) : t.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "\uE70D", ShopTheme.IconFace(8.5f), new Rectangle(Width - s(36), 0, s(24), Height), t.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }
}

// TV1: thẻ đếm nhỏ ("● Đang bán   40"): chấm màu + nhãn bên trái, số lớn bên phải; bấm để lọc nhanh
internal sealed class TheDem : Control
{
    private readonly Color cham; private int so; private bool hover, dangChon;
    public int So { get => so; set { so = value; AccessibleDescription = value.ToString(); Invalidate(); } }
    public bool DangChon { get => dangChon; set { if (dangChon == value) return; dangChon = value; Invalidate(); } }
    public TheDem(string ten, Color cham)
    {
        this.cham = cham; Text = AccessibleName = ten;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        Cursor = Cursors.Hand; TabStop = true; AccessibleRole = AccessibleRole.PushButton; Height = LogicalToDeviceUnits(76);
    }
    protected override bool IsInputKey(Keys k) => k is Keys.Enter or Keys.Space || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Bg); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = ShopTheme.BoGoc(r, s(12)))
        {
            using (var b = new SolidBrush(dangChon ? t.AccentSoft : t.Surface)) g.FillPath(b, path);
            using var p = new Pen(dangChon || Focused ? t.Accent : hover ? Color.FromArgb(160, 180, 210) : t.Line, dangChon ? 1.5f : 1f); g.DrawPath(p, path);
        }
        int d = s(9), x = s(20);
        using (var b = new SolidBrush(cham)) g.FillEllipse(b, x, (Height - d) / 2, d, d);
        var fSo = ShopTheme.Face("Segoe UI Semibold", 20f);
        var soTxt = so.ToString("N0"); int wSo = TextRenderer.MeasureText(soTxt, fSo).Width;
        TextRenderer.DrawText(g, soTxt, fSo, new Rectangle(Width - s(20) - wSo, 0, wSo, Height), t.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, ShopTheme.Face("Segoe UI", 10.5f), new Rectangle(x + d + s(12), 0, Width - x - d - s(12) - wSo - s(28), Height), t.Ink,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}
