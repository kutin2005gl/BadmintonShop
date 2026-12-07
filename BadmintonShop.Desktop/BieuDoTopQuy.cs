using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: biểu đồ cột nhóm Top 5 sản phẩm của từng quý: mỗi quý tối đa 5 cột xếp theo doanh thu trong quý, màu navy đậm dần theo hạng, chú thích tách riêng từng quý
internal sealed class BieuDoTopQuy : Control
{
    public const int SoHang = 5;
    private (string Ten, decimal Tien)[][] quy = Trong();
    private string thongBaoTrong = "Chưa có doanh thu";
    private readonly List<(RectangleF Vung, RectangleF Cot, string Ten, decimal Tien)> cacCot = new();
    private int dangChi = -1;

    // TV1: cấu hình vẽ tự chủ, nền theo màu giao diện
    public BieuDoTopQuy()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface; TabStop = false;
        AccessibleRole = AccessibleRole.Chart;
    }

    private static (string, decimal)[][] Trong() => Enumerable.Range(0, 4).Select(_ => Array.Empty<(string, decimal)>()).ToArray();

    // TV1: doanh thu từng sản phẩm của bốn quý; mỗi quý tự giữ 5 sản phẩm doanh thu cao nhất (bỏ sản phẩm 0 đồng)
    public (string Ten, decimal Tien)[][] DuLieu
    {
        get => quy;
        set
        {
            quy = Enumerable.Range(0, 4).Select(i => value != null && i < value.Length && value[i] != null
                ? value[i].Where(x => x.Tien > 0).OrderByDescending(x => x.Tien).Take(SoHang).ToArray()
                : Array.Empty<(string, decimal)>()).ToArray();
            AccessibleName = "Top 5 sản phẩm theo quý: " + string.Join("; ", quy.Select((q, i) =>
                $"Quý {i + 1}: " + (q.Length == 0 ? "chưa có doanh thu" : string.Join(", ", q.Select(x => $"{x.Ten} {x.Tien:N0} đồng")))));
            dangChi = -1;
            Invalidate();
        }
    }

    // TV1: dòng chữ hiện giữa biểu đồ khi cả năm chưa có doanh thu
    public string ThongBaoTrong { get => thongBaoTrong; set { thongBaoTrong = value; Invalidate(); } }

    // TV1: số rút gọn có khoảng trắng trước đơn vị ("8,2 tr") cho trục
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

    // TV1: chiều cao vùng chú thích dưới biểu đồ (tiêu đề quý + 5 dòng)
    private int CaoChuThich() => LogicalToDeviceUnits(24 + SoHang * 20 + 8);

    // TV1: vẽ lưới, trục, các cột của bốn quý, nhãn quý, chú thích từng quý và ô số liệu của cột đang trỏ chuột
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var t = ShopTheme.Current;
        g.Clear(Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        cacCot.Clear();
        int s(int v) => LogicalToDeviceUnits(v);
        var fNho = ShopTheme.Face("Segoe UI", 9f); var fDam = ShopTheme.Face("Segoe UI Semibold", 9.5f); var fChu = ShopTheme.Face("Segoe UI", 8.75f);
        decimal max = quy.SelectMany(q => q).Select(x => x.Tien).DefaultIfEmpty(0).Max();
        bool trong = max <= 0;
        decimal buoc = 1; int soBac = 1;
        if (!trong)
        {
            double tho = (double)max / 4, bac = Math.Pow(10, Math.Floor(Math.Log10(tho))), he = tho / bac;
            buoc = (decimal)(bac * (he <= 1 ? 1 : he <= 2 ? 2 : he <= 2.5 ? 2.5 : he <= 5 ? 5 : 10));
            soBac = Math.Clamp((int)Math.Ceiling(max / buoc), 1, 4);
        }
        decimal tran = buoc * soBac;
        int caoCT = CaoChuThich();
        float tren = s(14), duoi = Height - caoCT - s(34), phai = Width - s(12);
        int wTruc = trong ? Ve.Rong(g, "0", fNho) : Enumerable.Range(0, soBac + 1).Max(k => Ve.Rong(g, Nhan(buoc * k), fNho));
        float trai = wTruc + s(14);
        if (duoi - tren < s(60) || phai - trai < s(120)) return;

        using (var ke = new Pen(Ve.Tron(t.Surface, t.Line, 0.85f)))
        using (var goc = new Pen(t.Line))
            for (int k = 0; k <= soBac; k++)
            {
                float y = duoi - k * (duoi - tren) / soBac;
                g.DrawLine(k == 0 ? goc : ke, trai, y, phai, y);
                Ve.Chu(g, Nhan(buoc * k), fNho, new Rectangle(0, (int)y - s(10), (int)trai - s(8), s(20)), t.Muted, TextFormatFlags.Right);
                if (trong) break;
            }

        float slot = (phai - trai) / 4, khe = s(4);
        float rongCot = Math.Min(s(26), (slot * 0.82f - khe * (SoHang - 1)) / SoHang);
        for (int q = 0; q < 4; q++)
        {
            // nhóm cột của quý luôn nằm giữa ô quý, kể cả khi quý có ít hơn 5 sản phẩm
            int n = quy[q].Length;
            float cx = trai + slot * (q + .5f), x0 = cx - (rongCot * n + khe * Math.Max(0, n - 1)) / 2;
            Ve.Chu(g, $"Quý {q + 1}", fDam, new Rectangle((int)(cx - slot / 2), (int)duoi + s(8), (int)slot, s(20)), t.Ink, TextFormatFlags.HorizontalCenter);
            for (int h = 0; h < quy[q].Length; h++)
            {
                var (ten, tien) = quy[q][h];
                float x = x0 + h * (rongCot + khe), cao = Math.Max(s(3), (float)(tien / tran) * (duoi - tren));
                var o = new RectangleF(x, duoi - cao, rongCot, cao);
                using (var path = BoGocTren(o, s(4)))
                using (var b = new SolidBrush(MauThongKe.HangTop[h])) g.FillPath(b, path);
                cacCot.Add((new RectangleF(x - khe / 2, tren, rongCot + khe, duoi - tren), o, ten, tien));
            }
        }
        if (trong)
            Ve.Chu(g, thongBaoTrong, ShopTheme.Face("Segoe UI", 10f), new Rectangle((int)trai, (int)tren, (int)(phai - trai), (int)(duoi - tren)), t.Muted, TextFormatFlags.HorizontalCenter);

        // ---- chú thích: mỗi quý một cột, màu ô vuông theo hạng ----
        int yCT = Height - caoCT;
        using (var ke = new Pen(t.Line)) g.DrawLine(ke, trai, yCT, phai, yCT);
        for (int q = 0; q < 4; q++)
        {
            int x = (int)(trai + slot * q) + s(4), w = (int)slot - s(8), y = yCT + s(8);
            Ve.Chu(g, $"Quý {q + 1}", fDam, new Rectangle(x, y, w, s(20)), t.Ink);
            if (quy[q].Length == 0) { Ve.Chu(g, "Chưa có doanh thu", fChu, new Rectangle(x, y + s(20), w, s(20)), t.Muted); continue; }
            for (int h = 0; h < quy[q].Length; h++)
            {
                int yd = y + s(20) + h * s(20);
                using (var b = new SolidBrush(MauThongKe.HangTop[h])) g.FillRectangle(b, x, yd + s(5), s(10), s(10));
                Ve.Chu(g, quy[q][h].Ten, fChu, new Rectangle(x + s(16), yd, Math.Max(0, w - s(16)), s(20)), t.Ink);
            }
        }

        // ---- ô số liệu của cột đang trỏ chuột ----
        if (dangChi >= 0 && dangChi < cacCot.Count)
        {
            var c = cacCot[dangChi];
            string chu = $"{c.Ten} · {MauThongKe.Tien(c.Tien)}";
            int w = Ve.Rong(g, chu, fDam) + s(20), hO = s(28);
            float x = Math.Clamp(c.Cot.X + c.Cot.Width / 2 - w / 2f, 0, Math.Max(0, Width - w)), y = Math.Max(0, c.Cot.Y - hO - s(6));
            var o = new RectangleF(x, y, w, hO);
            Ve.Hop(g, o, s(6), t.Ink);
            Ve.Chu(g, chu, fDam, Rectangle.Round(o), t.Surface, TextFormatFlags.HorizontalCenter);
        }
    }

    // TV1: trỏ chuột vào một cột thì hiện tên sản phẩm và doanh thu của cột đó
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int moi = cacCot.FindIndex(c => c.Vung.Contains(e.Location));
        if (moi != dangChi) { dangChi = moi; Invalidate(); }
    }

    // TV1: rời chuột khỏi biểu đồ thì ẩn ô số liệu
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (dangChi != -1) { dangChi = -1; Invalidate(); }
    }
}
