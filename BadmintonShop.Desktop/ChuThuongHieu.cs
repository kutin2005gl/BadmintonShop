namespace BadmintonShop.Desktop;

// TV1: logo trên đầu thanh bên theo bản thiết kế: ô vuông navy chữ "B" có vạch cam, bên phải "Badminton" (navy) và "SHOP" (cam, giãn chữ)
internal sealed class ChuThuongHieu : Control
{
    private const TextFormatFlags Co = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
    private static Font Ten => ShopTheme.Face("Segoe UI", 14.5f, FontStyle.Bold);
    private static Font Phu => ShopTheme.Face("Segoe UI", 9.5f, FontStyle.Bold);
    private static Font ChuB => ShopTheme.Face("Segoe UI", 17f, FontStyle.Bold);

    // TV1: tạo khối logo, chiều cao theo DPI để không bị cắt khi phóng to màn hình
    public ChuThuongHieu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint, true);
        Text = AccessibleName = "BADMINTON SHOP"; BackColor = ShopTheme.Current.NavBg;
        Height = LogicalToDeviceUnits(84);
    }

    // TV1: vẽ ô logo và hai dòng tên cửa hàng
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(t.NavBg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        int o = s(44), x = s(20), y = (Height - o) / 2;
        var box = new Rectangle(x, y, o, o);
        using (var path = ShopTheme.BoGoc(box, s(10))) using (var nen = new SolidBrush(t.Accent)) g.FillPath(nen, path);
        TextRenderer.DrawText(g, "B", ChuB, new Rectangle(box.X, box.Y - s(3), o, o), t.OnAccent, Co | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        using (var cam = new SolidBrush(t.Highlight)) g.FillRectangle(cam, box.X + s(12), box.Bottom - s(9), o - s(24), s(3));

        int tx = box.Right + s(12), cao = Ten.Height;
        int ty = y + (o - cao - Phu.Height) / 2;
        TextRenderer.DrawText(g, "Badminton", Ten, new Point(tx, ty), t.Accent, Co);
        // Vẽ từng chữ để giãn khoảng cách vì WinForms không có thuộc tính giãn chữ
        int cx = tx + s(1);
        foreach (var chu in "SHOP")
        {
            var c = chu.ToString();
            TextRenderer.DrawText(g, c, Phu, new Point(cx, ty + cao), t.Highlight, Co);
            cx += TextRenderer.MeasureText(g, c, Phu, Size.Empty, Co).Width + s(4);
        }
    }
}
