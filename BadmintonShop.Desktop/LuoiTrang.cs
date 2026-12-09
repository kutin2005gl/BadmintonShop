using System.Drawing.Drawing2D;

namespace BadmintonShop.Desktop;

// TV1: mảnh dùng chung cho các màn danh sách theo bản thiết kế: lưới nằm trong thẻ trắng, dòng cao,
// hàng đầu mảnh, ô tự vẽ; và ô nhập bo góc của panel sửa.
internal static class LuoiTrang
{
    // NoClipping: chân chữ (g, y, p) không bị cắt nếu khung dòng hụt vài điểm ảnh
    public static readonly TextFormatFlags Chu = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoClipping;

    // TV1: chiều cao một dòng chữ đo bằng chính Graphics đang vẽ; Font.Height có thể tính theo DPI khác DPI vẽ nên khung hụt, cắt chân chữ
    public static int CaoChu(IDeviceContext g, Font f)
    {
        // Nhớ theo (font, DPI) để không đo lại mỗi lần vẽ ô khi cuộn lưới (font lấy từ ShopTheme.Face nên dùng lại cùng đối tượng)
        var khoa = (f, (g as Graphics)?.DpiY ?? 0f);
        lock (caoChu)
        {
            if (!caoChu.TryGetValue(khoa, out int cao))
                caoChu[khoa] = cao = Math.Max(f.Height, TextRenderer.MeasureText(g, "ÁẦgyp", f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height);
            return cao;
        }
    }
    private static readonly Dictionary<(Font, float), int> caoChu = new();

    public static DataGridView Tao()
    {
        var g = Sv4Ui.Luoi();
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; g.ScrollBars = ScrollBars.Vertical; g.AllowUserToResizeRows = false;
        g.ColumnHeadersDefaultCellStyle.BackColor = ShopTheme.Surface; g.ColumnHeadersDefaultCellStyle.SelectionBackColor = ShopTheme.Surface;
        return g;
    }

    // Chỉ hiện các cột liệt kê, đúng thứ tự. TrongSo = 0: cột cố định rộng ToiThieu. Đơn vị 96 dpi.
    // Gọi trong DataBindingComplete vì giao diện chung đặt lại chiều cao dòng.
    public static void DinhDang(DataGridView g, int caoDong, params (string Cot, string Ten, int TrongSo, int ToiThieu, bool Phai)[] ds)
    {
        if (!ds.All(d => g.Columns.Contains(d.Cot))) return;
        int s(int v) => g.LogicalToDeviceUnits(v);
        foreach (DataGridViewColumn c in g.Columns) if (!ds.Any(d => d.Cot == c.Name)) c.Visible = false;
        for (int i = 0; i < ds.Length; i++)
        {
            var d = ds[i]; var c = g.Columns[d.Cot]!;
            c.Visible = true; c.DisplayIndex = i; c.HeaderText = d.Ten; c.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            c.HeaderCell.Style.Alignment = d.Phai ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
            c.HeaderCell.Style.Padding = new Padding(i == 0 ? s(18) : s(8), 0, s(8), 0);
            c.DefaultCellStyle.Alignment = d.Phai ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
            c.DefaultCellStyle.Padding = new Padding(i == 0 ? s(18) : s(8), 0, s(8), 0);
            c.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            if (d.TrongSo == 0)
            { c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None; c.MinimumWidth = 2; c.Width = c.MinimumWidth = s(d.ToiThieu); c.Resizable = DataGridViewTriState.False; c.SortMode = DataGridViewColumnSortMode.NotSortable; }
            else { c.FillWeight = d.TrongSo; c.MinimumWidth = s(d.ToiThieu); }
        }
        g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None; g.RowTemplate.Height = s(caoDong);
        foreach (DataGridViewRow r in g.Rows) r.Height = s(caoDong);
    }

    // Vẽ nền ô (và vạch trái khi dòng được chọn ở cột đầu); sau khi vẽ nội dung gọi KetThuc
    public static Graphics BatDau(DataGridView g, DataGridViewCellPaintingEventArgs e, bool cotDau = false)
    {
        bool sel = (e.State & DataGridViewElementStates.Selected) != 0;
        e.PaintBackground(e.CellBounds, sel);
        var gr = e.Graphics!; gr.SmoothingMode = SmoothingMode.AntiAlias;
        if (sel && cotDau) { using var b = new SolidBrush(ShopTheme.Accent); gr.FillRectangle(b, e.CellBounds.X, e.CellBounds.Y, g.LogicalToDeviceUnits(3), e.CellBounds.Height); }
        return gr;
    }
    public static void KetThuc(DataGridViewCellPaintingEventArgs e)
    {
        using (var line = new Pen(ShopTheme.Line)) e.Graphics!.DrawLine(line, e.CellBounds.X, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
        e.Handled = true;
    }

    // Biểu tượng (mã ký tự Segoe Fluent/MDL2) canh giữa ô
    public static void BieuTuong(Graphics g, string icon, Rectangle r, Color mau, float co = 11.5f) =>
        TextRenderer.DrawText(g, icon, ShopTheme.IconFace(co), r, mau, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

    // Viên trạng thái có chấm màu, canh trái trong vùng r
    public static void Vien(Graphics g, DataGridView luoi, Rectangle r, string text)
    {
        var (chu, nen) = ShopTheme.MauTrangThai(text) ?? (ShopTheme.Current.Muted, ShopTheme.Current.SurfaceAlt);
        int s(int v) => luoi.LogicalToDeviceUnits(v);
        var f = ShopTheme.Face("Segoe UI Semibold", 9.5f);
        var sz = TextRenderer.MeasureText(g, text, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        int h = sz.Height + s(8), w = Math.Min(r.Width, sz.Width + s(30));
        var o = new Rectangle(r.X, r.Y + (r.Height - h) / 2, w, h);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = ShopTheme.BoGoc(o, h / 2)) using (var b = new SolidBrush(nen)) g.FillPath(b, path);
        using (var dot = new SolidBrush(chu)) g.FillEllipse(dot, o.X + s(10), o.Y + h / 2 - s(3), s(6), s(6));
        TextRenderer.DrawText(g, text, f, new Rectangle(o.X + s(21), o.Y, w - s(24), h), chu, Chu | TextFormatFlags.VerticalCenter);
    }

    // Công tắc bật/tắt
    public static void CongTac(Graphics g, DataGridView luoi, Rectangle r, bool bat)
    {
        int w = luoi.LogicalToDeviceUnits(40), h = luoi.LogicalToDeviceUnits(22);
        var o = new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = ShopTheme.BoGoc(o, h / 2)) using (var b = new SolidBrush(bat ? Color.FromArgb(18, 183, 106) : Color.FromArgb(208, 213, 221))) g.FillPath(b, path);
        int d = h - luoi.LogicalToDeviceUnits(4);
        using var nut = new SolidBrush(Color.White);
        g.FillEllipse(nut, bat ? o.Right - d - (h - d) / 2 : o.X + (h - d) / 2, o.Y + (h - d) / 2, d, d);
    }

    // Lưới ô nhập: nhãn nằm trên ô; ô "Rong" chiếm cả hàng, còn lại hai ô một hàng
    public static TableLayoutPanel Bieu(params (string Nhan, Control O, bool Rong)[] ds)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = ShopTheme.Surface, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        int hang = 0, cot = 0;
        foreach (var (nhan, o, rong) in ds)
        {
            if (rong && cot == 1) { hang += 2; cot = 0; }
            var lb = NhanNhap(nhan);
            lb.Margin = new Padding(cot == 1 ? 6 : 0, 10, 0, 5);
            o.Margin = new Padding(cot == 1 ? 6 : 0, 0, !rong && cot == 0 ? 6 : 0, 0);
            o.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            t.Controls.Add(lb, cot, hang); t.Controls.Add(o, cot, hang + 1);
            if (rong) { t.SetColumnSpan(lb, 2); t.SetColumnSpan(o, 2); }
            if (rong || cot == 1) { hang += 2; cot = 0; } else cot = 1;
        }
        return t;
    }

    // Panel chi tiết bên phải: thẻ trắng cao theo nội dung (xếp từ trên xuống), vùng ngoài tự cuộn khi thấp
    public static Panel PanelPhai(int rong, params Control[] noiDung)
    {
        var host = new Panel { Dock = DockStyle.Right, AutoScroll = true, BackColor = ShopTheme.Background };
        host.Width = host.LogicalToDeviceUnits(rong); host.Padding = new Padding(host.LogicalToDeviceUnits(16), 0, 0, 0);
        var the = new TheTrang { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        the.Padding = new Padding(host.LogicalToDeviceUnits(20), host.LogicalToDeviceUnits(16), host.LogicalToDeviceUnits(20), host.LogicalToDeviceUnits(18));
        for (int i = noiDung.Length - 1; i >= 0; i--) { noiDung[i].Dock = DockStyle.Top; the.Controls.Add(noiDung[i]); }
        host.Controls.Add(the);
        return host;
    }

    // Tiêu đề nhỏ chữ hoa màu xám của một mục trong panel
    public static Label Muc(string chu) => new()
    {
        Text = chu.ToUpper(ShopTheme.Vietnamese), AutoSize = false, Height = 34, TextAlign = ContentAlignment.BottomLeft, UseMnemonic = false,
        ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface, Font = ShopTheme.Face("Segoe UI Semibold", 10f)
    };

    // Nhãn trên ô nhập
    public static Label NhanNhap(string chu) => new()
    {
        Text = chu, AutoSize = true, UseMnemonic = false, ForeColor = ShopTheme.Ink, BackColor = ShopTheme.Surface,
        Font = ShopTheme.Face("Segoe UI Semibold", 10), Margin = new Padding(0, 10, 0, 5)
    };
}

// TV1: ô nhập viền bo góc; TextBox không viền nằm bên trong
internal sealed class ONhap : Panel
{
    public TextBox Hop { get; }
    public ONhap(TextBox hop)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Hop = hop; hop.BorderStyle = BorderStyle.None; hop.BackColor = ShopTheme.Surface; hop.Font = ShopTheme.Face("Segoe UI", 10.5f);
        Controls.Add(hop); BackColor = ShopTheme.Surface; Cursor = Cursors.IBeam; Margin = Padding.Empty;
        Height = hop.Multiline ? LogicalToDeviceUnits(96) : ShopTheme.CaoNut + LogicalToDeviceUnits(4);
        hop.GotFocus += (_, _) => Invalidate(); hop.LostFocus += (_, _) => Invalidate();
        hop.ReadOnlyChanged += (_, _) => Invalidate();
        Click += (_, _) => hop.Focus();
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int le = LogicalToDeviceUnits(12);
        if (Hop.Multiline) Hop.SetBounds(le, le / 2 + 2, Math.Max(10, Width - le * 2), Math.Max(10, Height - le - 4));
        else Hop.SetBounds(le, (Height - Hop.PreferredHeight) / 2, Math.Max(10, Width - le * 2), Hop.PreferredHeight);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = ShopTheme.BoGoc(r, LogicalToDeviceUnits(8));
        using (var b = new SolidBrush(t.Surface)) g.FillPath(b, path);
        using var p = new Pen(loi ? t.Danger : Hop.Focused ? t.Accent : t.Line, loi ? 2 : 1); g.DrawPath(p, path);
    }
    private bool loi;
    /// <summary>Viền đỏ khi giá trị trong ô không hợp lệ.</summary>
    public bool Loi { get => loi; set { if (loi == value) return; loi = value; Invalidate(); } }
}
