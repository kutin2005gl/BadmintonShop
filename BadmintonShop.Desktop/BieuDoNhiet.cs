using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: bảng nhiệt doanh thu: mỗi dòng một sản phẩm/nhân viên, mỗi cột một tháng, ô càng đậm (tông navy) doanh thu càng cao, cột cuối là tổng kỳ
internal sealed class BieuDoNhiet : Control
{
    private static readonly Color Nhat = Color.FromArgb(238, 242, 248), Dam = Color.FromArgb(27, 52, 96);
    private string[] cot = [];
    private (string Ten, decimal[] So)[] dong = [];
    private string thongBaoTrong = "Chưa có doanh thu";
    private readonly List<(Rectangle O, string Chu)> cacO = new();
    private int dangChi = -1;

    // TV1: cấu hình vẽ tự chủ, nền theo màu giao diện
    public BieuDoNhiet()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface; TabStop = false;
        AccessibleRole = AccessibleRole.Chart;
    }

    // TV1: nhãn cột tháng ngắn (T10 hoặc T10/26) và tên đầy đủ dùng cho ô số liệu khi trỏ chuột
    public string[] Cot { get => cot; set { cot = value ?? []; CapNhatMoTa(); } }
    public string[] TenCotDayDu { get; set; } = [];

    // TV1: các dòng (tên, doanh thu từng tháng theo thứ tự Cot); thiếu tháng thì coi là 0
    public (string Ten, decimal[] So)[] Dong
    {
        get => dong;
        set
        {
            dong = (value ?? []).Select(d => (d.Ten, Enumerable.Range(0, cot.Length).Select(i => d.So != null && i < d.So.Length ? d.So[i] : 0m).ToArray())).ToArray();
            CapNhatMoTa();
        }
    }

    public string ThongBaoTrong { get => thongBaoTrong; set { thongBaoTrong = value; Invalidate(); } }

    // TV1: chiều cao vừa đủ cho tiêu đề cột, các dòng và chú thích ở 100% (đơn vị 96 dpi)
    public static int CaoCan(int soDong) => 28 + Math.Max(1, soDong) * 44 + 40;

    // TV1: mô tả cho trình đọc màn hình: từng dòng với doanh thu từng tháng
    private void CapNhatMoTa()
    {
        AccessibleName = "Bảng nhiệt doanh thu theo tháng: " + string.Join("; ", dong.Select(d =>
            d.Ten + ": " + string.Join(", ", d.So.Select((v, i) => $"{(i < cot.Length ? cot[i] : "")} {v:N0} đồng"))));
        dangChi = -1;
        Invalidate();
    }

    // TV1: màu ô theo tỉ lệ so với ô lớn nhất (không bao giờ trắng hẳn để vẫn thấy ô)
    private static Color MauO(float tiLe) => Ve.Tron(Nhat, Dam, 0.08f + 0.92f * tiLe);

    // TV1: số trong ô: triệu đồng một chữ số lẻ ("2,4"); 0 đồng ghi gạch ngang
    private static string SoTrongO(decimal v) => v <= 0 ? "—" : (v / 1_000_000m).ToString("0.0", ShopTheme.Vietnamese);

    // TV1: vẽ tiêu đề cột, tên dòng, các ô màu có số, cột tổng kỳ, thang màu Thấp–Cao và ô số liệu khi trỏ chuột
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var t = ShopTheme.Current;
        g.Clear(Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        cacO.Clear();
        int s(int v) => LogicalToDeviceUnits(v);
        var fTen = ShopTheme.Face("Segoe UI Semibold", 9.5f); var fO = ShopTheme.Face("Segoe UI Semibold", 9f); var fNho = ShopTheme.Face("Segoe UI", 8.75f);
        int n = cot.Length;
        decimal max = dong.SelectMany(d => d.So).DefaultIfEmpty(0).Max();
        if (n == 0 || dong.Length == 0 || max <= 0)
        {
            Ve.Chu(g, thongBaoTrong, ShopTheme.Face("Segoe UI", 10f), new Rectangle(0, 0, Width, Height), t.Muted, TextFormatFlags.HorizontalCenter);
            return;
        }
        int dauCot = s(28), caoChuThich = s(40);
        int caoDong = Math.Clamp((Height - dauCot - caoChuThich) / dong.Length, s(26), s(44));
        int wTen = Math.Min(s(190), Width * 26 / 100), wTong = s(84);
        float wO = (Width - wTen - wTong - s(8)) / (float)n;
        if (wO < s(20)) return;

        for (int i = 0; i < n; i++)
            Ve.Chu(g, cot[i], fTen, new Rectangle((int)(wTen + wO * i), 0, (int)wO, dauCot - s(4)), t.Ink, TextFormatFlags.HorizontalCenter);
        Ve.Chu(g, "Tổng kỳ", fTen, new Rectangle(Width - wTong, 0, wTong - s(4), dauCot - s(4)), t.Ink, TextFormatFlags.Right);

        for (int r = 0; r < dong.Length; r++)
        {
            int y = dauCot + r * caoDong;
            Ve.Chu(g, dong[r].Ten, fTen, new Rectangle(0, y, wTen - s(10), caoDong - s(4)), t.Ink);
            for (int i = 0; i < n; i++)
            {
                decimal v = dong[r].So[i];
                float tiLe = (float)(v / max);
                var o = new Rectangle((int)(wTen + wO * i), y, Math.Max(1, (int)wO - s(3)), caoDong - s(4));
                Ve.Hop(g, o, s(5), v <= 0 ? Color.FromArgb(246, 247, 250) : MauO(tiLe));
                bool chuSang = v > 0 && 0.08f + 0.92f * tiLe > 0.5f;
                Ve.Chu(g, SoTrongO(v), fO, o, v <= 0 ? t.Muted : chuSang ? Color.White : t.Ink, TextFormatFlags.HorizontalCenter);
                string tenCot = i < TenCotDayDu.Length ? TenCotDayDu[i] : cot[i];
                cacO.Add((o, $"{dong[r].Ten} · {tenCot} · {MauThongKe.Tien(v)}"));
            }
            Ve.Chu(g, BieuDoTopKy.Nhan(dong[r].So.Sum()), fTen, new Rectangle(Width - wTong, y, wTong - s(4), caoDong - s(4)), t.Ink, TextFormatFlags.Right);
        }

        // ---- thang màu Thấp → Cao và ghi chú đơn vị ----
        int yCT = dauCot + dong.Length * caoDong + s(10), x = wTen;
        Ve.Chu(g, "Thấp", fNho, new Rectangle(x, yCT, s(34), s(18)), t.Muted);
        x += s(34);
        for (int k = 0; k < 5; k++) { Ve.Hop(g, new Rectangle(x, yCT + s(3), s(22), s(12)), s(3), MauO(k / 4f)); x += s(24); }
        Ve.Chu(g, "Cao", fNho, new Rectangle(x + s(4), yCT, s(30), s(18)), t.Muted);
        Ve.Chu(g, "Số trong ô: triệu đồng · trỏ chuột để xem số đầy đủ", fNho, new Rectangle(x + s(44), yCT, Math.Max(0, Width - x - s(44)), s(18)), t.Muted);

        if (dangChi >= 0 && dangChi < cacO.Count)
        {
            var c = cacO[dangChi];
            BieuDoTopKy.VeOSo(g, c.Chu, c.O.X + c.O.Width / 2f, c.O.Y, this);
        }
    }

    // TV1: trỏ chuột vào một ô thì hiện tên, tháng và doanh thu đầy đủ
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int moi = cacO.FindIndex(c => c.O.Contains(e.Location));
        if (moi != dangChi) { dangChi = moi; Invalidate(); }
    }

    // TV1: rời chuột khỏi bảng thì ẩn ô số liệu
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (dangChi != -1) { dangChi = -1; Invalidate(); }
    }
}
