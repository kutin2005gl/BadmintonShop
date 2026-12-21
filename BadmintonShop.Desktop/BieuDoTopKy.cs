using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: biểu đồ cột nhóm Top 5 sản phẩm của từng kỳ (quý hoặc tháng): mỗi kỳ tối đa 5 cột xếp theo doanh thu trong kỳ, màu navy đậm dần theo hạng, chú thích tách riêng từng kỳ
internal sealed class BieuDoTopKy : Control
{
    public const int SoHang = 5;
    private string[] ky = ["Quý 1", "Quý 2", "Quý 3", "Quý 4"];
    private (string Ten, decimal Tien)[][] duLieu = Trong(4);
    private string thongBaoTrong = "Chưa có doanh thu";
    private readonly List<(RectangleF Vung, RectangleF Cot, string Ten, decimal Tien)> cacCot = new();
    private int dangChi = -1;
    // Kiểu Top 10: 10 cột mỗi kỳ, mỗi hạng một màu, lưới nét đứt, chú thích đánh số và xuống dòng khi tên dài; đặt trước DuLieu
    public bool Top10 { get; init; }
    private int SoCot => Top10 ? 10 : SoHang;
    private Color[] Mau => Top10 ? MauThongKe.HangTop10 : MauThongKe.HangTop;
    private const TextFormatFlags CoTen = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;

    // TV1: cấu hình vẽ tự chủ, nền theo màu giao diện
    public BieuDoTopKy()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface; TabStop = false;
        AccessibleRole = AccessibleRole.Chart;
    }

    private static (string, decimal)[][] Trong(int n) => Enumerable.Range(0, n).Select(_ => Array.Empty<(string, decimal)>()).ToArray();

    // TV1: nhãn các kỳ trên trục ngang và đầu cột chú thích ("Quý 1", "Tháng 10"...); đặt trước DuLieu
    public string[] Ky
    {
        get => ky;
        set { ky = value is { Length: > 0 } ? value : ["Quý 1"]; DuLieu = duLieu; }
    }

    // TV1: doanh thu từng sản phẩm của mỗi kỳ (theo thứ tự Ky); mỗi kỳ tự giữ 5 (hoặc 10) sản phẩm doanh thu cao nhất (bỏ sản phẩm 0 đồng)
    public (string Ten, decimal Tien)[][] DuLieu
    {
        get => duLieu;
        set
        {
            duLieu = Enumerable.Range(0, ky.Length).Select(i => value != null && i < value.Length && value[i] != null
                ? value[i].Where(x => x.Tien > 0).OrderByDescending(x => x.Tien).Take(SoCot).ToArray()
                : Array.Empty<(string, decimal)>()).ToArray();
            AccessibleName = $"Top {SoCot} sản phẩm theo kỳ: " + string.Join("; ", duLieu.Select((q, i) =>
                $"{ky[i]}: " + (q.Length == 0 ? "chưa có doanh thu" : string.Join(", ", q.Select(x => $"{x.Ten} {x.Tien:N0} đồng")))));
            dangChi = -1;
            Invalidate();
        }
    }

    // TV1: dòng chữ hiện giữa biểu đồ khi cả khoảng chưa có doanh thu
    public string ThongBaoTrong { get => thongBaoTrong; set { thongBaoTrong = value; Invalidate(); } }

    // TV1: số rút gọn có khoảng trắng trước đơn vị ("8,2 tr") cho trục
    internal static string Nhan(decimal v) => MauThongKe.RutGon(v).Replace("tr", " tr", StringComparison.Ordinal);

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

    // TV1: chiều cao vùng chú thích dưới biểu đồ (tiêu đề kỳ + 5 dòng); kiểu Top 10 đo theo tên xuống dòng của kỳ dài nhất
    internal int CaoChuThich(int rong)
    {
        int s(int v) => LogicalToDeviceUnits(v);
        if (!Top10) return s(24 + SoHang * 20 + 8);
        int w = RongTen(rong);
        return s(44) + Math.Max(s(24), duLieu.Max(q => q.Select((x, h) => CaoTen(h, x.Ten, w) + s(8)).Sum()));
    }
    private int RongTen(int rong) => Math.Max(LogicalToDeviceUnits(40), rong / ky.Length - LogicalToDeviceUnits(16 + 10));
    private static int CaoTen(int hang, string ten, int rong) =>
        TextRenderer.MeasureText($"{hang + 1}. {ten}", ShopTheme.Face("Segoe UI", 9f), new Size(rong, 0), CoTen).Height;

    // TV1: vẽ lưới, trục, các cột của từng kỳ, nhãn kỳ, chú thích từng kỳ và ô số liệu của cột đang trỏ chuột
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var t = ShopTheme.Current;
        g.Clear(Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        cacCot.Clear();
        int s(int v) => LogicalToDeviceUnits(v);
        int n = ky.Length;
        var fNho = ShopTheme.Face("Segoe UI", 9f); var fDam = ShopTheme.Face("Segoe UI Semibold", 9.5f); var fChu = ShopTheme.Face("Segoe UI", 8.75f);
        decimal max = duLieu.SelectMany(q => q).Select(x => x.Tien).DefaultIfEmpty(0).Max();
        bool trong = max <= 0;
        decimal buoc = 1; int soBac = 1;
        if (!trong)
        {
            double tho = (double)max / 4, bac = Math.Pow(10, Math.Floor(Math.Log10(tho))), he = tho / bac;
            buoc = (decimal)(bac * (he <= 1 ? 1 : he <= 2 ? 2 : he <= 2.5 ? 2.5 : he <= 5 ? 5 : 10));
            soBac = Math.Clamp((int)Math.Ceiling(max / buoc), 1, 4);
        }
        decimal tran = buoc * soBac;
        int caoCT = CaoChuThich(Width);
        float tren = s(14), duoi = Height - caoCT - s(34), phai = Width - s(12);
        int wTruc = trong ? Ve.Rong(g, "0", fNho) : Enumerable.Range(0, soBac + 1).Max(k => Ve.Rong(g, Nhan(buoc * k), fNho));
        float trai = wTruc + s(14);
        if (duoi - tren < s(60) || phai - trai < s(120)) return;

        using (var ke = new Pen(Ve.Tron(t.Surface, t.Line, 0.85f)) { DashStyle = Top10 ? DashStyle.Dash : DashStyle.Solid })
        using (var goc = new Pen(t.Line))
            for (int k = 0; k <= soBac; k++)
            {
                float y = duoi - k * (duoi - tren) / soBac;
                g.DrawLine(k == 0 ? goc : ke, trai, y, phai, y);
                Ve.Chu(g, Nhan(buoc * k), fNho, new Rectangle(0, (int)y - s(10), (int)trai - s(8), s(20)), t.Muted, TextFormatFlags.Right);
                if (trong) break;
            }

        float slot = (phai - trai) / n, khe = Top10 ? s(2) : n > 4 ? s(3) : s(4);
        float rongCot = Math.Max(s(3), Math.Min(s(26), (slot * 0.82f - khe * (SoCot - 1)) / SoCot));
        for (int q = 0; q < n; q++)
        {
            // nhóm cột của kỳ luôn nằm giữa ô kỳ, kể cả khi kỳ có ít hơn 5 sản phẩm
            int soCot = duLieu[q].Length;
            float cx = trai + slot * (q + .5f), x0 = cx - (rongCot * soCot + khe * Math.Max(0, soCot - 1)) / 2;
            Ve.Chu(g, ky[q], fDam, new Rectangle((int)(cx - slot / 2), (int)duoi + s(8), (int)slot, s(20)), t.Ink, TextFormatFlags.HorizontalCenter);
            for (int h = 0; h < soCot; h++)
            {
                var (ten, tien) = duLieu[q][h];
                float x = x0 + h * (rongCot + khe), cao = Math.Max(s(3), (float)(tien / tran) * (duoi - tren));
                var o = new RectangleF(x, duoi - cao, rongCot, cao);
                using (var path = BoGocTren(o, s(Top10 ? 2 : 4)))
                using (var b = new SolidBrush(Mau[h])) g.FillPath(b, path);
                cacCot.Add((new RectangleF(x - khe / 2, tren, rongCot + khe, duoi - tren), o, ten, tien));
            }
        }
        if (trong)
            Ve.Chu(g, thongBaoTrong, ShopTheme.Face("Segoe UI", 10f), new Rectangle((int)trai, (int)tren, (int)(phai - trai), (int)(duoi - tren)), t.Muted, TextFormatFlags.HorizontalCenter);

        // ---- chú thích: mỗi kỳ một cột, màu ô vuông theo hạng ----
        int yCT = Height - caoCT;
        using (var ke = new Pen(t.Line)) g.DrawLine(ke, Top10 ? 0 : trai, yCT, Top10 ? Width : phai, yCT);
        if (Top10) VeChuThichTop10(g, yCT);
        else for (int q = 0; q < n; q++)
        {
            int x = (int)(trai + slot * q) + s(4), w = (int)slot - s(8), y = yCT + s(8);
            Ve.Chu(g, ky[q], fDam, new Rectangle(x, y, w, s(20)), t.Ink);
            if (duLieu[q].Length == 0) { Ve.Chu(g, "Chưa có doanh thu", fChu, new Rectangle(x, y + s(20), w, s(20)), t.Muted); continue; }
            for (int h = 0; h < duLieu[q].Length; h++)
            {
                int yd = y + s(20) + h * s(20);
                using (var b = new SolidBrush(Mau[h])) g.FillRectangle(b, x, yd + s(5), s(10), s(10));
                Ve.Chu(g, duLieu[q][h].Ten, fChu, new Rectangle(x + s(16), yd, Math.Max(0, w - s(16)), s(20)), t.Ink);
            }
        }

        // ---- ô số liệu của cột đang trỏ chuột ----
        if (dangChi >= 0 && dangChi < cacCot.Count)
        {
            var c = cacCot[dangChi];
            VeOSo(g, $"{c.Ten} · {MauThongKe.Tien(c.Tien)}", c.Cot.X + c.Cot.Width / 2, c.Cot.Y, this);
        }
    }

    // Chú thích Top 10: mỗi kỳ một cột trải hết bề rộng, "hạng. tên" xuống dòng khi dài
    private void VeChuThichTop10(Graphics g, int tren)
    {
        var t = ShopTheme.Current; int s(int v) => LogicalToDeviceUnits(v);
        var f = ShopTheme.Face("Segoe UI", 9f); int cot = Width / ky.Length, w = RongTen(Width);
        for (int q = 0; q < ky.Length; q++)
        {
            int x = cot * q, y = tren + s(10);
            Ve.Chu(g, ky[q], ShopTheme.Face("Segoe UI", 10f, FontStyle.Bold), new Rectangle(x, y, cot - s(8), s(24)), t.Ink);
            y += s(30);
            if (duLieu[q].Length == 0) { Ve.Chu(g, "Chưa có doanh thu", f, new Rectangle(x, y, cot - s(8), s(20)), t.Muted); continue; }
            for (int h = 0; h < duLieu[q].Length; h++)
            {
                int cao = CaoTen(h, duLieu[q][h].Ten, w);
                using (var b = new SolidBrush(Mau[h])) g.FillRectangle(b, x, y + s(3), s(10), s(10));
                TextRenderer.DrawText(g, $"{h + 1}. {duLieu[q][h].Ten}", f, new Rectangle(x + s(16), y, w, cao), t.Ink, CoTen);
                y += cao + s(8);
            }
        }
    }

    // TV1: ô nền đậm chữ sáng hiện số liệu phía trên điểm (cx, yDinh), kẹp trong bề rộng control
    internal static void VeOSo(Graphics g, string chu, float cx, float yDinh, Control c)
    {
        var t = ShopTheme.Current; var f = ShopTheme.Face("Segoe UI Semibold", 9.5f);
        int s(int v) => c.LogicalToDeviceUnits(v);
        int w = Ve.Rong(g, chu, f) + s(20), hO = s(28);
        float x = Math.Clamp(cx - w / 2f, 0, Math.Max(0, c.Width - w)), y = Math.Max(0, yDinh - hO - s(6));
        var o = new RectangleF(x, y, w, hO);
        Ve.Hop(g, o, s(6), t.Ink);
        Ve.Chu(g, chu, f, Rectangle.Round(o), t.Surface, TextFormatFlags.HorizontalCenter);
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
