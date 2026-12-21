using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// Thẻ "Top 10 sản phẩm theo quý": bảng sản phẩm × 4 quý bên trái, biểu đồ cột Top 10 từng quý bên phải; trang hẹp thì xếp chồng
internal sealed class TheTop10Quy : KhoiVe
{
    private readonly BangTopQuy bang;
    private readonly BieuDoTopKy bieuDo;
    private readonly ChonMuc? chonNam;
    private readonly string tieuDe;

    // dong: doanh thu 4 quý của mọi sản phẩm trong năm; thẻ tự lấy Top 10 cả năm cho bảng và Top 10 từng quý cho biểu đồ
    public TheTop10Quy(int nam, (string Ten, decimal[] Quy)[] dong, ChonMuc? chonNam)
    {
        this.chonNam = chonNam;
        tieuDe = $"Top 10 sản phẩm theo quý · {nam}";
        AccessibleName = tieuDe;
        bang = new BangTopQuy(nam, dong.Where(x => x.Quy.Sum() > 0).OrderByDescending(x => x.Quy.Sum()).Take(10).ToArray());
        bieuDo = new BieuDoTopKy { Top10 = true, ThongBaoTrong = $"Chưa có doanh thu trong năm {nam}" };
        bieuDo.DuLieu = Enumerable.Range(0, 4).Select(q => dong.Select(x => (x.Ten, x.Quy[q])).ToArray()).ToArray();
        Controls.Add(bang); Controls.Add(bieuDo);
        if (chonNam != null) Controls.Add(chonNam);
        VeNoiDung = VeDau;
    }

    // Vị trí hai nửa theo bề rộng thẻ; đủ chỗ cho cả bảng lẫn biểu đồ thì đặt cạnh nhau
    private (bool Canh, int RongBang, int XPhai, int RongPhai) Chia(int rong)
    {
        int le = S(16), khe = S(32), trong = Math.Max(0, rong - 2 * le);
        int rongBang = Math.Max(bang.RongCan, trong * 50 / 100), conLai = trong - rongBang - khe;
        return conLai >= S(420) ? (true, rongBang, le + rongBang + khe, conLai) : (false, trong, le, trong);
    }

    private int CaoDau => S(62);
    private int CaoBieuDo(int rong) => S(290) + bieuDo.CaoChuThich(rong);

    public int CaoCan(int rong)
    {
        var (canh, rBang, _, rPhai) = Chia(rong);
        int phai = CaoDau + CaoBieuDo(rPhai), trai = bang.CaoCan(rBang);
        return 2 * S(16) + (canh ? Math.Max(trai, phai) : trai + S(20) + phai);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (bang == null || Width <= 0) return;
        var (canh, rBang, x, rPhai) = Chia(Width);
        int tren = S(16), caoTrong = Math.Max(0, Height - 2 * tren);
        // cạnh nhau: bảng giãn dòng cho bằng chiều cao biểu đồ
        bang.SetBounds(S(16), tren, rBang, canh ? caoTrong : bang.CaoCan(rBang));
        int yPhai = canh ? tren : bang.Bottom + S(20);
        bieuDo.SetBounds(x, yPhai + CaoDau, rPhai, Math.Max(0, Height - tren - yPhai - CaoDau));
        if (chonNam != null) chonNam.Location = new Point(x + rPhai - chonNam.Width, yPhai);
        Invalidate();
    }

    private void VeDau(Graphics g, KhoiVe k)
    {
        int x = bieuDo.Left, y = bieuDo.Top - CaoDau, w = (chonNam?.Left - S(12) ?? bieuDo.Right) - x;
        Ve.Chu(g, tieuDe, ShopTheme.Face("Segoe UI", 12f, FontStyle.Bold), new Rectangle(x, y, w, S(28)), ShopTheme.Ink);
        Ve.Chu(g, "Xếp theo tiền bán từng quý · đồng", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(x, y + S(28), w, S(22)), ShopTheme.Muted);
        using var ke = new Pen(ShopTheme.Line);
        if (bang.Right < x) g.DrawLine(ke, (bang.Right + x) / 2, S(16), (bang.Right + x) / 2, Height - S(16));
    }
}

// Bảng doanh thu Top 10 theo quý: đầu hai tầng (năm, quý), dòng xen màu, cột Tổng cộng nổi và dòng tổng Top 10
internal sealed class BangTopQuy : Control
{
    private const TextFormatFlags CoTen = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
    private readonly int nam;
    private readonly (string Ten, decimal[] Quy)[] dong;
    private readonly decimal[] tong;
    private static Font FChu => ShopTheme.Face("Segoe UI", 9.5f);
    private static Font FDam => ShopTheme.Face("Segoe UI", 9.5f, FontStyle.Bold);

    public BangTopQuy(int nam, (string Ten, decimal[] Quy)[] dong)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        this.nam = nam; this.dong = dong; TabStop = false;
        tong = Enumerable.Range(0, 4).Select(q => dong.Sum(d => d.Quy[q])).ToArray();
        BackColor = ShopTheme.Surface;
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = $"Top 10 sản phẩm theo quý năm {nam}: " + string.Join("; ", dong.Select((d, i) => $"{i + 1}. {d.Ten} {d.Quy.Sum():N0} đồng"));
    }

    // Số đang hiện, để đối chiếu với báo cáo
    public IReadOnlyList<(string Ten, decimal[] Quy)> Dong => dong;
    public IReadOnlyList<decimal> TongQuy => tong;

    private int S(int v) => LogicalToDeviceUnits(v);
    private static int Do(string chu) => TextRenderer.MeasureText(chu, FDam, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
    private int CaoTang => S(38);

    // Bề rộng 5 cột số, đủ cho số lớn nhất (dòng tổng in đậm)
    private int[] CotSo()
    {
        var w = Enumerable.Range(0, 4).Select(q => Math.Max(S(76), Do(MauThongKe.Tien(tong[q])) + S(18))).ToList();
        w.Add(Math.Max(Do("Tổng cộng"), Do(MauThongKe.Tien(tong.Sum()))) + S(18));
        return w.ToArray();
    }
    public int RongCan => CotSo().Sum() + S(160);

    private int[] CaoDong(int rong)
    {
        int rongTen = Math.Max(S(60), rong - CotSo().Sum() - S(18));
        return dong.Select((d, i) => Math.Max(S(42), TextRenderer.MeasureText($"{i + 1}. {d.Ten}", FChu, new Size(rongTen, 0), CoTen).Height + S(18))).ToArray();
    }
    public int CaoCan(int rong) => 2 * CaoTang + Math.Max(S(42), CaoDong(rong).Sum()) + S(46);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var t = ShopTheme.Current;
        g.Clear(t.Surface);
        var cot = CotSo(); int xSo = Math.Max(S(60), Width - cot.Sum()), dem = S(9);
        var x = new int[6]; x[0] = xSo;
        for (int i = 0; i < 5; i++) x[i + 1] = x[i] + cot[i];
        void To(Color c, int l, int y, int r, int b) { using var br = new SolidBrush(c); g.FillRectangle(br, l, y, r - l, b - y); }
        void So(string chu, Font f, int i, int y, int cao, Color mau) => Ve.Chu(g, chu, f, new Rectangle(x[i] + dem, y, cot[i] - 2 * dem, cao), mau, TextFormatFlags.Right);

        // đầu bảng hai tầng
        int h = CaoTang; var nhat = Ve.Tron(t.Accent, Color.White, 0.18f);
        To(t.Accent, 0, 0, Width, 2 * h); To(nhat, xSo, h, Width, 2 * h);
        Ve.Chu(g, "Top 10 sản phẩm", FDam, new Rectangle(dem, 0, xSo - 2 * dem, 2 * h), t.OnAccent);
        Ve.Chu(g, $"Năm {nam}", FDam, new Rectangle(xSo, 0, Width - xSo, h), t.OnAccent, TextFormatFlags.HorizontalCenter);
        for (int i = 0; i < 5; i++) So(i < 4 ? $"Quý {i + 1}" : "Tổng cộng", FDam, i, h, h, t.OnAccent);
        using (var ke = new Pen(Ve.Tron(t.Accent, Color.White, 0.4f)))
        {
            g.DrawLine(ke, xSo, 0, xSo, 2 * h); g.DrawLine(ke, xSo, h, Width, h);
            for (int i = 1; i < 5; i++) g.DrawLine(ke, x[i], h, x[i], 2 * h);
        }

        // các dòng; phần cao dư chia đều
        int y = 2 * h, caoTong = S(46), day = Height - caoTong;
        var caoDong = CaoDong(Width); int du = Math.Max(0, day - y - caoDong.Sum());
        var nenTong = Ve.Tron(t.Surface, t.AccentSoft, 0.55f);
        using var vach = new Pen(t.Line);
        for (int r = 0; r < dong.Length; r++)
        {
            int cao = caoDong[r] + du * (r + 1) / dong.Length - du * r / dong.Length;
            if (r % 2 == 1) To(t.SurfaceAlt, 0, y, Width, y + cao);
            To(nenTong, x[4], y, Width, y + cao);
            var ten = $"{r + 1}. {dong[r].Ten}"; int rongTen = Math.Max(S(60), xSo - 2 * dem);
            int caoTen = TextRenderer.MeasureText(g, ten, FChu, new Size(rongTen, 0), CoTen).Height;
            TextRenderer.DrawText(g, ten, FChu, new Rectangle(dem, y + (cao - caoTen) / 2, rongTen, caoTen), t.Ink, CoTen);
            for (int q = 0; q < 4; q++) So(MauThongKe.Tien(dong[r].Quy[q]), FChu, q, y, cao, t.Ink);
            So(MauThongKe.Tien(dong[r].Quy.Sum()), FDam, 4, y, cao, t.Accent);
            y += cao;
            g.DrawLine(vach, 0, y - 1, Width, y - 1);
        }
        if (dong.Length == 0) Ve.Chu(g, "Chưa có doanh thu trong năm", FChu, new Rectangle(0, y, Width, day - y), t.Muted, TextFormatFlags.HorizontalCenter);
        else for (int i = 0; i < 5; i++) g.DrawLine(vach, x[i], 2 * h, x[i], day);

        // dòng tổng
        To(t.AccentSoft, 0, day, Width, Height);
        Ve.Chu(g, "Tổng tiền Top 10", FDam, new Rectangle(dem, day, xSo - 2 * dem, caoTong), t.Accent);
        for (int i = 0; i < 5; i++) So(MauThongKe.Tien(i < 4 ? tong[i] : tong.Sum()), FDam, i, day, caoTong, t.Accent);
        using var dam = new Pen(Ve.Tron(t.Surface, t.Accent, 0.4f)); g.DrawLine(dam, 0, day, Width, day);
    }
}
