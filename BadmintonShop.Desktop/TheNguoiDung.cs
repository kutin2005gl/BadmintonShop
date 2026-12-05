namespace BadmintonShop.Desktop;

// TV1: thẻ người dùng ở đáy thanh bên: ảnh đại diện chữ viết tắt, họ tên, vai trò và nút đăng xuất
internal sealed class TheNguoiDung : Control
{
    private readonly string hoTen, vaiTro, viet;
    private readonly Action dangXuat;
    private bool hoverThoat;

    public TheNguoiDung(string hoTen, string vaiTro, Action dangXuat)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint, true);
        this.hoTen = hoTen; this.vaiTro = vaiTro; this.dangXuat = dangXuat;
        viet = VietTat(hoTen);
        Text = AccessibleName = hoTen; BackColor = ShopTheme.Current.NavBg;
        Height = LogicalToDeviceUnits(88);
        new ToolTip().SetToolTip(this, "Đăng xuất: bấm biểu tượng bên phải");
    }

    // Hai chữ cái: chữ đầu của từ đầu và từ cuối ("Nguyễn Quản Trị" -> "NT")
    internal static string VietTat(string ten)
    {
        var tu = ten.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tu.Length == 0) return "?";
        var s = tu.Length == 1 ? tu[0][..1] : $"{tu[0][0]}{tu[^1][0]}";
        return s.ToUpper(ShopTheme.Vietnamese);
    }

    private Rectangle The => new(LogicalToDeviceUnits(12), LogicalToDeviceUnits(10), Width - LogicalToDeviceUnits(24), Height - LogicalToDeviceUnits(20));
    private Rectangle NutThoat { get { var r = The; int o = LogicalToDeviceUnits(34); return new Rectangle(r.Right - o - LogicalToDeviceUnits(8), r.Y + (r.Height - o) / 2, o, o); } }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool h = NutThoat.Contains(e.Location);
        if (h != hoverThoat) { hoverThoat = h; Cursor = h ? Cursors.Hand : Cursors.Default; Invalidate(); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { hoverThoat = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { if (NutThoat.Contains(e.Location)) dangXuat(); base.OnMouseClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(t.NavBg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var r = The;
        using (var p = ShopTheme.BoGoc(r, s(12))) using (var b = new SolidBrush(t.SurfaceAlt)) g.FillPath(b, p);
        using (var p = ShopTheme.BoGoc(r, s(12))) using (var pen = new Pen(t.Line)) g.DrawPath(pen, p);
        int o = s(40); var av = new Rectangle(r.X + s(12), r.Y + (r.Height - o) / 2, o, o);
        using (var b = new SolidBrush(t.Accent)) g.FillEllipse(b, av);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.NoClipping | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g, viet, ShopTheme.Face("Segoe UI Semibold", 10.5f), av, t.OnAccent, flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        var nut = NutThoat; int tx = av.Right + s(10), tw = Math.Max(0, nut.X - tx - s(4));
        var f1 = ShopTheme.Face("Segoe UI Semibold", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
        int cao = LuoiTrang.CaoChu(g, f1) + LuoiTrang.CaoChu(g, f2) + 6, ty = r.Y + (r.Height - cao) / 2;
        TextRenderer.DrawText(g, hoTen, f1, new Rectangle(tx, ty, tw, LuoiTrang.CaoChu(g, f1) + 3), t.Ink, flags);
        TextRenderer.DrawText(g, vaiTro, f2, new Rectangle(tx, ty + LuoiTrang.CaoChu(g, f1) + 3, tw, LuoiTrang.CaoChu(g, f2) + 3), t.Muted, flags);
        if (hoverThoat) { using var p = ShopTheme.BoGoc(nut, s(8)); using var b = new SolidBrush(t.NavHover); g.FillPath(b, p); }
        var icon = ShopTheme.IconFace(12f);
        TextRenderer.DrawText(g, "", icon, nut, hoverThoat ? t.Danger : t.Muted, flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
