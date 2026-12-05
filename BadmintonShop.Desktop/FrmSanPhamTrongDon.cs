using System.Data;
using System.Runtime.InteropServices;

namespace BadmintonShop.Desktop;

// TV1: hộp thoại "Sản phẩm trong đơn #.." theo bản thiết kế: bo góc, phủ tối trang phía sau, bảng đủ mọi dòng, tổng tiền, xuất PDF.
internal sealed class FrmSanPhamTrongDon : Form
{
    private readonly Action xuatPdf;
    private Form? phu;

    public FrmSanPhamTrongDon(int ma, string khach, DataTable detail, decimal giam, decimal tong, Action xuatPdf)
    {
        this.xuatPdf = xuatPdf;
        var t = ShopTheme.Current;
        int S(int v) => LogicalToDeviceUnits(v);
        Text = $"Sản phẩm trong đơn #{ma}"; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; KeyPreview = true; BackColor = t.Surface; Font = ShopTheme.Face("Segoe UI", 10f);
        int soMon = detail.AsEnumerable().Sum(r => Convert.ToInt32(r["SoLuong"]));
        decimal tamTinh = detail.AsEnumerable().Sum(r => Convert.ToDecimal(r["ThanhTien"]));
        Size = new Size(S(980), Math.Min(S(260) + detail.Rows.Count * S(64) + S(190), Screen.FromControl(this).WorkingArea.Height - S(80)));
        Padding = new Padding(S(32), S(26), S(32), S(26));

        // tiêu đề + nút đóng
        var dau = new Panel { Dock = DockStyle.Top, Height = S(78), BackColor = t.Surface };
        var tieuDe = new Label { Text = Text, AutoSize = true, Font = ShopTheme.Face("Segoe UI", 16f, FontStyle.Bold), ForeColor = t.Ink, Location = new Point(0, 0), UseMnemonic = false };
        var phuDe = new Label { Text = $"{khach} · {detail.Rows.Count} sản phẩm · {soMon} món", AutoSize = true, ForeColor = t.Muted, Font = ShopTheme.Face("Segoe UI", 10.5f), Location = new Point(0, S(40)), UseMnemonic = false };
        var dong = ShopTheme.Nut(new Button { Text = "", Anchor = AnchorStyles.Top | AnchorStyles.Right, AccessibleName = "Đóng" }, ShopTheme.KieuNut.Chu, "", new Size(S(40), S(40)));
        dong.Click += (_, _) => Close();
        dau.Controls.Add(tieuDe); dau.Controls.Add(phuDe); dau.Controls.Add(dong);
        dau.Resize += (_, _) => dong.Location = new Point(dau.Width - dong.Width, 0);

        // bảng sản phẩm
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoGenerateColumns = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        ShopTheme.StyleGrid(grid);
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None; grid.RowTemplate.Height = S(64);
        grid.DefaultCellStyle.SelectionBackColor = t.Surface; grid.DefaultCellStyle.SelectionForeColor = t.Ink;
        DataGridViewTextBoxColumn Cot(string ten, string tieu, int w, bool phai = false) => new()
        {
            Name = ten, HeaderText = tieu, FillWeight = w, SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = { Alignment = phai ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft },
            HeaderCell = { Style = { Alignment = phai ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft } }
        };
        grid.Columns.AddRange(Cot("SanPham", "Sản phẩm", 300), Cot("DonGia", "Đơn giá", 90, true), Cot("SoLuong", "SL", 50, true), Cot("Giam", "Giảm", 60, true), Cot("ThanhTien", "Thành tiền", 100, true));
        foreach (DataRow r in detail.Rows)
        {
            decimal g = r["GiamGia"] is DBNull ? 0 : Convert.ToDecimal(r["GiamGia"]);
            int i = grid.Rows.Add("", DinhDang.Tien(r["DonGia"]), r["SoLuong"], g > 0 ? $"{g:0.##}%" : "—", DinhDang.Tien(r["ThanhTien"]));
            grid.Rows[i].Tag = r;
        }
        grid.Columns["SoLuong"]!.DefaultCellStyle.Font = ShopTheme.Face("Segoe UI Semibold", 10.5f);
        grid.Columns["ThanhTien"]!.DefaultCellStyle.Font = ShopTheme.Face("Segoe UI Semibold", 10.5f);
        grid.Columns["Giam"]!.DefaultCellStyle.ForeColor = t.Muted;
        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0 || e.Graphics == null || grid.Rows[e.RowIndex].Tag is not DataRow r) return;
            e.PaintBackground(e.CellBounds, false);
            int ma = Convert.ToInt32(r["MaSP"]), o = S(40), x = e.CellBounds.X + S(4);
            VeChung.AnhGiuCho(e.Graphics, new Rectangle(x, e.CellBounds.Y + (e.CellBounds.Height - o) / 2, o, o), ma, S(8));
            var cb = e.CellBounds;
            var f1 = ShopTheme.Face("Segoe UI", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
            int tx = x + o + S(14), y = cb.Y + (cb.Height - LuoiTrang.CaoChu(e.Graphics!, f1) - LuoiTrang.CaoChu(e.Graphics!, f2)) / 2, w = cb.Right - tx - S(6);
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(e.Graphics, Convert.ToString(r["TenSP"]), f1, new Rectangle(tx, y, w, LuoiTrang.CaoChu(e.Graphics!, f1)), t.Ink, flags);
            TextRenderer.DrawText(e.Graphics, $"Mã SP {ma}", f2, new Rectangle(tx, y + LuoiTrang.CaoChu(e.Graphics!, f1), w, LuoiTrang.CaoChu(e.Graphics!, f2)), t.Muted, flags);
            e.Handled = true;
        };
        grid.SelectionChanged += (_, _) => grid.ClearSelection();

        // chân: khối tổng tiền bên phải, nút xuất PDF / đóng
        var chan = new Panel { Dock = DockStyle.Bottom, Height = S(220), BackColor = t.Surface };
        var tien = new KhoiTien { Size = new Size(S(420), S(132)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        tien.Dat(soMon, tamTinh, giam, tong);
        var xuat = ShopTheme.Nut(new Button { Text = "Xuất PDF hóa đơn", Anchor = AnchorStyles.Bottom | AnchorStyles.Left }, ShopTheme.KieuNut.Phu, "");
        xuat.Click += (_, _) => this.xuatPdf();
        var dongNut = ShopTheme.Nut(new Button { Text = "Đóng", Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.Cancel }, ShopTheme.KieuNut.Phu);
        chan.Controls.Add(tien); chan.Controls.Add(xuat); chan.Controls.Add(dongNut);
        chan.Resize += (_, _) =>
        {
            tien.Location = new Point(chan.Width - tien.Width, S(18));
            xuat.Location = new Point(0, chan.Height - xuat.Height); dongNut.Location = new Point(chan.Width - dongNut.Width, chan.Height - dongNut.Height);
        };
        CancelButton = dongNut;

        Controls.Add(grid); Controls.Add(chan); Controls.Add(dau);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        // kéo hộp thoại bằng vùng tiêu đề (không có thanh tiêu đề hệ thống)
        foreach (Control c in new Control[] { dau, tieuDe, phuDe }) c.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0); } };
    }

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    // Bo góc cửa sổ và viền mảnh
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        using var path = ShopTheme.BoGoc(new Rectangle(0, 0, Width, Height), LogicalToDeviceUnits(16));
        Region = new Region(path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = ShopTheme.BoGoc(new Rectangle(0, 0, Width - 1, Height - 1), LogicalToDeviceUnits(16));
        using var p = new Pen(ShopTheme.Line); e.Graphics.DrawPath(p, path);
    }

    // Lớp phủ tối lên cửa sổ chính trong lúc hộp thoại mở (như bản thiết kế)
    protected override void OnLoad(EventArgs e)
    {
        if (Application.OpenForms.OfType<FrmMain>().FirstOrDefault() is { Visible: true } main)
        {
            phu = new Form { FormBorderStyle = FormBorderStyle.None, BackColor = Color.FromArgb(15, 23, 42), Opacity = 0.45, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual,
                Bounds = main.RectangleToScreen(main.ClientRectangle) };
            phu.Show(main);
        }
        base.OnLoad(e);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { phu?.Close(); phu?.Dispose(); base.OnFormClosed(e); }
}
