using System.Data;
using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: các khối tự vẽ của panel chi tiết đơn hàng theo bản thiết kế Figma
internal static class DinhDang
{
    public static string Tien(decimal v) => v.ToString("#,##0", ShopTheme.Vietnamese) + " đ";
    public static string Tien(object? v) => v is null or DBNull ? "0 đ" : Tien(Convert.ToDecimal(v));
}

// TV1: huy hiệu trạng thái dạng viên có chấm màu (cùng bảng màu với cột Trạng thái của lưới)
internal sealed class HuyHieu : Control
{
    private bool nho;
    // TV1: huy hiệu cỡ nhỏ cho panel chi tiết gọn (chữ 8.5pt); mặc định giữ cỡ cũ cho các màn khác
    public bool Nho { get => nho; set { nho = value; Font = ShopTheme.Face("Segoe UI Semibold", value ? 8.5f : 9.5f); Size = GetPreferredSize(Size.Empty); Invalidate(); } }
    public HuyHieu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Font = ShopTheme.Face("Segoe UI Semibold", 9.5f); BackColor = ShopTheme.Surface;
    }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Size = GetPreferredSize(Size.Empty); Invalidate(); }
    // DSK-07: tính lại kích thước khi đã biết DPI thật (lúc gán Text control chưa có handle nên đo theo 96 DPI, chữ bị cụt ở 125%)
    // TV1: đo lại huy hiệu khi control có handle hoặc đổi DPI
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Size = GetPreferredSize(Size.Empty); }
    // TV1: đo lại huy hiệu sau khi DPI đổi
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Size = GetPreferredSize(Size.Empty); }
    public override Size GetPreferredSize(Size proposed)
    {
        var sz = TextRenderer.MeasureText(Text.Length == 0 ? " " : Text, Font, Size.Empty, TextFormatFlags.NoPadding);
        return new Size(sz.Width + LogicalToDeviceUnits(30), sz.Height + LogicalToDeviceUnits(10));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (Text.Length == 0) return;
        var (chu, nen) = ShopTheme.MauTrangThai(Text) ?? (ShopTheme.Current.Muted, ShopTheme.Current.SurfaceAlt);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = ShopTheme.BoGoc(r, Height / 2)) using (var b = new SolidBrush(nen)) g.FillPath(b, p);
        int d = LogicalToDeviceUnits(6);
        using (var b = new SolidBrush(chu)) g.FillEllipse(b, LogicalToDeviceUnits(11), (Height - d) / 2, d, d);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(LogicalToDeviceUnits(22), 0, Width - LogicalToDeviceUnits(26), Height), chu,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

// TV1: thanh tiến trình 4 bước của đơn online: Chờ xác nhận → Đã xác nhận → Đang giao → Hoàn thành
internal sealed class BuocDon : Control
{
    private static readonly string[] Buoc = { "Chờ xác nhận", "Đã xác nhận", "Đang giao", "Hoàn thành" };
    private string trangThai = "";
    public string TrangThai { get => trangThai; set { trangThai = value; Invalidate(); } }
    public BuocDon()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = LogicalToDeviceUnits(58); BackColor = ShopTheme.Surface;
    }
    // TV1: vẽ thanh 4 bước gọn; đơn đã hủy chỉ vẽ nhãn "Đã hủy" màu đỏ thay cho thanh bước
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        bool huy = trangThai == "Đã hủy";
        int cur = Array.IndexOf(Buoc, trangThai);
        var cam = t.Highlight; var xam = Color.FromArgb(203, 213, 225);
        var f = ShopTheme.Face("Segoe UI", 8f); var fb = ShopTheme.Face("Segoe UI Semibold", 8f);
        if (huy)
        {
            var msg = "Đã hủy"; var sz = TextRenderer.MeasureText(msg, fb);
            var br = new Rectangle((Width - sz.Width - s(24)) / 2, (Height - sz.Height - s(10)) / 2, sz.Width + s(24), sz.Height + s(10));
            using (var p = ShopTheme.BoGoc(br, br.Height / 2)) using (var b = new SolidBrush(t.DangerBg)) g.FillPath(b, p);
            TextRenderer.DrawText(g, msg, fb, br, t.Danger, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return;
        }
        // chừa lề bằng nửa nhãn dài nhất để nhãn bước đầu/cuối không bị cắt
        int n = Buoc.Length, r = s(8), y = s(11), lề = Math.Max(TextRenderer.MeasureText(g, Buoc[0], fb, Size.Empty, TextFormatFlags.NoPadding).Width, TextRenderer.MeasureText(g, Buoc[^1], fb, Size.Empty, TextFormatFlags.NoPadding).Width) / 2 + s(2);
        float step = (Width - 2f * lề) / (n - 1);
        // khung hẹp: nhãn hai bước kề nhau không đủ chỗ trên một dòng thì xuống dòng thay vì đè lên nhau
        var rong = Buoc.Select(b => TextRenderer.MeasureText(g, b, fb, Size.Empty, TextFormatFlags.NoPadding).Width).ToArray();
        bool xuongDong = Enumerable.Range(0, n - 1).Any(i => (rong[i] + rong[i + 1]) / 2 + s(6) > step);
        for (int i = 0; i < n - 1; i++)
        {
            using var p = new Pen(!huy && i < cur ? t.Accent : xam, s(2));
            g.DrawLine(p, lề + i * step + r, y, lề + (i + 1) * step - r, y);
        }
        for (int i = 0; i < n; i++)
        {
            float cx = lề + i * step; var c = new RectangleF(cx - r, y - r, 2 * r, 2 * r);
            if (!huy && i < cur)
            {
                using (var b = new SolidBrush(t.Accent)) g.FillEllipse(b, c);
                TextRenderer.DrawText(g, "", ShopTheme.IconFace(6.5f), Rectangle.Round(c), t.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else if (!huy && i == cur)
            {
                using (var b = new SolidBrush(t.Surface)) g.FillEllipse(b, c);
                using (var p = new Pen(cam, s(2))) g.DrawEllipse(p, RectangleF.Inflate(c, -s(1), -s(1)));
                float d = s(6); using (var b = new SolidBrush(cam)) g.FillEllipse(b, cx - d / 2, y - d / 2, d, d);
            }
            else
            {
                using (var b = new SolidBrush(t.Surface)) g.FillEllipse(b, c);
                using (var p = new Pen(xam, s(2))) g.DrawEllipse(p, RectangleF.Inflate(c, -s(1), -s(1)));
            }
            var ink = !huy && i == cur ? cam : !huy && i < cur ? t.Ink : t.Muted;
            var rect = new Rectangle((int)(cx - step / 2), y + r + s(5), (int)step, xuongDong ? s(30) : s(18));
            TextRenderer.DrawText(g, Buoc[i], !huy && i == cur ? fb : f, rect, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | (xuongDong ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine));
        }
    }
}

// TV1: một dòng sản phẩm gọn trong đơn: ô ảnh nhỏ, tên (cắt "…"), "SL: n", thành tiền căn phải. Name/Tag giữ nguyên cho bộ kiểm tra.
internal sealed class TheSP : Panel
{
    public bool CoVachDuoi { get; set; } = true;
    public TheSP(DataRow row)
    {
        Name = "TheSanPham"; Tag = row;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface; Height = LogicalToDeviceUnits(46); Margin = Padding.Empty;
        AccessibleName = Convert.ToString(row["TenSP"]);
    }
    // TV1: vẽ một dòng sản phẩm gọn
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(BackColor);
        int s(int v) => LogicalToDeviceUnits(v);
        var row = (DataRow)Tag!;
        int ma = Convert.ToInt32(row["MaSP"]), o = s(30);
        VeChung.AnhGiuCho(g, new Rectangle(0, (Height - o) / 2, o, o), ma, s(6));
        var tien = DinhDang.Tien(row["ThanhTien"]);
        var fT = ShopTheme.Face("Segoe UI Semibold", 9.5f); var f1 = ShopTheme.Face("Segoe UI", 9.5f); var f2 = ShopTheme.Face("Segoe UI", 9f);
        int tw = TextRenderer.MeasureText(g, tien, fT, Size.Empty, TextFormatFlags.NoPadding).Width;
        var sl = $"SL: {row["SoLuong"]}";
        int sw = Math.Max(TextRenderer.MeasureText(g, sl, f2, Size.Empty, TextFormatFlags.NoPadding).Width, s(34));
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        int x = o + s(10), xTien = Width - tw, xSl = xTien - s(10) - sw, w = Math.Max(s(40), xSl - s(8) - x);
        TextRenderer.DrawText(g, Convert.ToString(row["TenSP"]), f1, new Rectangle(x, 0, w, Height), t.Ink, flags);
        TextRenderer.DrawText(g, sl, f2, new Rectangle(xSl, 0, sw, Height), t.Muted, flags | TextFormatFlags.Right);
        TextRenderer.DrawText(g, tien, fT, new Rectangle(xTien, 0, tw, Height), t.Ink, flags | TextFormatFlags.Right);
        if (CoVachDuoi) { using var p = new Pen(t.Line); g.DrawLine(p, x, Height - 1, Width, Height - 1); }
    }
}

// TV1: khối tổng tiền bo góc nền xám nhạt: Tạm tính, Giảm giá / voucher, Tổng thanh toán
internal sealed class KhoiTien : Control
{
    private string tamTinhNhan = "Tạm tính", tamTinh = "", giam = "", tong = "";
    private bool coGiam;
    public KhoiTien()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface; Height = LogicalToDeviceUnits(100);
    }
    public void Dat(int soMon, decimal tamTinhTien, decimal giamTien, decimal tongTien)
    {
        tamTinhNhan = "Tạm tính"; tamTinh = DinhDang.Tien(tamTinhTien);
        coGiam = giamTien > 0; giam = coGiam ? "−" + DinhDang.Tien(giamTien) : "0 đ"; tong = DinhDang.Tien(tongTien);
        AccessibleName = $"{tamTinhNhan} {tamTinh}; giảm {giam}; tổng thanh toán {tong}"; Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = ShopTheme.BoGoc(r, s(10))) using (var b = new SolidBrush(t.SurfaceAlt)) g.FillPath(b, p);
        var f = ShopTheme.Face("Segoe UI", 9.5f);
        int pad = s(14), w = Width - pad * 2, y = s(10), lh = f.Height + s(4);
        void Dong(string a, string b, Color mb) { TextRenderer.DrawText(g, a, f, new Rectangle(pad, y, w, lh), t.Muted, TextFormatFlags.NoPadding); TextRenderer.DrawText(g, b, f, new Rectangle(pad, y, w, lh), mb, TextFormatFlags.NoPadding | TextFormatFlags.Right); y += lh; }
        Dong(tamTinhNhan, tamTinh, t.Ink);
        Dong("Giảm giá / voucher", giam, coGiam ? Color.FromArgb(21, 128, 61) : t.Ink);
        y += s(2); using (var p = new Pen(t.Line)) g.DrawLine(p, pad, y, Width - pad, y);
        var fl = ShopTheme.Face("Segoe UI Semibold", 10f); var ft = ShopTheme.Face("Segoe UI", 14f, FontStyle.Bold);
        var rest = new Rectangle(pad, y + s(2), w, Math.Max(ft.Height, Height - y - s(8)));
        TextRenderer.DrawText(g, "Tổng thanh toán", fl, rest, t.Ink, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, tong, ft, rest, t.Accent, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }
}

// TV1: khối khách hàng: chữ viết tắt, họ tên, SĐT · email, địa chỉ có biểu tượng ghim
internal sealed class KhoiKhach : Control
{
    private string ten = "", lienHe = "", diaChi = "";
    public KhoiKhach()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface; Height = LogicalToDeviceUnits(84);
    }
    public void Dat(string ten, string lienHe, string diaChi) { this.ten = ten; this.lienHe = lienHe; this.diaChi = diaChi; AccessibleName = $"Khách hàng {ten}, {lienHe}, {diaChi}"; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(BackColor);
        int s(int v) => LogicalToDeviceUnits(v);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        int y = s(10); int o = s(34);
        VeChung.AnhDaiDien(g, new Rectangle(0, y, o, o), ten);
        var f1 = ShopTheme.Face("Segoe UI Semibold", 10f); var f2 = ShopTheme.Face("Segoe UI", 9f);
        int x = o + s(10), w = Width - x;
        TextRenderer.DrawText(g, ten, f1, new Rectangle(x, y + s(1), w, LuoiTrang.CaoChu(g, f1)), t.Ink, flags);
        TextRenderer.DrawText(g, lienHe, f2, new Rectangle(x, y + LuoiTrang.CaoChu(g, f1) + s(1), w, LuoiTrang.CaoChu(g, f2)), t.Muted, flags);
        y += o + s(8);
        TextRenderer.DrawText(g, "", ShopTheme.IconFace(9.5f), new Rectangle(s(2), y, s(20), LuoiTrang.CaoChu(g, f2) + s(4)), t.Muted, flags | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, diaChi, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(s(26), y, Width - s(26), LuoiTrang.CaoChu(g, f2) + s(4)), t.Ink, flags | TextFormatFlags.VerticalCenter);
    }
}
