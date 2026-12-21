using System.Drawing.Drawing2D;
using BadmintonShop.Core.Models;

namespace BadmintonShop.Desktop;

// TV1: thẻ sản phẩm ở màn Bán tại quầy theo bản thiết kế: ảnh (hoặc ô giữ chỗ) có nhãn giảm %, danh mục, tên, giá, tồn, nút "+".
// Bấm vào thẻ = thêm 1 vào giỏ. Tag = MaSP để bộ kiểm tra tìm đúng thẻ.
internal sealed class ThePOS : Control
{
    public SanPham SanPham { get; }
    public string DanhMuc { get; }
    public decimal PhanTramGiam { get; }
    public Image? Anh { get; set; }
    private int trongGio;
    public int TrongGio { get => trongGio; set { if (trongGio == value) return; trongGio = value; Invalidate(); } }
    private bool hover;

    public ThePOS(SanPham sp, string danhMuc, decimal giam)
    {
        SanPham = sp; DanhMuc = danhMuc; PhanTramGiam = giam; Tag = sp.MaSP;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
        BackColor = ShopTheme.Background; Cursor = sp.SoLuongTon > 0 ? Cursors.Hand : Cursors.No; TabStop = true;
        Text = AccessibleName = sp.TenSP; AccessibleRole = AccessibleRole.PushButton;
        AccessibleDescription = $"{DinhDang.Tien(sp.DonGiaBan)}, tồn {sp.SoLuongTon}. Bấm để thêm vào giỏ.";
        Size = new Size(LogicalToDeviceUnits(190), LogicalToDeviceUnits(268));
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Enter or Keys.Space || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { if (Parent is ScrollableControl sc) sc.AutoScrollPosition = new Point(0, -sc.AutoScrollPosition.Y - e.Delta); base.OnMouseWheel(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(Parent?.BackColor ?? t.Bg); g.SmoothingMode = SmoothingMode.AntiAlias;
        int s(int v) => LogicalToDeviceUnits(v);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = ShopTheme.BoGoc(r, s(12))) using (var b = new SolidBrush(t.Surface)) g.FillPath(b, p);
        using (var p = ShopTheme.BoGoc(r, s(12))) using (var pen = new Pen(hover || Focused ? Color.FromArgb(160, 180, 210) : t.Line)) g.DrawPath(pen, p);

        int pad = s(10); var anh = new Rectangle(pad, pad, Width - 2 * pad, (int)((Width - 2 * pad) * 0.72));
        if (Anh != null)
        {
            using var p = ShopTheme.BoGoc(anh, s(8)); var old = g.Clip; g.SetClip(p);
            float k = Math.Max((float)anh.Width / Anh.Width, (float)anh.Height / Anh.Height);
            int w = (int)(Anh.Width * k), h = (int)(Anh.Height * k);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Anh, anh.X + (anh.Width - w) / 2, anh.Y + (anh.Height - h) / 2, w, h); g.Clip = old;
        }
        else VeChung.AnhGiuCho(g, anh, SanPham.MaSP, s(8));
        if (PhanTramGiam > 0)
        {
            var txt = $"-{PhanTramGiam:0.##}%"; var f = ShopTheme.Face("Segoe UI Semibold", 9f);
            var sz = TextRenderer.MeasureText(txt, f); var br = new Rectangle(anh.X + s(8), anh.Y + s(8), sz.Width + s(6), sz.Height + s(2));
            using (var p = ShopTheme.BoGoc(br, s(6))) using (var b = new SolidBrush(Color.FromArgb(220, 70, 40))) g.FillPath(b, p);
            TextRenderer.DrawText(g, txt, f, br, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        int y = anh.Bottom + s(10), w2 = Width - 2 * pad;
        var f1 = ShopTheme.Face("Segoe UI", 9f); var f2 = ShopTheme.Face("Segoe UI Semibold", 10.5f);
        TextRenderer.DrawText(g, DanhMuc, f1, new Rectangle(pad, y, w2, LuoiTrang.CaoChu(g, f1)), t.Muted, flags | TextFormatFlags.SingleLine); y += LuoiTrang.CaoChu(g, f1) + s(2);
        TextRenderer.DrawText(g, SanPham.TenSP, f2, new Rectangle(pad, y, w2, LuoiTrang.CaoChu(g, f2) * 2), t.Ink, flags | TextFormatFlags.WordBreak);
        // dòng giá + tồn ở đáy thẻ, nút "+" bên phải
        int o = s(36); var nut = new Rectangle(Width - pad - o, Height - pad - o, o, o);
        bool het = SanPham.SoLuongTon <= 0;
        using (var p = ShopTheme.BoGoc(nut, s(8))) using (var b = new SolidBrush(het ? t.SurfaceAlt : trongGio > 0 ? t.Accent : t.AccentSoft)) g.FillPath(b, p);
        TextRenderer.DrawText(g, "", ShopTheme.IconFace(11f), nut, het ? t.Muted : trongGio > 0 ? t.OnAccent : t.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        var fg = ShopTheme.Face("Segoe UI", 12f, FontStyle.Bold); var ft = ShopTheme.Face("Segoe UI", 9f);
        int yt = Height - pad - LuoiTrang.CaoChu(g, ft), yg = yt - LuoiTrang.CaoChu(g, fg);
        TextRenderer.DrawText(g, DinhDang.Tien(SanPham.DonGiaBan), fg, new Rectangle(pad, yg, nut.X - pad - s(4), LuoiTrang.CaoChu(g, fg)), t.Accent, flags | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, het ? "Hết hàng" : trongGio > 0 ? $"Tồn: {SanPham.SoLuongTon} · trong giỏ {trongGio}" : $"Tồn: {SanPham.SoLuongTon}", ft,
            new Rectangle(pad, yt, nut.X - pad - s(4), LuoiTrang.CaoChu(g, ft)), het ? t.Danger : t.Muted, flags | TextFormatFlags.SingleLine);
        if (het) { using var b = new SolidBrush(Color.FromArgb(110, t.Surface)); using var p = ShopTheme.BoGoc(r, s(12)); g.FillPath(b, p); }
    }
}

// TV1: huy hiệu nhỏ "N sản phẩm" ở đầu giỏ hàng (viên nền xám nhạt, chữ xám đậm) giống huy hiệu trạng thái của panel chi tiết đơn.
internal sealed class ViSoPOS : Control
{
    private static readonly Font Chu = ShopTheme.Face("Segoe UI Semibold", 8.5f);

    // TV1: tạo huy hiệu tự vẽ, nền trùng nền cha để góc bo hòa vào.
    public ViSoPOS()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = ShopTheme.Surface;
    }

    // TV1: đo lại kích thước khi đổi chữ, có handle hoặc đổi DPI.
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Size = GetPreferredSize(Size.Empty); Invalidate(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Size = GetPreferredSize(Size.Empty); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Size = GetPreferredSize(Size.Empty); }

    // TV1: kích thước viên = chữ + lề hai bên.
    public override Size GetPreferredSize(Size proposed)
    {
        var sz = TextRenderer.MeasureText(Text.Length == 0 ? " " : Text, Chu, Size.Empty, TextFormatFlags.NoPadding);
        return new Size(sz.Width + LogicalToDeviceUnits(20), sz.Height + LogicalToDeviceUnits(8));
    }

    // TV1: vẽ viên bo tròn và chữ căn giữa.
    protected override void OnPaint(PaintEventArgs e)
    {
        var t = ShopTheme.Current; var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = ShopTheme.BoGoc(r, Height / 2)) using (var b = new SolidBrush(t.SurfaceAlt)) g.FillPath(b, p);
        TextRenderer.DrawText(g, Text, Chu, r, t.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

// TV1: danh sách dòng giỏ hàng là vùng cuộn duy nhất: lưới một cột lấp đầy chỗ còn lại, mỗi dòng cao như dòng sản phẩm của panel chi tiết đơn.
internal sealed class LuoiGioPOS : DataGridView
{
    private readonly Label gioTrong;

    // TV1: tạo lưới một cột để vẽ mỗi sản phẩm thành một dòng.
    internal LuoiGioPOS()
    {
        Dock = DockStyle.Fill;
        ReadOnly = true;
        AutoGenerateColumns = false;
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        AllowUserToResizeRows = false;
        RowHeadersVisible = false;
        ColumnHeadersVisible = false;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        MultiSelect = false;
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        ScrollBars = ScrollBars.Vertical;
        AccessibleName = "Giỏ hàng";
        BorderStyle = BorderStyle.None;
        CellBorderStyle = DataGridViewCellBorderStyle.None;
        Columns.Add(new DataGridViewTextBoxColumn { Name = nameof(DongPOS.TenSP), DataPropertyName = nameof(DongPOS.TenSP), SortMode = DataGridViewColumnSortMode.NotSortable });
        gioTrong = new Label { Dock = DockStyle.Fill, Text = "Giỏ trống — bấm vào thẻ sản phẩm để thêm", TextAlign = ContentAlignment.MiddleCenter };
        Controls.Add(gioTrong);
        ToMau();
    }

    private TextBox? oSoLuong;

    // Người dùng gõ xong số lượng (đã là số nguyên >= 0; 0 nghĩa là bỏ dòng).
    internal event Action<DongPOS, int>? NhapSoLuong;

    // Mở ô nhập đè lên số lượng của dòng: Enter hoặc bấm ra ngoài để nhận, Esc để hủy.
    internal void MoNhapSoLuong(int dong)
    {
        DongONhap(false);
        if (dong < 0 || dong >= Rows.Count || Rows[dong].DataBoundItem is not DongPOS d) return;
        CurrentCell = Rows[dong].Cells[0];
        var cell = GetCellDisplayRectangle(0, dong, false);
        VeGioPOS.VungDong v;
        using (var g = CreateGraphics()) v = VeGioPOS.BoCuc(g, LogicalToDeviceUnits, cell, d.GiamGia > 0);
        var o = new TextBox
        {
            Text = d.SoLuong.ToString(), MaxLength = 6, TextAlign = HorizontalAlignment.Center,
            BorderStyle = BorderStyle.FixedSingle, Font = ShopTheme.Face("Segoe UI Semibold", 9.5f),
            AccessibleName = "Số lượng"
        };
        o.SetBounds(v.So.X, v.So.Y + (v.So.Height - o.PreferredHeight) / 2, v.So.Width, o.PreferredHeight);
        o.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar)) e.Handled = true; };
        o.Tag = d;
        o.LostFocus += (_, _) => DongONhap(true);
        oSoLuong = o;
        Controls.Add(o);
        o.BringToFront();
        o.Focus();
        o.SelectAll();
    }

    // Đóng ô nhập; nhan=true thì báo số mới nếu hợp lệ và khác số cũ.
    private void DongONhap(bool nhan)
    {
        if (oSoLuong is not { Tag: DongPOS d } o) return;
        oSoLuong = null;
        string chu = o.Text;
        Controls.Remove(o);
        o.Dispose();
        if (nhan && int.TryParse(chu, out int so) && so >= 0 && so != d.SoLuong) NhapSoLuong?.Invoke(d, so);
    }

    // Lưới giành Enter/Esc trước ô nhập con nên phải bắt ở đây.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (oSoLuong != null && keyData is Keys.Enter or Keys.Escape)
        {
            DongONhap(keyData == Keys.Enter);
            Focus();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Cuộn giỏ thì ô nhập lệch dòng nên nhận số rồi đóng.
    protected override void OnScroll(ScrollEventArgs e)
    {
        base.OnScroll(e);
        DongONhap(true);
    }

    // TV1: cập nhật màu giỏ khi áp dụng giao diện chung.
    internal void ToMau()
    {
        var t = ShopTheme.Current;
        BackgroundColor = DefaultCellStyle.BackColor = DefaultCellStyle.SelectionBackColor = gioTrong.BackColor = t.Surface;
        DefaultCellStyle.ForeColor = DefaultCellStyle.SelectionForeColor = t.Ink;
        gioTrong.ForeColor = t.Muted;
    }

    // TV1: đo dòng khi lưới đã có handle và DPI của cửa sổ.
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DoDong();
    }

    // TV1: cập nhật chiều cao dòng khi số dòng hoặc dữ liệu liên kết thay đổi.
    protected override void OnDataBindingComplete(DataGridViewBindingCompleteEventArgs e)
    {
        base.OnDataBindingComplete(e);
        DoDong();
    }

    // TV1: đo lại sau khi cửa sổ chuyển sang màn hình có DPI khác.
    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        DoDong();
    }

    // TV1: dùng Graphics của lưới để đo dòng theo DPI đang hiển thị.
    private void DoDong()
    {
        if (!IsHandleCreated || Disposing || IsDisposed) return;
        using var g = CreateGraphics();
        CapNhatChieuCao(g, LogicalToDeviceUnits);
    }

    // TV1: cập nhật chiều cao dòng mẫu và các dòng hiện có; lưới tự cuộn khi hết chỗ.
    internal void CapNhatChieuCao(Graphics g, Func<int, int> s)
    {
        int cao = VeGioPOS.BoCuc(g, s, new Rectangle(0, 0, Width, 0)).Cao;
        RowTemplate.Height = cao;
        foreach (DataGridViewRow row in Rows) row.Height = cao;
        gioTrong.Visible = RowCount == 0;
        Invalidate();
    }

    // TV1: vẽ sản phẩm trong biên ô và vùng đang hiển thị khi cuộn.
    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e);
        if (e.Handled || e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics is not Graphics g ||
            Rows[e.RowIndex].DataBoundItem is not DongPOS dong) return;

        e.PaintBackground(e.CellBounds, false);
        var trangThai = g.Save();
        g.IntersectClip(Rectangle.Intersect(e.CellBounds, e.ClipBounds));
        VeGioPOS.Ve(g, LogicalToDeviceUnits, e.CellBounds, dong);
        g.Restore(trangThai);
        e.Handled = true;
    }
}

// TV1: vẽ một dòng giỏ hàng gọn (~50px): ô icon pastel nhỏ; dòng 1 tên + thành tiền; dòng 2 "Mã · đơn giá" + nhãn giảm %, bộ −/+ nhỏ và nút xóa
internal static class VeGioPOS
{
    private static readonly Font TenFont = ShopTheme.Face("Segoe UI Semibold", 9.5f);
    private static readonly Font GiaFont = ShopTheme.Face("Segoe UI", 9f);
    private static readonly Font GiamFont = ShopTheme.Face("Segoe UI Semibold", 8f);
    private static readonly Font TongFont = ShopTheme.Face("Segoe UI", 10f, FontStyle.Bold);
    private const TextFormatFlags Chu = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
        TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping;

    internal readonly record struct VungDong(Rectangle Anh, Rectangle Ten, Rectangle Gia, Rectangle Giam,
        Rectangle Tong, Rectangle Tru, Rectangle Cong, Rectangle Xoa, Rectangle So, int Cao);

    // TV1: dùng cùng vùng nội dung cho phép đo chiều cao, vẽ và bấm chuột; coGiam=false thì nhường chỗ nhãn giảm % cho dòng "Mã · giá".
    internal static VungDong BoCuc(Graphics g, Func<int, int> s, Rectangle cell, bool coGiam = true, string? chuTong = null)
    {
        // TV1: lấy chiều cao chữ theo ngữ cảnh GDI và DPI của Graphics.
        int CaoChu(Font f) => Math.Max(LuoiTrang.CaoChu(g, f), (int)Math.Ceiling(f.GetHeight(g)));
        int o = s(32), nut = s(22), canTren = s(5), canDuoi = s(5);
        int caoTen = CaoChu(TenFont);
        int cao = canTren + caoTen + s(1) + nut + canDuoi;
        int phai = cell.Right - s(2), y1 = cell.Y + canTren, y2 = y1 + caoTen + s(1);
        var anh = new Rectangle(cell.X + s(2), cell.Y + (cao - o) / 2, o, o);
        int x = anh.Right + s(10);
        var xoa = new Rectangle(phai - nut, y2, nut, nut);
        var cong = new Rectangle(xoa.X - s(4) - nut, y2, nut, nut);
        var so = new Rectangle(cong.X - s(40), y2, s(40), nut);
        var tru = new Rectangle(so.X - nut, y2, nut, nut);
        int rongTong = Math.Min(chuTong == null ? s(96) : TextRenderer.MeasureText(g, chuTong, TongFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + s(4), Math.Max(0, phai - x));
        var tong = new Rectangle(phai - rongTong, y1, rongTong, caoTen);
        var ten = new Rectangle(x, y1, Math.Max(0, tong.X - s(6) - x), caoTen);
        int vung = Math.Max(0, tru.X - s(6) - x), rongGiam = coGiam ? Math.Min(s(48), vung) : 0;
        var gia = new Rectangle(x, y2, Math.Max(0, vung - rongGiam), nut);
        var giam = new Rectangle(gia.Right, y2, rongGiam, nut);
        return new VungDong(anh, ten, gia, giam, tong, tru, cong, xoa, so, cao);
    }

    // TV1: vẽ dòng sản phẩm theo các vùng đã đo, gồm "Mã · giá", nhãn giảm nếu có, số lượng, thành tiền và nút xóa.
    public static void Ve(Graphics g, Func<int, int> s, Rectangle cell, DongPOS d)
    {
        var t = ShopTheme.Current;
        var tien = DinhDang.Tien(d.ThanhTien > 0 ? d.ThanhTien : d.SoLuong * d.DonGia);
        var v = BoCuc(g, s, cell, d.GiamGia > 0, tien);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        VeChung.AnhGiuCho(g, v.Anh, d.MaSP, s(7));
        var khung = Rectangle.FromLTRB(v.Tru.X, v.Tru.Y, v.Cong.Right, v.Cong.Bottom);
        using (var p = ShopTheme.BoGoc(khung, s(6)))
        using (var b = new SolidBrush(t.Surface)) g.FillPath(b, p);
        using (var p = ShopTheme.BoGoc(khung, s(6)))
        using (var pen = new Pen(t.Line)) g.DrawPath(pen, p);
        var cf = Chu | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(g, "\uE738", ShopTheme.IconFace(8f), v.Tru, t.Ink, cf);
        TextRenderer.DrawText(g, "\uE710", ShopTheme.IconFace(8f), v.Cong, t.Ink, cf);
        TextRenderer.DrawText(g, d.SoLuong.ToString(), TenFont, v.So, t.Ink, cf);
        TextRenderer.DrawText(g, "\uE74D", ShopTheme.IconFace(10f), v.Xoa, t.Muted, cf);

        var gia = $"Mã {d.MaSP} · {DinhDang.Tien(d.DonGia)}";
        if (v.Ten.Width > 0) TextRenderer.DrawText(g, d.TenSP, TenFont, v.Ten, t.Ink, Chu);
        if (v.Gia.Width > 0) TextRenderer.DrawText(g, gia, GiaFont, v.Gia, t.Muted, Chu | TextFormatFlags.VerticalCenter);
        if (d.GiamGia > 0 && v.Giam.Width > s(15))
        {
            var nhan = $"−{d.GiamGia:0.##}%";
            var flagDo = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine; // đo không kèm EndEllipsis (đo với Size.Empty + EndEllipsis trả bề rộng gần 0)
            int rong = Math.Min(v.Giam.Width, TextRenderer.MeasureText(g, nhan, GiamFont, Size.Empty, flagDo).Width + s(12));
            int tg = TextRenderer.MeasureText(g, gia, GiaFont, Size.Empty, flagDo).Width;
            int cao = s(16);
            var br = new Rectangle(Math.Min(v.Gia.X + tg + s(6), v.Giam.Right - rong), v.Giam.Y + (v.Giam.Height - cao) / 2, rong, cao);
            using (var p = ShopTheme.BoGoc(br, br.Height / 2))
            using (var b = new SolidBrush(t.DangerBg)) g.FillPath(b, p);
            TextRenderer.DrawText(g, nhan, GiamFont, br, t.Danger, Chu | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        TextRenderer.DrawText(g, tien, TongFont, v.Tong, t.Ink, Chu | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        using var vach = new Pen(t.Line);
        g.DrawLine(vach, v.Ten.X, cell.Bottom - 1, cell.Right, cell.Bottom - 1);
    }
}
