using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: biểu đồ cột doanh thu Q1–Q4 của một sản phẩm: lưới ngang nhạt, cột bo góc trên đậm dần theo giá trị, nhãn số trên đầu cột
internal sealed class BieuDoQuySanPham : Control
{
    private decimal[] quy = new decimal[4];
    private string thongBaoTrong = "Chưa có doanh thu";

    // TV1: cấu hình vẽ tự chủ, nền theo màu giao diện
    public BieuDoQuySanPham()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface; TabStop = false;
        AccessibleRole = AccessibleRole.Chart;
    }

    // TV1: doanh thu bốn quý (thiếu thì coi là 0)
    public decimal[] DuLieu
    {
        get => quy;
        set
        {
            quy = Enumerable.Range(0, 4).Select(i => value != null && i < value.Length ? value[i] : 0m).ToArray();
            AccessibleName = "Doanh thu theo quý: " + string.Join("; ", quy.Select((v, i) => $"Q{i + 1} {v:N0} đồng"));
            Invalidate();
        }
    }

    // TV1: dòng chữ hiện giữa biểu đồ khi cả bốn quý đều không có doanh thu
    public string ThongBaoTrong { get => thongBaoTrong; set { thongBaoTrong = value; Invalidate(); } }

    // TV1: số rút gọn có khoảng trắng trước đơn vị ("8,2 tr") cho trục và nhãn cột
    private static string Nhan(decimal v) => MauThongKe.RutGon(v).Replace("tr", " tr", StringComparison.Ordinal);

    // TV1: đường bao cột chỉ bo hai góc trên
    private static GraphicsPath BoGocTren(RectangleF r, float banKinh)
    {
        var p = new GraphicsPath();
        float d = Math.Min(banKinh * 2, Math.Min(r.Width, r.Height * 2));
        if (d < 1f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddLine(r.Right, r.Y + d / 2, r.Right, r.Bottom);
        p.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        p.CloseFigure();
        return p;
    }

    // TV1: vẽ lưới, trục, bốn cột Q1–Q4 và thông báo trống nếu chưa có doanh thu
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var t = ShopTheme.Current;
        g.Clear(Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var fNho = ShopTheme.Face("Segoe UI", 9f); var fSo = ShopTheme.Face("Segoe UI Semibold", 9.5f);
        decimal max = quy.Max();
        bool trong = max <= 0;
        decimal buoc = 1; int soBac = 1;
        if (!trong)
        {
            double tho = (double)max / 4, bac = Math.Pow(10, Math.Floor(Math.Log10(tho))), he = tho / bac;
            buoc = (decimal)(bac * (he <= 1 ? 1 : he <= 2 ? 2 : he <= 2.5 ? 2.5 : he <= 5 ? 5 : 10));
            soBac = Math.Clamp((int)Math.Ceiling(max / buoc), 1, 4);
        }
        decimal tran = buoc * soBac;
        float tren = s(32), duoi = Height - s(34), phai = Width - s(16);
        int wTruc = trong ? Ve.Rong(g, "0", fNho) : Enumerable.Range(0, soBac + 1).Max(k => Ve.Rong(g, Nhan(buoc * k), fNho));
        float trai = wTruc + s(18);
        if (duoi - tren < s(40) || phai - trai < s(60)) return;

        using (var ke = new Pen(Ve.Tron(t.Surface, t.Line, 0.85f)))
        using (var goc = new Pen(t.Line))
            for (int k = 0; k <= soBac; k++)
            {
                float y = duoi - k * (duoi - tren) / soBac;
                g.DrawLine(k == 0 ? goc : ke, trai, y, phai, y);
                Ve.Chu(g, Nhan(buoc * k), fNho, new Rectangle(0, (int)y - s(10), (int)trai - s(8), s(20)), t.Muted, TextFormatFlags.Right);
                if (trong) break;
            }

        float slot = (phai - trai) / 4, rongCot = Math.Min(s(64), slot * 0.5f);
        for (int i = 0; i < 4; i++)
        {
            float cx = trai + slot * (i + .5f);
            Ve.Chu(g, $"Q{i + 1}", fNho, new Rectangle((int)cx - s(30), (int)duoi + s(8), s(60), s(20)), t.Muted, TextFormatFlags.HorizontalCenter);
            if (trong) continue;
            decimal v = Math.Max(0, quy[i]);
            float cao = v == 0 ? 0 : Math.Max(s(3), (float)(v / tran) * (duoi - tren)), y = duoi - cao;
            if (cao > 0)
            {
                var mau = Ve.Tron(t.Surface, t.Accent, 0.30f + 0.70f * (float)(v / max));
                using var path = BoGocTren(new RectangleF(cx - rongCot / 2, y, rongCot, cao), s(6));
                using var b = new SolidBrush(mau); g.FillPath(b, path);
            }
            string nhan = Nhan(v); int w = Math.Max((int)rongCot, Ve.Rong(g, nhan, fSo) + s(6));
            Ve.Chu(g, nhan, fSo, new Rectangle((int)cx - w / 2, (int)y - s(22), w, s(20)), v == 0 ? t.Muted : t.Ink, TextFormatFlags.HorizontalCenter);
        }
        if (trong)
            Ve.Chu(g, thongBaoTrong, ShopTheme.Face("Segoe UI", 10f), new Rectangle((int)trai, (int)tren, (int)(phai - trai), (int)(duoi - tren)), t.Muted, TextFormatFlags.HorizontalCenter);
    }
}
