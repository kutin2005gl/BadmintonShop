using System.Drawing.Drawing2D;
using System.Drawing.Text;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: ham ve dung chung cho cac the va bieu do cua trang tong quan (mau lay tu ShopTheme)
internal static class Ve
{
    private const TextFormatFlags Chung = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    // TV1: tron hai mau theo ti le
    public static Color Tron(Color a, Color b, float veB) =>
        Color.FromArgb((int)(a.R + (b.R - a.R) * veB), (int)(a.G + (b.G - a.G) * veB), (int)(a.B + (b.B - a.B) * veB));

    // TV1: tao duong bao chu nhat bo goc
    public static GraphicsPath BoGoc(RectangleF r, float banKinh)
    {
        var p = new GraphicsPath(); float d = Math.Max(1, Math.Min(banKinh * 2, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }

    // TV1: to nen mot hinh bo goc, co the kem vien
    public static void Hop(Graphics g, RectangleF r, float banKinh, Color nen, Color? vien = null)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        using var path = BoGoc(r, banKinh); using var b = new SolidBrush(nen); g.FillPath(b, path);
        if (vien is { } mau) { using var pen = new Pen(mau); g.DrawPath(pen, path); }
    }

    // TV1: ve mot dong chu, cat bang dau ba cham khi thieu cho
    public static void Chu(Graphics g, string text, Font font, Rectangle r, Color color, TextFormatFlags canh = TextFormatFlags.Left) =>
        TextRenderer.DrawText(g, text, font, r, color, Chung | TextFormatFlags.EndEllipsis | canh);

    // TV1: do be rong mot dong chu
    public static int Rong(Graphics g, string text, Font font) => TextRenderer.MeasureText(g, text, font, Size.Empty, Chung).Width;

    // TV1: ve bieu tuong Segoe MDL2 can giua trong mot o
    public static void BieuTuong(Graphics g, string glyph, float co, Rectangle r, Color color) =>
        TextRenderer.DrawText(g, glyph, ShopTheme.IconFace(co), r, color, Chung | TextFormatFlags.HorizontalCenter);
}

// TV1: khung the nen sang, bo goc, vien manh; noi dung con nam ben trong phan dem
internal class TheKhung : Panel
{
    // TV1: khoi tao the voi nen cua trang o ngoai goc bo
    public TheKhung()
    {
        DoubleBuffered = true; ResizeRedraw = true; BackColor = ShopTheme.Surface;
    }

    // TV1: doi so do thiet ke (96 dpi) sang diem anh man hinh
    protected int S(int v) => LogicalToDeviceUnits(v);

    // TV1: ve nen bo goc va vien cua the
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(ShopTheme.Background); g.SmoothingMode = SmoothingMode.AntiAlias;
        Ve.Hop(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(12), ShopTheme.Surface, ShopTheme.Line);
    }
}

// TV1: thẻ số liệu theo bản thiết kế: ô biểu tượng tô màu, tên chỉ số, giá trị lớn, vạch ngăn, dòng ghi chú (có thể là liên kết)
internal sealed class TheSoLieu : TheKhung
{
    private readonly string glyph, ten;
    private readonly Color mauIcon, nenIcon;
    private string giaTri = "—", ghiChu = "";
    private Color mauGhiChu;
    private bool hoverLink;
    public bool NoiBat { get; set; }
    public Action? LienKet { get; set; }
    private Rectangle vungLink;

    public TheSoLieu(string glyph, string ten, Color mauIcon, Color nenIcon)
    {
        this.glyph = glyph; this.ten = ten; this.mauIcon = mauIcon; this.nenIcon = nenIcon; mauGhiChu = ShopTheme.Muted; AccessibleName = ten;
    }

    public void Gan(string giaTri, string ghiChu, Color mauGhiChu)
    {
        this.giaTri = giaTri; this.ghiChu = ghiChu; this.mauGhiChu = mauGhiChu;
        AccessibleDescription = $"{giaTri}. {ghiChu}"; Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool h = LienKet != null && vungLink.Contains(e.Location);
        if (h != hoverLink) { hoverLink = h; Cursor = h ? Cursors.Hand : Cursors.Default; Invalidate(); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { hoverLink = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { if (LienKet != null && vungLink.Contains(e.Location)) LienKet(); base.OnMouseClick(e); }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(ShopTheme.Background); g.SmoothingMode = SmoothingMode.AntiAlias;
        var vien = NoiBat ? Color.FromArgb(246, 196, 120) : ShopTheme.Line;
        Ve.Hop(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(12), ShopTheme.Surface, vien);
        if (NoiBat) { using var p = new Pen(vien, S(2)); using var path = Ve.BoGoc(new RectangleF(1, 1, Width - 3, Height - 3), S(12)); g.DrawPath(p, path); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        int o = S(44), trai = S(20), tren = S(20);
        var khungIcon = new Rectangle(trai, tren, o, o);
        Ve.Hop(g, khungIcon, S(10), nenIcon);
        Ve.BieuTuong(g, glyph, 15, khungIcon, mauIcon);
        int x = khungIcon.Right + S(14), w = Width - x - S(12);
        Ve.Chu(g, ten, ShopTheme.Face("Segoe UI", 10), new Rectangle(x, tren - S(2), w, S(22)), ShopTheme.Muted);
        Ve.Chu(g, giaTri, ShopTheme.Face("Segoe UI", giaTri.Length > 14 ? 14 : giaTri.Length > 10 ? 17 : 20, FontStyle.Bold), new Rectangle(x, tren + S(18), w, S(36)), ShopTheme.Ink);
        int yv = Height - S(44);
        using (var p = new Pen(ShopTheme.Line)) g.DrawLine(p, trai, yv, Width - trai, yv);
        var f = LienKet != null ? ShopTheme.Face("Segoe UI Semibold", 9.5f) : ShopTheme.Face("Segoe UI", 9.5f);
        var chu = LienKet != null ? ghiChu + "  →" : ghiChu;
        int rw = Math.Min(Width - 2 * trai, Ve.Rong(g, chu, f) + S(2));
        vungLink = new Rectangle(trai, yv + S(6), rw, S(30));
        var mau = LienKet != null ? ShopTheme.Current.Highlight : mauGhiChu;
        Ve.Chu(g, chu, hoverLink ? ShopTheme.Face("Segoe UI Semibold", 9.5f, FontStyle.Underline) : f, new Rectangle(trai, yv + S(6), Width - 2 * trai, S(30)), mau);
    }
}

// TV1: biểu đồ đường doanh thu theo ngày (vùng tô nhạt + điểm), rê chuột xem từng ngày; không có doanh thu thì hiện thẻ trống ở giữa
internal sealed class BieuDoDoanhThu : TheKhung
{
    private IReadOnlyList<DiemNgay> duLieu = [];
    private decimal tong, tongTruoc;
    private string tieuDe = "Doanh thu", thongBao = "Đang tải dữ liệu…", ky = "";
    private int dangChi = -1;
    private readonly List<float> xDiem = new();

    public void Gan(IReadOnlyList<DiemNgay> duLieu, decimal tong, decimal tongTruoc, bool coQuyen, string ky)
    {
        this.duLieu = coQuyen ? duLieu : []; this.tong = tong; this.tongTruoc = tongTruoc; this.ky = ky; dangChi = -1;
        tieuDe = $"Doanh thu {ky}";
        thongBao = coQuyen ? "" : "Doanh thu chỉ hiển thị cho tài khoản có quyền thống kê.";
        AccessibleName = coQuyen ? $"{tieuDe}: {tong:N0} đồng" : thongBao; Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int moi = -1; float best = float.MaxValue;
        for (int i = 0; i < xDiem.Count; i++) { float d = Math.Abs(xDiem[i] - e.X); if (d < best) { best = d; moi = i; } }
        if (xDiem.Count > 1 && best > (xDiem[1] - xDiem[0])) moi = -1;
        if (moi != dangChi) { dangChi = moi; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); dangChi = -1; Invalidate(); }

    private static decimal BuocTron(decimal max)
    {
        double tho = (double)Math.Max(max, 4) / 4, bac = Math.Pow(10, Math.Floor(Math.Log10(tho)));
        double he = tho / bac;
        return (decimal)(bac * (he <= 1 ? 1 : he <= 2 ? 2 : he <= 2.5 ? 2.5 : he <= 5 ? 5 : 10));
    }
    private static string RutGon(decimal v) =>
        v >= 1_000_000_000 ? $"{v / 1_000_000_000:0.##} tỷ" : v >= 1_000_000 ? $"{v / 1_000_000:0.##}tr" : v >= 1000 ? $"{v / 1000:0.##}k" : $"{v:0}";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var t = ShopTheme.Current; g.SmoothingMode = SmoothingMode.AntiAlias;
        int pad = S(22);
        Ve.Chu(g, tieuDe, ShopTheme.Face("Segoe UI", 12.5f, FontStyle.Bold), new Rectangle(pad, S(18), Width - 2 * pad, S(28)), t.Ink);
        xDiem.Clear();
        if (thongBao != "")
        {
            Ve.Chu(g, thongBao, Font, new Rectangle(pad, S(60), Width - 2 * pad, Height - S(60)), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);
            return;
        }
        string soSanh = tongTruoc == 0 ? "kỳ trước chưa có doanh thu"
            : $"{(tong >= tongTruoc ? "tăng " : "giảm ")}{Math.Abs(tong - tongTruoc) / tongTruoc * 100:0.#}% so với kỳ trước";
        Ve.Chu(g, $"Tổng: {tong:N0} đ · {soSanh}", ShopTheme.Face("Segoe UI", 10), new Rectangle(pad, S(46), Width - 2 * pad, S(22)), ShopTheme.Muted);
        if (duLieu.Count == 0) return;

        var truc = ShopTheme.Face("Segoe UI", 9);
        decimal max = duLieu.Max(x => x.DoanhThu);
        bool rong = max <= 0;
        float traiVe = rong ? pad + S(36) : S(64), phaiVe = Width - pad - S(14), trenVe = S(92), duoiVe = Height - S(40);
        if (duoiVe - trenVe < S(40) || phaiVe - traiVe < S(60)) return;
        decimal buoc = BuocTron(max), tran = rong ? 1 : buoc * Math.Max(1, Math.Ceiling(max / buoc));
        using (var ke = new Pen(Ve.Tron(ShopTheme.Surface, ShopTheme.Line, 0.85f)))
            for (int k = 0; k <= 4; k++)
            {
                float y = duoiVe - k * (duoiVe - trenVe) / 4;
                if (k > 0) g.DrawLine(ke, traiVe, y, phaiVe, y);
                if (!rong) Ve.Chu(g, RutGon(tran * k / 4), truc, new Rectangle(0, (int)y - S(10), (int)traiVe - S(10), S(20)), ShopTheme.Muted, TextFormatFlags.Right);
            }
        int n = duLieu.Count;
        float buocX = n == 1 ? 0 : (phaiVe - traiVe - S(40)) / (n - 1);
        var diem = new PointF[n];
        for (int i = 0; i < n; i++)
        {
            float x = traiVe + S(20) + buocX * i, y = duoiVe - (float)(duLieu[i].DoanhThu / tran) * (duoiVe - trenVe);
            diem[i] = new PointF(x, y); xDiem.Add(x);
        }
        if (n > 1 && !rong)
        {
            using var vung = new LinearGradientBrush(new PointF(0, trenVe), new PointF(0, duoiVe), Color.FromArgb(60, t.Accent), Color.FromArgb(0, t.Accent));
            g.FillPolygon(vung, [new PointF(diem[0].X, duoiVe), .. diem, new PointF(diem[^1].X, duoiVe)]);
        }
        using (var but = new Pen(rong ? Color.FromArgb(120, 140, 170) : t.Accent, S(2)) { LineJoin = LineJoin.Round }) if (n > 1) g.DrawLines(but, diem);
        int cach = Math.Max(1, (int)Math.Ceiling(S(52) / Math.Max(1f, buocX)));
        bool veDiem = buocX >= S(10);
        for (int i = 0; i < n; i++)
        {
            if (veDiem || i == dangChi)
            {
                float r = i == dangChi ? S(6) : S(4);
                using (var b = new SolidBrush(ShopTheme.Surface)) g.FillEllipse(b, diem[i].X - r, diem[i].Y - r, 2 * r, 2 * r);
                using (var p = new Pen(t.Accent, S(2))) g.DrawEllipse(p, diem[i].X - r, diem[i].Y - r, 2 * r, 2 * r);
            }
            if ((n - 1 - i) % cach == 0)
                Ve.Chu(g, duLieu[i].Ngay.ToString("dd/MM"), truc, new Rectangle((int)diem[i].X - S(30), (int)duoiVe + S(10), S(60), S(20)), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);
        }
        if (rong)
        {
            // thẻ trống giữa biểu đồ như bản thiết kế
            var f1 = ShopTheme.Face("Segoe UI Semibold", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
            string d1 = $"Chưa có doanh thu trong {ky.Replace("gần nhất", "qua")}", d2 = "Đơn hoàn thành sẽ được ghi nhận vào biểu đồ";
            int bw = Math.Min((int)(phaiVe - traiVe), Math.Max(Ve.Rong(g, d1, f1), Ve.Rong(g, d2, f2)) + S(60)), bh = S(124);
            var box = new Rectangle((int)((traiVe + phaiVe) / 2 - bw / 2f), (int)((trenVe + duoiVe) / 2 - bh / 2f), bw, bh);
            Ve.Hop(g, box, S(10), ShopTheme.Surface, ShopTheme.Line);
            int o = S(40); var ic = new Rectangle(box.X + (bw - o) / 2, box.Y + S(14), o, o);
            using (var b = new SolidBrush(t.AccentSoft)) g.FillEllipse(b, ic);
            Ve.BieuTuong(g, "\uE9D2", 12, ic, t.Accent);
            Ve.Chu(g, d1, f1, new Rectangle(box.X, ic.Bottom + S(8), bw, S(24)), t.Ink, TextFormatFlags.HorizontalCenter);
            Ve.Chu(g, d2, f2, new Rectangle(box.X, ic.Bottom + S(32), bw, S(20)), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);
            return;
        }
        if (dangChi < 0 || dangChi >= n) return;
        string ngay = duLieu[dangChi].Ngay.ToString("dd/MM/yyyy"), tien = $"{duLieu[dangChi].DoanhThu:N0} đ";
        var fd = ShopTheme.Face("Segoe UI Semibold", 10);
        int rongChu = Math.Max(Ve.Rong(g, tien, fd), Ve.Rong(g, ngay, truc)) + S(24), caoHop = S(48);
        float hx = Math.Clamp(diem[dangChi].X - rongChu / 2f, S(4), Width - rongChu - S(4)), hy = Math.Max(S(4), diem[dangChi].Y - caoHop - S(12));
        var hop = new Rectangle((int)hx, (int)hy, rongChu, caoHop);
        Ve.Hop(g, hop, S(8), Color.FromArgb(15, 23, 42));
        Ve.Chu(g, ngay, truc, new Rectangle(hop.X + S(12), hop.Y + S(5), rongChu - S(24), S(19)), Color.FromArgb(203, 213, 225));
        Ve.Chu(g, tien, fd, new Rectangle(hop.X + S(12), hop.Y + S(24), rongChu - S(24), S(20)), Color.White);
    }
}

// TV1: màu riêng của trang tổng quan (theo bản thiết kế)
internal static class MauTongQuan
{
    public static readonly Color Tang = Color.FromArgb(21, 128, 61);
    public static readonly Color ChoXacNhan = Color.FromArgb(245, 158, 11);
    public static readonly Color DangXuLy = Color.FromArgb(59, 130, 246);
    public static readonly Color HoanThanh = Color.FromArgb(34, 197, 94);
    public static readonly Color DaHuy = Color.FromArgb(239, 68, 68);
}

// TV1: biểu đồ vành khuyên số đơn theo trạng thái; chú giải 2×2 bên dưới như bản thiết kế
internal sealed class BieuDoTrangThai : TheKhung
{
    private (string Ten, int So, Color Mau)[] phan = [];
    private string ghiChu = "";

    public void Gan(IReadOnlyDictionary<string, int> soDon, string ky)
    {
        phan =
        [
            ("Chờ xác nhận", soDon.GetValueOrDefault("Chờ xác nhận"), MauTongQuan.ChoXacNhan),
            ("Đang xử lý", soDon.GetValueOrDefault("Đã xác nhận") + soDon.GetValueOrDefault("Đang giao"), MauTongQuan.DangXuLy),
            ("Hoàn thành", soDon.GetValueOrDefault("Hoàn thành"), MauTongQuan.HoanThanh),
            ("Đã hủy", soDon.GetValueOrDefault("Đã hủy"), MauTongQuan.DaHuy),
        ];
        ghiChu = $"Đơn lập trong {ky.Replace(" gần nhất", "")}";
        AccessibleName = "Trạng thái đơn hàng: " + string.Join(", ", phan.Select(p => $"{p.Ten} {p.So}")); Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        int pad = S(22);
        Ve.Chu(g, "Trạng thái đơn hàng", ShopTheme.Face("Segoe UI", 12.5f, FontStyle.Bold), new Rectangle(pad, S(18), Width - 2 * pad, S(28)), ShopTheme.Ink);
        Ve.Chu(g, ghiChu, ShopTheme.Face("Segoe UI", 10), new Rectangle(pad, S(46), Width - 2 * pad, S(22)), ShopTheme.Muted);
        if (phan.Length == 0) return;
        int tong = phan.Sum(p => p.So);
        int dongCg = S(30), caoCg = dongCg * 2 + S(10), tren = S(80), duoi = Height - caoCg - S(16);
        int dk = Math.Max(S(80), Math.Min(Width - 2 * pad, duoi - tren));
        var vong = new RectangleF((Width - dk) / 2f, tren, dk, dk);
        float day = Math.Max(S(10), dk * 0.15f);
        var tam = RectangleF.Inflate(vong, -day / 2, -day / 2);
        using (var nen = new Pen(Color.FromArgb(241, 245, 249), day)) g.DrawEllipse(nen, tam);
        float goc = -90;
        foreach (var p in phan.Where(p => p.So > 0))
        {
            float quet = 360f * p.So / tong;
            using var but = new Pen(p.Mau, day); g.DrawArc(but, tam, goc, Math.Max(0.5f, quet - (phan.Count(x => x.So > 0) > 1 ? 1.5f : 0)));
            goc += quet;
        }
        var o = Rectangle.Round(vong);
        bool nho = dk < S(140);
        int caoSo = S(nho ? 28 : 38), caoChu = S(20), dinh = o.Y + (o.Height - caoSo - caoChu) / 2;
        Ve.Chu(g, tong.ToString("N0"), ShopTheme.Face("Segoe UI", nho ? 16 : 22, FontStyle.Bold), new Rectangle(o.X, dinh, o.Width, caoSo), ShopTheme.Ink, TextFormatFlags.HorizontalCenter);
        Ve.Chu(g, "đơn", ShopTheme.Face("Segoe UI", 10), new Rectangle(o.X, dinh + caoSo, o.Width, caoChu), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);

        int ly = Height - caoCg - S(10), cotW = (Width - 2 * pad - S(20)) / 2;
        var chu = ShopTheme.Face("Segoe UI", 10); var dam = ShopTheme.Face("Segoe UI Semibold", 10);
        for (int i = 0; i < phan.Length; i++)
        {
            var p = phan[i]; int cx = pad + (i % 2) * (cotW + S(20)), cy = ly + (i / 2) * (dongCg + S(4));
            using (var cham = new SolidBrush(p.Mau)) g.FillEllipse(cham, cx, cy + dongCg / 2 - S(5), S(10), S(10));
            Ve.Chu(g, p.Ten, chu, new Rectangle(cx + S(18), cy, cotW - S(18) - S(30), dongCg), ShopTheme.Ink);
            Ve.Chu(g, p.So.ToString("N0"), dam, new Rectangle(cx + cotW - S(30), cy, S(30), dongCg), ShopTheme.Ink, TextFormatFlags.Right);
        }
    }
}
