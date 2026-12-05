using System.Drawing.Drawing2D;
using BadmintonShop.Core.Models;

namespace BadmintonShop.Desktop;

// TV1: thẻ sản phẩm ở màn Bán tại quầy theo bản thiết kế: ảnh (hoặc ô giữ chỗ) có nhãn giảm %, danh mục, tên, giá, tồn, nút "+".
// Bấm vào thẻ = thêm 1 vào giỏ. Tag = MaSP để bộ kiểm tra tìm đúng thẻ.
internal sealed class ThePOS : Control
{
    public SanPham SanPham { get; }
    public string DanhMuc { get; }
    public decimal PhanTramGiam { get; }
    public Image? Anh { get; set; }
    private int trongGio;
    public int TrongGio { get => trongGio; set { if (trongGio == value) return; trongGio = value; Invalidate(); } }
    private bool hover;

    public ThePOS(SanPham sp, string danhMuc, decimal giam)
    {
        SanPham = sp; DanhMuc = danhMuc; PhanTramGiam = giam; Tag = sp.MaSP;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        BackColor = ShopTheme.Background; Cursor = sp.SoLuongTon > 0 ? Cursors.Hand : Cursors.No; TabStop = true;
        Text = AccessibleName = sp.TenSP; AccessibleRole = AccessibleRole.PushButton;
        AccessibleDescription = $"{DinhDang.Tien(sp.DonGiaBan)}, tồn {sp.SoLuongTon}. Bấm để thêm vào giỏ.";
        Size = new Size(LogicalToDeviceUnits(190), LogicalToDeviceUnits(268));
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Enter or Keys.Space || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { if (Parent is ScrollableControl sc) sc.AutoScrollPosition = new Point(0, -sc.AutoScrollPosition.Y - e.Delta); base.OnMouseWheel(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Bg); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = ShopTheme.BoGoc(r, s(12))) using (var b = new SolidBrush(t.Surface)) g.FillPath(b, p);
        using (var p = ShopTheme.BoGoc(r, s(12))) using (var pen = new Pen(hover || Focused ? Color.FromArgb(160, 180, 210) : t.Line)) g.DrawPath(pen, p);

        int pad = s(10); var anh = new Rectangle(pad, pad, Width - 2 * pad, (int)((Width - 2 * pad) * 0.72));
        if (Anh != null)
        {
            using var p = ShopTheme.BoGoc(anh, s(8)); var old = g.Clip; g.SetClip(p);
            float k = Math.Max((float)anh.Width / Anh.Width, (float)anh.Height / Anh.Height);
            int w = (int)(Anh.Width * k), h = (int)(Anh.Height * k);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Anh, anh.X + (anh.Width - w) / 2, anh.Y + (anh.Height - h) / 2, w, h); g.Clip = old;
        }
        else VeChung.AnhGiuCho(g, anh, SanPham.MaSP, s(8));
        if (PhanTramGiam > 0)
        {
            var txt = $"-{PhanTramGiam:0.##}%"; var f = ShopTheme.Face("Segoe UI Semibold", 9f);
            var sz = TextRenderer.MeasureText(txt, f); var br = new Rectangle(anh.X + s(8), anh.Y + s(8), sz.Width + s(6), sz.Height + s(2));
            using (var p = ShopTheme.BoGoc(br, s(6))) using (var b = new SolidBrush(Color.FromArgb(220, 70, 40))) g.FillPath(b, p);
            TextRenderer.DrawText(g, txt, f, br, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        int y = anh.Bottom + s(10), w2 = Width - 2 * pad;
        var f1 = ShopTheme.Face("Segoe UI", 9f); var f2 = ShopTheme.Face("Segoe UI Semibold", 10.5f);
        TextRenderer.DrawText(g, DanhMuc, f1, new Rectangle(pad, y, w2, LuoiTrang.CaoChu(g, f1)), t.Muted, flags | TextFormatFlags.SingleLine); y += LuoiTrang.CaoChu(g, f1) + s(2);
        TextRenderer.DrawText(g, SanPham.TenSP, f2, new Rectangle(pad, y, w2, LuoiTrang.CaoChu(g, f2) * 2), t.Ink, flags | TextFormatFlags.WordBreak);
        // dòng giá + tồn ở đáy thẻ, nút "+" bên phải
        int o = s(36); var nut = new Rectangle(Width - pad - o, Height - pad - o, o, o);
        bool het = SanPham.SoLuongTon <= 0;
        using (var p = ShopTheme.BoGoc(nut, s(8))) using (var b = new SolidBrush(het ? t.SurfaceAlt : trongGio > 0 ? t.Accent : t.AccentSoft)) g.FillPath(b, p);
        TextRenderer.DrawText(g, "", ShopTheme.IconFace(11f), nut, het ? t.Muted : trongGio > 0 ? t.OnAccent : t.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        var fg = ShopTheme.Face("Segoe UI", 12f, FontStyle.Bold); var ft = ShopTheme.Face("Segoe UI", 9f);
        int yt = Height - pad - LuoiTrang.CaoChu(g, ft), yg = yt - LuoiTrang.CaoChu(g, fg);
        TextRenderer.DrawText(g, DinhDang.Tien(SanPham.DonGiaBan), fg, new Rectangle(pad, yg, nut.X - pad - s(4), LuoiTrang.CaoChu(g, fg)), t.Accent, flags | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, het ? "Hết hàng" : trongGio > 0 ? $"Tồn: {SanPham.SoLuongTon} · trong giỏ {trongGio}" : $"Tồn: {SanPham.SoLuongTon}", ft,
            new Rectangle(pad, yt, nut.X - pad - s(4), LuoiTrang.CaoChu(g, ft)), het ? t.Danger : t.Muted, flags | TextFormatFlags.SingleLine);
        if (het) { using var b = new SolidBrush(Color.FromArgb(110, t.Surface)); using var p = ShopTheme.BoGoc(r, s(12)); g.FillPath(b, p); }
    }
}

// TV1: vẽ một dòng giỏ hàng trong lưới: ô ảnh, tên, đơn giá, nhãn giảm, bộ tăng/giảm số lượng, thành tiền
internal static class VeGioPOS
{
    public static int Cao(Control c) => c.LogicalToDeviceUnits(92);

    // Vùng nút trừ / cộng trong ô (để bắt cú bấm)
    public static (Rectangle Tru, Rectangle Cong) VungNut(Control c, Rectangle cell)
    {
        int s(int v) => c.LogicalToDeviceUnits(v);
        int h = s(32), w = s(34), right = cell.Right - s(4), y = cell.Y + s(14);
        var cong = new Rectangle(right - w, y, w, h); var tru = new Rectangle(cong.X - s(40) - w, y, w, h);
        return (tru, cong);
    }

    public static void Ve(Control c, Graphics g, Rectangle cell, DongPOS d)
    {
        var t = ShopTheme.Current; int s(int v) => c.LogicalToDeviceUnits(v);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int o = s(48), x = cell.X + s(4);
        VeChung.AnhGiuCho(g, new Rectangle(x, cell.Y + s(14), o, o), d.MaSP, s(8));
        var (tru, cong) = VungNut(c, cell);
        var khung = Rectangle.FromLTRB(tru.X, tru.Y, cong.Right, cong.Bottom);
        using (var p = ShopTheme.BoGoc(khung, s(8))) using (var b = new SolidBrush(t.Surface)) g.FillPath(b, p);
        using (var p = ShopTheme.BoGoc(khung, s(8))) using (var pen = new Pen(t.Line)) g.DrawPath(pen, p);
        var cf = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g, "", ShopTheme.IconFace(9f), tru, t.Ink, cf);
        TextRenderer.DrawText(g, "", ShopTheme.IconFace(9f), cong, t.Ink, cf);
        TextRenderer.DrawText(g, d.SoLuong.ToString(), ShopTheme.Face("Segoe UI Semibold", 10.5f), Rectangle.FromLTRB(tru.Right, tru.Y, cong.X, tru.Bottom), t.Ink, cf);

        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        int tx = x + o + s(12), tw = tru.X - tx - s(8);
        var f1 = ShopTheme.Face("Segoe UI Semibold", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
        int y = cell.Y + s(12);
        TextRenderer.DrawText(g, d.TenSP, f1, new Rectangle(tx, y, tw, LuoiTrang.CaoChu(g, f1)), t.Ink, flags); y += LuoiTrang.CaoChu(g, f1) + s(2);
        TextRenderer.DrawText(g, DinhDang.Tien(d.DonGia), f2, new Rectangle(tx, y, tw, LuoiTrang.CaoChu(g, f2)), t.Muted, flags); y += LuoiTrang.CaoChu(g, f2) + s(4);
        if (d.GiamGia > 0)
        {
            var nhan = $"Giảm {d.GiamGia:0.##}%"; var fs = ShopTheme.Face("Segoe UI Semibold", 8.5f);
            var sz = TextRenderer.MeasureText(nhan, fs); var br = new Rectangle(tx, y, sz.Width + s(20), sz.Height + s(2));
            using (var p = ShopTheme.BoGoc(br, br.Height / 2)) using (var b = new SolidBrush(t.DangerBg)) g.FillPath(b, p);
            using (var b = new SolidBrush(t.Danger)) g.FillEllipse(b, br.X + s(7), br.Y + br.Height / 2 - s(2), s(5), s(5));
            TextRenderer.DrawText(g, nhan, fs, new Rectangle(br.X + s(15), br.Y, br.Width - s(15), br.Height), t.Danger, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        var tien = DinhDang.Tien(d.ThanhTien > 0 ? d.ThanhTien : d.SoLuong * d.DonGia);
        var ft = ShopTheme.Face("Segoe UI", 11f, FontStyle.Bold);
        TextRenderer.DrawText(g, tien, ft, new Rectangle(cell.X, cong.Bottom + s(8), cell.Width - s(4), LuoiTrang.CaoChu(g, ft)), t.Ink, TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        using (var pen = new Pen(t.Line)) g.DrawLine(pen, cell.X, cell.Bottom - 1, cell.Right, cell.Bottom - 1);
    }
}
