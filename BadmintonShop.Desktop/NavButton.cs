using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: nút điều hướng tự vẽ, một hàng gồm icon và chữ.
internal sealed class NavButton : Control
{
    private readonly string glyph, caption;
    private bool hover, active;
    // TV1: tạo nút điều hướng với icon và chữ
    public NavButton(string glyph, string caption)
    {
        this.glyph = glyph; this.caption = caption; Text = caption;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        TabStop = true; Cursor = Cursors.Hand; Margin = new Padding(2);
        AccessibleName = caption; AccessibleRole = AccessibleRole.PushButton;
    }
    public bool Active { get => active; set { active = value; Invalidate(); } }
    private int badge;
    // Số đếm hiển thị bên phải (đơn chờ xác nhận, đánh giá chờ duyệt); 0 = ẩn
    public int Badge { get => badge; set { if (badge == value) return; badge = value; Invalidate(); } }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    // TV1: con lăn trên nút cuộn danh sách điều hướng chứa nó
    protected override void OnMouseWheel(MouseEventArgs e) { if (Parent is ScrollableControl sc) sc.AutoScrollPosition = new Point(0, -sc.AutoScrollPosition.Y - e.Delta); base.OnMouseWheel(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Enter or Keys.Space || base.IsInputKey(k);
    // TV1: Enter hoặc Space kích hoạt nút khi dùng bàn phím
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }

    // MDL2 là phông biểu tượng thật của Windows; thiếu phông thì chỉ còn chữ.
    // Windows 11 có Segoe Fluent Icons (nét mảnh, gần bản thiết kế); Windows 10 dùng MDL2 cùng mã ký tự.
    private static readonly Font IconFont = ShopTheme.IconFace(13f);

    // TV1: vẽ nút: nền khi đang chọn hoặc rê chuột, vạch nhấn bên trái, icon, chữ và số đếm
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(t.NavBg);
        int s(int v) => LogicalToDeviceUnits(v);
        var box = new Rectangle(s(8), 1, Width - s(10), Height - 3);
        using var path = Round(box, s(8));
        Color ink = active ? t.NavActiveInk : t.NavInk, sub = active ? t.NavActiveInk : t.NavMuted;
        if (active || hover) { using var b = new SolidBrush(active ? t.NavActive : t.NavHover); g.FillPath(b, path); }
        if (active) { using var bar = new SolidBrush(t.Accent); using var bp = Round(new Rectangle(0, s(6), s(4), Height - s(12)), s(2)); g.FillPath(bar, bp); }
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(g, glyph, IconFont, new Rectangle(box.X + s(10), 0, s(26), Height), sub, flags | TextFormatFlags.HorizontalCenter);
        int right = box.Right - s(10);
        if (badge > 0)
        {
            var bf = ShopTheme.Face("Segoe UI Semibold", 8.5f); var txt = badge > 99 ? "99+" : badge.ToString();
            var sz = TextRenderer.MeasureText(g, txt, bf, Size.Empty, TextFormatFlags.NoPadding);
            int bh = sz.Height + s(4), bw = Math.Max(bh, sz.Width + s(12));
            var br = new Rectangle(right - bw, (Height - bh) / 2, bw, bh);
            using (var bp = Round(br, bh / 2)) using (var fill = new SolidBrush(active ? t.Accent : Color.FromArgb(255, 237, 226))) g.FillPath(fill, bp);
            TextRenderer.DrawText(g, txt, bf, br, active ? t.OnAccent : t.Highlight, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            right = br.X - s(6);
        }
        int textX = box.X + s(46);
        TextRenderer.DrawText(g, caption, ShopTheme.Face(active ? "Segoe UI Semibold" : "Segoe UI", 10.5f), new Rectangle(textX, 0, Math.Max(0, right - textX), Height), ink, flags);
        if (Focused && ShowFocusCues) { using var pen = new Pen(t.Highlight, 2); g.DrawPath(pen, path); }
    }
    // TV1: tạo hình chữ nhật bo góc cho nền nút
    private static GraphicsPath Round(Rectangle r, int d) => ShopTheme.BoGoc(r, d);
}
