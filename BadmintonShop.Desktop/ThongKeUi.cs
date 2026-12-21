using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: các khối tự vẽ của màn Thống kê theo bản thiết kế Figma. Bảng hiển thị cũng tự vẽ,
// vì DataGridView của màn này chỉ dùng để giữ đúng dữ liệu từng bảng báo cáo (ẩn).
internal static class MauThongKe
{
    public static readonly Color Thu = Color.FromArgb(40, 76, 133);
    public static readonly Color Chi = Color.FromArgb(228, 87, 46);
    public static readonly Color Nhat = Color.FromArgb(242, 244, 248);
    // Màu cột Top 5 theo hạng 1 → 5: cùng tông navy của Thu, hạng càng cao càng đậm
    public static readonly Color[] HangTop =
    [
        Color.FromArgb(27, 52, 96), Thu, Color.FromArgb(79, 111, 163), Color.FromArgb(129, 153, 194), Color.FromArgb(182, 197, 222)
    ];
    // Màu cột Top 10 theo hạng 1 → 10: mười màu tách hẳn nhau để dò được trong chú thích
    public static readonly Color[] HangTop10 =
    [
        Color.FromArgb(197, 87, 44), Color.FromArgb(42, 140, 126), Color.FromArgb(138, 111, 184), Color.FromArgb(184, 145, 58), Color.FromArgb(168, 76, 124),
        Color.FromArgb(63, 127, 176), Color.FromArgb(140, 117, 80), Color.FromArgb(95, 111, 144), Color.FromArgb(208, 127, 102), Color.FromArgb(92, 154, 130)
    ];
    public static readonly Color Tang = Color.FromArgb(2, 122, 72), TangNen = Color.FromArgb(232, 247, 238);
    public static readonly Color Giam = Color.FromArgb(180, 35, 24), GiamNen = Color.FromArgb(254, 236, 236);

    // Màu của từng trạng thái đơn trên biểu đồ tròn và thẻ đếm
    public static Color TrangThai(string ten) => ten switch
    {
        "Hoàn thành" => Color.FromArgb(18, 183, 106),
        "Chờ xác nhận" => Color.FromArgb(247, 144, 9),
        "Đã xác nhận" => Color.FromArgb(46, 144, 250),
        "Đang giao" => Color.FromArgb(122, 90, 248),
        _ => Color.FromArgb(240, 68, 56)
    };

    public static string Tien(decimal v) => v < 0 ? "−" + DinhDang.Tien(-v) : DinhDang.Tien(v);
    public static string PhanTram(decimal phan, decimal tong) => tong == 0 ? "0%" : (phan * 100 / tong).ToString("0.#", ShopTheme.Vietnamese) + "%";
    // Số rút gọn cho trục và nhãn cột: 31,7tr; 1,2 tỷ
    public static string RutGon(decimal v)
    {
        var vi = ShopTheme.Vietnamese; var a = Math.Abs(v); var dau = v < 0 ? "−" : "";
        return dau + (a >= 1_000_000_000 ? (a / 1_000_000_000).ToString("0.##", vi) + " tỷ"
            : a >= 1_000_000 ? (a / 1_000_000).ToString("0.#", vi) + "tr"
            : a >= 1000 ? (a / 1000).ToString("0.#", vi) + "k" : a.ToString("0", vi));
    }

    // TV1: số rút gọn có khoảng trắng trước đơn vị: 151,8 tr
    public static string RutGonCach(decimal v) => RutGon(v).Replace("tr", " tr", StringComparison.Ordinal);

    // Phông lớn nhất trong dãy cỡ mà chữ vẫn vừa bề rộng
    public static Font Vua(Graphics g, string chu, int rong, params float[] co)
    {
        Font f = null!;
        foreach (var c in co) { f = ShopTheme.Face("Segoe UI", c, FontStyle.Bold); if (Ve.Rong(g, chu, f) <= rong) break; }
        return f;
    }
}

// TV1: thẻ trắng bo góc, nội dung do hàm VeNoiDung vẽ; có thể đặt control con (liên kết, bộ chọn) bên trong
internal class KhoiVe : Control
{
    public Action<Graphics, KhoiVe>? VeNoiDung { get; set; }
    public Color Nen { get; set; } = ShopTheme.Surface;
    public Color Vien { get; set; } = ShopTheme.Line;
    public KhoiVe()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = ShopTheme.Surface;
    }
    public int S(int v) => LogicalToDeviceUnits(v);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? ShopTheme.Background); g.SmoothingMode = SmoothingMode.AntiAlias;
        Ve.Hop(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(12), Nen, Vien);
        VeNoiDung?.Invoke(g, this);
    }

    // Tiêu đề đậm (và dòng phụ xám) ở đầu thẻ
    public void TieuDe(Graphics g, string chu, string? phu = null, int chuaPhai = 0)
    {
        Ve.Chu(g, chu, ShopTheme.Face("Segoe UI", 12f, FontStyle.Bold), new Rectangle(S(20), S(16), Width - S(40) - chuaPhai, S(26)), ShopTheme.Ink);
        if (phu != null) Ve.Chu(g, phu, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(S(20), S(42), Width - S(40), S(20)), ShopTheme.Muted);
    }

    // Liên kết chữ đậm ở góc phải trên của thẻ
    public LinkLabel LienKetGoc(string chu, Action mo)
    {
        var l = new LinkLabel { Text = chu, AutoSize = true, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Nen,
            Font = ShopTheme.Face("Segoe UI Semibold", 10), LinkColor = ShopTheme.Accent, ActiveLinkColor = ShopTheme.Accent, VisitedLinkColor = ShopTheme.Accent };
        l.LinkClicked += (_, _) => mo();
        Controls.Add(l);
        DatGocPhai(l, S(18));
        return l;
    }

    // Giữ control con ở góc phải trên khi thẻ đổi bề rộng
    public void DatGocPhai(Control c, int tren)
    {
        void Dat() => c.Location = new Point(Width - c.Width - S(18), tren);
        Resize += (_, _) => Dat(); c.SizeChanged += (_, _) => Dat(); Dat();
    }
}

// TV1: một cột của bảng tự vẽ. Co > 0: chia phần bề rộng còn lại; Rong > 0: cố định (đơn vị 96 dpi)
internal sealed record CotVe(string Ten, int Rong, float Co, bool Phai, Action<Graphics, Rectangle, int> VeO);

internal sealed class BangCuonNgang : Panel
{
    private readonly BangVe bang;
    private readonly int rongToiThieu;

    // TV1: bọc bảng trong vùng cuộn để các cột năm luôn đủ rộng
    public BangCuonNgang(BangVe bang, int rongToiThieu)
    {
        this.bang = bang;
        this.rongToiThieu = rongToiThieu;
        AutoScroll = true;
        Controls.Add(bang);
    }

    // TV1: tính chiều cao bảng và thanh cuộn ngang khi cần
    public int CaoCan(int rong) => bang.CaoCan + (rong < rongToiThieu ? SystemInformation.HorizontalScrollBarHeight : 0);

    // TV1: giữ chiều rộng tối thiểu của bảng khi vùng nhìn đổi kích thước
    protected override void OnLayout(LayoutEventArgs e)
    {
        if (bang != null)
        {
            bang.SetBounds(AutoScrollPosition.X, 0, Math.Max(Width, rongToiThieu), bang.CaoCan);
        }
        base.OnLayout(e);
    }
}

// TV1: bảng trong thẻ trắng: tiêu đề tùy chọn, hàng đầu xám, dòng cao, dòng tổng; bấm hoặc dùng mũi tên để chọn dòng
internal sealed class BangVe : KhoiVe
{
    private readonly CotVe[] cot;
    private int chon = -1, hover = -1;
    public int SoDong { get; set; }
    public int CaoDong { get; set; } = 46;
    public string? Ten { get; set; }
    public string? Phu { get; set; }
    public string[]? Tong { get; set; }
    public string? GhiChuTong { get; set; }
    public Color MauGhiChuTong { get; set; } = ShopTheme.Muted;
    public Action<int>? BamDong { get; set; }
    public int Chon { get => chon; set { chon = value; Invalidate(); } }

    public BangVe(params CotVe[] cot) { this.cot = cot; }

    private int CaoDau => Ten == null ? 0 : S(Phu == null ? 56 : 72);
    private int CaoHang => S(40);
    private int CaoTong => Tong == null ? 0 : S(GhiChuTong == null ? 48 : 66);
    public int CaoCan => CaoDau + CaoHang + Math.Max(1, SoDong) * S(CaoDong) + CaoTong + S(6);

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        if (BamDong != null) { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        AccessibleName ??= Ten ?? "Bảng số liệu";
    }

    private Rectangle[] Cot(int y, int cao)
    {
        int le = S(10), rong = Width - 2 * le;
        int coDinh = cot.Where(c => c.Rong > 0).Sum(c => S(c.Rong));
        float tongCo = cot.Sum(c => c.Co);
        var kq = new Rectangle[cot.Length]; int x = le;
        for (int i = 0; i < cot.Length; i++)
        {
            int w = cot[i].Rong > 0 ? S(cot[i].Rong) : (int)(Math.Max(0, rong - coDinh) * cot[i].Co / Math.Max(1, tongCo));
            kq[i] = new Rectangle(x + S(8), y, Math.Max(0, w - S(16)), cao); x += w;
        }
        return kq;
    }

    private int DongTai(int y)
    {
        int d = y - CaoDau - CaoHang;
        int i = d < 0 ? -1 : d / S(CaoDong);
        return i >= SoDong ? -1 : i;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (BamDong == null) return;
        int h = DongTai(e.Y);
        if (h != hover) { hover = h; Cursor = h < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = DongTai(e.Y);
        if (BamDong != null && i >= 0) { Focus(); Chon = i; BamDong(i); }
    }
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (BamDong == null || e.KeyCode is not (Keys.Up or Keys.Down)) return;
        int i = Math.Clamp(chon + (e.KeyCode == Keys.Up ? -1 : 1), 0, SoDong - 1);
        if (i >= 0 && i != chon) { Chon = i; BamDong(i); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; var t = ShopTheme.Current;
        if (Ten != null) TieuDe(g, Ten, Phu);
        int y = CaoDau;
        using var ke = new Pen(t.Line);
        using (var b = new SolidBrush(t.HeadBg)) g.FillRectangle(b, 1, y, Width - 2, CaoHang);
        if (Ten != null) g.DrawLine(ke, 1, y, Width - 2, y);
        var dau = Cot(y, CaoHang);
        var fDau = ShopTheme.Face("Segoe UI Semibold", 9.5f);
        for (int i = 0; i < cot.Length; i++)
            Ve.Chu(g, cot[i].Ten, fDau, dau[i], t.Muted, cot[i].Phai ? TextFormatFlags.Right : TextFormatFlags.Left);
        y += CaoHang;
        g.DrawLine(ke, 1, y, Width - 2, y);
        int cao = S(CaoDong);
        if (SoDong == 0) Ve.Chu(g, "Chưa có dữ liệu trong kỳ", ShopTheme.Face("Segoe UI", 10), new Rectangle(0, y, Width, cao), t.Muted, TextFormatFlags.HorizontalCenter);
        for (int r = 0; r < SoDong; r++, y += cao)
        {
            if (y > e.ClipRectangle.Bottom || y + cao < e.ClipRectangle.Top) continue;
            if (r == chon || r == hover) { using var b = new SolidBrush(r == chon ? t.AccentSoft : t.SurfaceAlt); g.FillRectangle(b, 1, y + 1, Width - 2, cao - 1); }
            var o = Cot(y, cao);
            for (int i = 0; i < cot.Length; i++) { g.SmoothingMode = SmoothingMode.AntiAlias; cot[i].VeO(g, o[i], r); }
            g.DrawLine(ke, S(18), y + cao, Width - S(18), y + cao);
        }
        if (SoDong == 0) y += cao;
        if (Tong == null) return;
        using (var b = new SolidBrush(t.SurfaceAlt)) g.FillRectangle(b, 1, y + 1, Width - 2, CaoTong - S(2));
        var tg = Cot(y + S(4), S(GhiChuTong == null ? 40 : 34));
        var fTong = ShopTheme.Face("Segoe UI", 10.5f, FontStyle.Bold);
        for (int i = 0; i < cot.Length && i < Tong.Length; i++)
            Ve.Chu(g, Tong[i], fTong, tg[i], t.Accent, cot[i].Phai ? TextFormatFlags.Right : TextFormatFlags.Left);
        if (GhiChuTong != null) Ve.Chu(g, GhiChuTong, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(tg[0].X, y + S(36), Width - tg[0].X - S(16), S(22)), MauGhiChuTong);
    }

    // ---- các kiểu ô thường dùng ----
    public static CotVe Chu(string ten, Func<int, string> lay, int rong = 0, float co = 0, bool phai = false, bool dam = false) =>
        new(ten, rong, co, phai, (g, o, r) => Ve.Chu(g, lay(r), ShopTheme.Face(dam ? "Segoe UI Semibold" : "Segoe UI", 10f), o, ShopTheme.Ink,
            phai ? TextFormatFlags.Right : TextFormatFlags.Left));

    // Thanh tỷ trọng kèm phần trăm
    public static CotVe TyTrong(string ten, Func<int, decimal> lay, Func<decimal> tong, Func<decimal> lonNhat, int rong = 0, float co = 0) =>
        new(ten, rong, co, false, (g, o, r) =>
        {
            var f = ShopTheme.Face("Segoe UI", 9.5f);
            var pt = MauThongKe.PhanTram(lay(r), tong());
            int wChu = Ve.Rong(g, "100,0%", f) + 4, bw = Math.Max(0, o.Width - wChu - 8), bh = Math.Max(4, o.Height / 8), y = o.Y + (o.Height - bh) / 2;
            Thanh(g, new Rectangle(o.X, y, bw, bh), lonNhat() == 0 ? 0 : (float)(lay(r) / lonNhat()), MauThongKe.Thu);
            Ve.Chu(g, pt, f, new Rectangle(o.X + bw + 8, o.Y, wChu, o.Height), ShopTheme.Muted);
        });

    public static void Thanh(Graphics g, Rectangle nen, float tiLe, Color mau)
    {
        if (nen.Width <= 0) return;
        Ve.Hop(g, nen, nen.Height / 2f, MauThongKe.Nhat);
        int w = (int)(nen.Width * Math.Clamp(tiLe, 0f, 1f));
        if (tiLe > 0) Ve.Hop(g, new Rectangle(nen.X, nen.Y, Math.Max(nen.Height, w), nen.Height), nen.Height / 2f, mau);
    }
}

// TV1: biểu đồ cột (hoặc đường) theo kỳ với một hay nhiều chuỗi số; rê chuột xem số đầy đủ
internal sealed class BieuDoKy : KhoiVe
{
    private readonly string ten, phu;
    private readonly string[] ky;
    private readonly (string Ten, Color Mau, decimal[] So)[] chuoi;
    private readonly List<float> tam = new();
    private int dangChi = -1;
    private bool duong;
    public bool Duong { get => duong; set { duong = value; Invalidate(); } }
    public ChonDoan? KieuVe { get; }
    // TV1: có vẽ số rút gọn trên đầu cột hay không (tắt khi nhiều cột sát nhau, số xem bằng cách rê chuột)
    public bool HienNhanCot { get; set; } = true;
    // TV1: chú giải nằm dưới biểu đồ và tự xuống dòng (dùng khi tên chuỗi dài như tên sản phẩm / nhân viên); mặc định ở góc phải trên
    public bool ChuGiaiDuoi { get; set; }
    private Control? boChon;
    private Control? GocPhai => KieuVe ?? boChon;

    public BieuDoKy(string ten, string phu, string[] ky, bool chonKieu, params (string Ten, Color Mau, decimal[] So)[] chuoi)
    {
        this.ten = ten; this.phu = phu; this.ky = ky; this.chuoi = chuoi;
        AccessibleName = ten + ": " + string.Join("; ", ky.Take(40).Select((k, i) => k + " " + string.Join(", ", chuoi.Select(c => $"{c.Ten} {c.So[i]:N0}"))));
        if (!chonKieu) return;
        KieuVe = new ChonDoan("Cột", "Đường") { BackColor = ShopTheme.Surface };
        KieuVe.DaChon += (_, _) => Duong = KieuVe.Chon == 1;
        Controls.Add(KieuVe); DatGocPhai(KieuVe, S(14));
    }

    // TV1: đặt một bộ chọn phụ (ví dụ chọn năm) ở góc phải trên của biểu đồ; chú giải dời sang trái bộ chọn
    public void GanBoChon(Control c)
    {
        boChon = c; Controls.Add(c); DatGocPhai(c, S(14)); Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int moi = -1; float gan = float.MaxValue;
        for (int i = 0; i < tam.Count; i++) { float d = Math.Abs(tam[i] - e.X); if (d < gan) { gan = d; moi = i; } }
        if (e.Y < S(70)) moi = -1;
        if (moi != dangChi) { dangChi = moi; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); dangChi = -1; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; var t = ShopTheme.Current; g.SmoothingMode = SmoothingMode.AntiAlias;
        TieuDe(g, ten, phu, ChuGiaiDuoi ? (GocPhai == null ? 0 : Width - GocPhai.Left + S(12)) : S(300));
        var fNho = ShopTheme.Face("Segoe UI", 9f); var fSo = ShopTheme.Face("Segoe UI Semibold", 9f);
        int caoCg = 0;
        if (ChuGiaiDuoi)
        {
            // chú giải dưới: xếp từ trái sang, hết chỗ thì xuống dòng; tên quá dài cắt "…"
            var viTri = new List<(int X, int Y, int W)>();
            int x = S(20), y = 0, hang = S(22);
            foreach (var c in chuoi)
            {
                int w = Math.Min(Ve.Rong(g, c.Ten, fNho) + 2, S(220));
                if (x > S(20) && x + S(16) + w > Width - S(20)) { x = S(20); y += hang; }
                viTri.Add((x, y, w)); x += S(16) + w + S(18);
            }
            caoCg = chuoi.Length == 0 ? 0 : y + hang + S(8);
            int y0 = Height - caoCg;
            for (int i = 0; i < chuoi.Length; i++)
            {
                var (cx, cy, cw) = viTri[i];
                Ve.Hop(g, new Rectangle(cx, y0 + cy + S(5), S(10), S(10)), S(3), chuoi[i].Mau);
                Ve.Chu(g, chuoi[i].Ten, fNho, new Rectangle(cx + S(16), y0 + cy, cw, S(20)), t.Ink);
            }
        }
        else
        {
            // chú giải bên trái bộ chọn kiểu
            int xCg = GocPhai == null ? Width - S(20) : GocPhai.Left - S(14);
            for (int i = chuoi.Length - 1; i >= 0; i--)
            {
                int w = Ve.Rong(g, chuoi[i].Ten, fNho) + 2; xCg -= w;
                Ve.Chu(g, chuoi[i].Ten, fNho, new Rectangle(xCg, S(22), w, S(20)), t.Ink);
                xCg -= S(16); Ve.Hop(g, new Rectangle(xCg, S(27), S(10), S(10)), S(3), chuoi[i].Mau); xCg -= S(14);
            }
        }
        tam.Clear();
        if (ky.Length == 0) { Ve.Chu(g, "Chưa có dữ liệu trong kỳ", ShopTheme.Face("Segoe UI", 10), new Rectangle(0, S(70), Width, Height - S(70)), t.Muted, TextFormatFlags.HorizontalCenter); return; }

        // nhãn trục dài (tên người) cho xuống hai dòng nên chừa thêm chỗ phía dưới
        bool haiDong = ky.Any(k => Ve.Rong(g, k, fNho) > S(80));
        float trai = S(62), phai = Width - S(20), tren = S(ChuGiaiDuoi ? 80 : 94), duoi = Height - S(haiDong ? 54 : 40) - caoCg;
        decimal max = Math.Max(0, chuoi.Max(c => c.So.Length == 0 ? 0 : c.So.Max()));
        double tho = (double)Math.Max(max, 4) / 4, bac = Math.Pow(10, Math.Floor(Math.Log10(tho))), he = tho / bac;
        decimal buoc = (decimal)(bac * (he <= 1 ? 1 : he <= 2 ? 2 : he <= 2.5 ? 2.5 : he <= 5 ? 5 : 10));
        decimal tran = buoc * Math.Max(1, Math.Ceiling(max / buoc));
        using (var ke = new Pen(Ve.Tron(t.Surface, t.Line, 0.85f)))
            for (int k = 0; k <= 4; k++)
            {
                float y = duoi - k * (duoi - tren) / 4;
                g.DrawLine(ke, trai, y, phai, y);
                Ve.Chu(g, MauThongKe.RutGon(max == 0 ? 0 : tran * k / 4), fNho, new Rectangle(0, (int)y - S(10), (int)trai - S(8), S(20)), t.Muted, TextFormatFlags.Right);
                if (max == 0) break;
            }
        float buocX = (phai - trai) / ky.Length;
        for (int i = 0; i < ky.Length; i++) tam.Add(trai + buocX * (i + .5f));
        float Cao(decimal v) => max == 0 ? 0 : (float)(Math.Max(0, v) / tran) * (duoi - tren);
        // bỏ bớt nhãn trục khi nhãn rộng hơn khoảng cách giữa các kỳ (nhãn ngắn như "T10" thì hiện đủ)
        int rongNhan = Math.Min(S(58), ky.Max(k => Ve.Rong(g, k, fNho)) + S(8));
        int cachNhan = Math.Max(1, (int)Math.Ceiling(rongNhan / Math.Max(1f, buocX)));
        if (duong)
        {
            foreach (var c in chuoi)
            {
                var diem = c.So.Select((v, i) => new PointF(tam[i], duoi - Cao(v))).ToArray();
                using var but = new Pen(c.Mau, S(2)) { LineJoin = LineJoin.Round };
                if (diem.Length > 1) g.DrawLines(but, diem);
                if (buocX >= S(14) || diem.Length == 1)
                    foreach (var p in diem) { using var nen = new SolidBrush(t.Surface); g.FillEllipse(nen, p.X - S(4), p.Y - S(4), S(8), S(8)); g.DrawEllipse(but, p.X - S(4), p.Y - S(4), S(8), S(8)); }
            }
        }
        else
        {
            float khe = chuoi.Length > 1 ? Math.Min(S(8), buocX * .06f) : 0;
            float rongCot = Math.Max(1, Math.Min(S(chuoi.Length > 1 ? 34 : 56), (buocX * .72f - khe * (chuoi.Length - 1)) / chuoi.Length));
            float rongNhom = rongCot * chuoi.Length + khe * (chuoi.Length - 1);
            for (int i = 0; i < ky.Length; i++)
                for (int s = 0; s < chuoi.Length; s++)
                {
                    float x = tam[i] - rongNhom / 2 + s * (rongCot + khe), cao = Math.Max(S(2), Cao(chuoi[s].So[i]));
                    Ve.Hop(g, new RectangleF(x, duoi - cao, rongCot, cao), Math.Min(S(5), rongCot / 3), chuoi[s].Mau);
                    if (!HienNhanCot) continue;
                    var nhan = MauThongKe.RutGon(chuoi[s].So[i]);
                    int wn = Ve.Rong(g, nhan, fSo) + 2;
                    if (wn <= rongCot + khe + S(6) && (chuoi[s].So[i] != 0 || ky.Length <= 6)) Ve.Chu(g, nhan, fSo, new Rectangle((int)(x + rongCot / 2 - wn / 2f), (int)(duoi - cao) - S(20), wn, S(18)), chuoi[s].Mau, TextFormatFlags.HorizontalCenter);
                }
        }
        for (int i = 0; i < ky.Length; i += cachNhan)
            if (Ve.Rong(g, ky[i], fNho) <= S(80))
                Ve.Chu(g, ky[i], fNho, new Rectangle((int)tam[i] - S(40), (int)duoi + S(8), S(80), S(20)), t.Muted, TextFormatFlags.HorizontalCenter);
            else
            {
                int wNhan = (int)Math.Clamp(buocX - S(6), S(60), S(120));
                TextRenderer.DrawText(g, ky[i], fNho, new Rectangle((int)tam[i] - wNhan / 2, (int)duoi + S(8), wNhan, S(34)), t.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

        if (dangChi < 0 || dangChi >= ky.Length) return;
        var dong = chuoi.Select(c => $"{c.Ten}   {MauThongKe.Tien(c.So[dangChi])}").ToArray();
        int bw = dong.Append(ky[dangChi]).Max(d => Ve.Rong(g, d, fSo)) + S(28), bh = S(34) + dong.Length * S(20);
        int bx = (int)Math.Clamp(tam[dangChi] - bw - S(16), trai, Width - bw - S(4));
        if (bx <= trai) bx = (int)Math.Min(tam[dangChi] + S(16), Width - bw - S(4));
        var hop = new Rectangle(bx, (int)tren, bw, bh);
        Ve.Hop(g, hop, S(8), Color.FromArgb(15, 23, 42));
        Ve.Chu(g, ky[dangChi], fSo, new Rectangle(hop.X + S(14), hop.Y + S(7), bw - S(20), S(20)), Color.White);
        for (int i = 0; i < dong.Length; i++)
            Ve.Chu(g, dong[i], fNho, new Rectangle(hop.X + S(14), hop.Y + S(29) + i * S(20), bw - S(20), S(20)), Color.FromArgb(203, 213, 225));
    }
}

// TV1: nút chọn kỳ dạng phân đoạn; vẫn là RadioButton nên dùng được bàn phím và test tìm theo chữ
internal sealed class NutKy : RadioButton
{
    public NutKy()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = false; Cursor = Cursors.Hand; Font = ShopTheme.Face("Segoe UI", 10f);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var t = ShopTheme.Current; g.Clear(MauThongKe.Nhat); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        if (Checked) Ve.Hop(g, r, LogicalToDeviceUnits(7), t.Surface, t.Line);
        if (Focused && ShowFocusCues) { using var p = new Pen(t.Accent) { DashStyle = DashStyle.Dot }; g.DrawRectangle(p, Rectangle.Inflate(r, -3, -3)); }
        Ve.Chu(g, Text, ShopTheme.Face(Checked ? "Segoe UI Semibold" : "Segoe UI", 10f), ClientRectangle, Checked ? t.Accent : Enabled ? t.Muted : t.Line, TextFormatFlags.HorizontalCenter);
    }
}

// TV1: vùng cuộn dọc của trang; không tự nhảy khi một control con nhận tiêu điểm
internal sealed class CuonDoc : Panel
{
    public CuonDoc() { AutoScroll = true; DoubleBuffered = true; }
    protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;
}
