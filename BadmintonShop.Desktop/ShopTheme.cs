using System.Globalization;
using System.Runtime.CompilerServices;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

internal interface IUnsavedWork { bool HasUnsavedWork { get; } }

internal static class ShopTheme
{
    // TV1: giao diện của app; các thuộc tính màu (Green, Background...) đọc từ đây nên form không phải sửa.
    public static ThemeDef Current => ThemeCatalog.Sach;
    public static Color Green => Current.Accent;
    public static Color Accent => Current.Accent;
    public static Color Background => Current.Bg;
    public static Color Ink => Current.Ink;
    public static Color Muted => Current.Muted;
    public static Color Line => Current.Line;
    public static Color Surface => Current.Surface;
    public static Color SurfaceAlt => Current.SurfaceAlt;
    public static Color Danger => Current.Danger;
    public static Color DangerBg => Current.DangerBg;
    public static Color Warn => Current.Warn;
    public static Color WarnBg => Current.WarnBg;
    public static Color AccentSoft => Current.AccentSoft;
    public static readonly Brush InkBrush = new SolidBrush(ThemeCatalog.Sach.Ink);
    public static readonly Brush MutedBrush = new SolidBrush(ThemeCatalog.Sach.Muted);
    public static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private sealed class LoadState { public bool Busy; public bool Closed; public Label? Status; }
    private static readonly ConditionalWeakTable<Form, LoadState> States = new();
    public static bool IsBusy(Form form) => States.TryGetValue(form, out var state) && state.Busy;

    private static readonly Dictionary<string, Font> fonts = new();
    // TV1: phông dùng chung, cache để không rò GDI
    public static Font Face(string family, float size, FontStyle style = FontStyle.Regular)
    {
        var key = $"{family}|{size}|{(int)style}";
        if (!fonts.TryGetValue(key, out var f)) fonts[key] = f = new Font(family, size, style);
        return f;
    }
    public static Font TitleFace(float size) => Face(Current.TitleFont, size, FontStyle.Bold);
    // Phông biểu tượng: Segoe Fluent Icons (Windows 11, nét mảnh như bản thiết kế), thiếu thì MDL2 cùng mã ký tự
    public static readonly string IconFamily = FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    public static Font IconFace(float size) => Face(IconFamily, size);

    // ---- Nhận vai trò màu của một control rồi gán lại theo giao diện ----
    private enum Role { None, Bg, Surface, SurfaceAlt, Line, Accent, AccentSoft, Ink, Muted, Danger, Warn, OnAccent, DangerBg, WarnBg }
    private static readonly Dictionary<int, Role> backRoles = BuildBackRoles(), foreRoles = BuildForeRoles();
    // TV1: bảng nhận vai trò màu nền (màu giao diện + màu cũ trong code)
    private static Dictionary<int, Role> BuildBackRoles()
    {
        var d = new Dictionary<int, Role> { [Color.White.ToArgb()] = Role.Surface, [Color.FromArgb(240, 240, 240).ToArgb()] = Role.Bg, [Color.FromArgb(248, 251, 249).ToArgb()] = Role.SurfaceAlt };
        var t = Current;
        d[t.Bg.ToArgb()] = Role.Bg; d[t.Surface.ToArgb()] = Role.Surface; d[t.SurfaceAlt.ToArgb()] = Role.SurfaceAlt; d[t.Line.ToArgb()] = Role.Line;
        d[t.Accent.ToArgb()] = Role.Accent; d[t.AccentSoft.ToArgb()] = Role.AccentSoft; d[t.DangerBg.ToArgb()] = Role.DangerBg; d[t.WarnBg.ToArgb()] = Role.WarnBg;
        return d;
    }
    // TV1: bảng nhận vai trò màu chữ (màu giao diện + màu cũ trong code)
    private static Dictionary<int, Role> BuildForeRoles()
    {
        var d = new Dictionary<int, Role>
        {
            [Color.Black.ToArgb()] = Role.Ink, [Color.DimGray.ToArgb()] = Role.Muted, [Color.Gray.ToArgb()] = Role.Muted,
            [Color.Firebrick.ToArgb()] = Role.Danger, [Color.DarkRed.ToArgb()] = Role.Danger, [Color.SeaGreen.ToArgb()] = Role.Accent,
            [Color.FromArgb(35, 100, 75).ToArgb()] = Role.Accent, [Color.White.ToArgb()] = Role.OnAccent, [Color.FromArgb(155, 96, 10).ToArgb()] = Role.Warn,
        };
        var t = Current;
        d[t.Ink.ToArgb()] = Role.Ink; d[t.Muted.ToArgb()] = Role.Muted; d[t.Accent.ToArgb()] = Role.Accent;
        d[t.Danger.ToArgb()] = Role.Danger; d[t.Warn.ToArgb()] = Role.Warn; d[t.OnAccent.ToArgb()] = Role.OnAccent;
        return d;
    }
    // TV1: đổi vai trò màu thành màu của giao diện
    private static Color Of(Role r) => r switch
    {
        Role.Bg => Current.Bg, Role.Surface => Current.Surface, Role.SurfaceAlt => Current.SurfaceAlt, Role.Line => Current.Line,
        Role.Accent => Current.Accent, Role.AccentSoft => Current.AccentSoft, Role.Ink => Current.Ink, Role.Muted => Current.Muted,
        Role.Danger => Current.Danger, Role.Warn => Current.Warn, Role.OnAccent => Current.OnAccent, Role.DangerBg => Current.DangerBg, Role.WarnBg => Current.WarnBg, _ => Color.Empty
    };

    // TV1: áp giao diện lên form/control và toàn bộ con; gọi lại được nhiều lần
    public static void Apply(Control root)
    {
        if (root is Form tracked) LifecycleDiagnostics.Track(tracked);
        if (root is Form f)
        {
            if (f.Font.Name != "Segoe UI" || f.Font.Size != 10) f.Font = new Font("Segoe UI", 10);
            f.BackColor = Current.Bg; f.ForeColor = Current.Ink;
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Font;
            ChuONhap.Gan(f);
        }
        else Paint(root);
        Walk(root);
    }
    // TV1: duyệt cây control để tô lại từng phần tử
    private static void Walk(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            Paint(c);
            if (c is DataGridView) continue;
            if (c.HasChildren) Walk(c);
            if (c is FlowLayoutPanel flow) CanDeuHangNut(flow);
        }
    }

    public const int CaoNut = 38, RongNutToiThieu = 112;
    // Thanh công cụ có nút: mọi nút cùng cỡ, ô nhập/nhãn cùng font và canh giữa theo chiều dọc với nút
    private static void CanDeuHangNut(FlowLayoutPanel flow)
    {
        if (!flow.Controls.OfType<Button>().Any()) return;
        foreach (Control c in flow.Controls)
        {
            if (c is Button b) { if (b.AutoSize) { b.Margin = new Padding(4); b.Height = Math.Max(b.Height, CaoNut); } continue; }
            bool field = c is TextBox { Multiline: false } or NumericUpDown or DateTimePicker or ComboBox;
            if (!field && c is not Label { AutoSize: true }) continue;
                        int h = c.PreferredSize.Height;
            c.Margin = new Padding(4, 4 + Math.Max(0, (CaoNut - h) / 2), 4, 4);
        }
    }
    // TV1: tô một control theo loại và vai trò màu hiện có
    private static void Paint(Control c)
    {
        // Mọi chữ tối thiểu cỡ 10 (giữ nguyên kiểu đậm/nghiêng và các tiêu đề cỡ lớn hơn)
        if (c is not DataGridView && c.Font.Size < 10)
            c.Font = new Font("Segoe UI", 10, c.Font.Style);
        switch (c)
        {
            case Button b: StyleButton(b); return;
            case LuoiGioPOS gio: gio.ToMau(); return;
            case DataGridView g: StyleGrid(g); return;
            case TextBoxBase t when t.Parent is OTimKiem or ONhap: t.BackColor = Current.Surface; t.ForeColor = Current.Ink; return;
            case TextBoxBase t: t.BorderStyle = BorderStyle.FixedSingle; t.BackColor = Current.Field; t.ForeColor = Current.Ink; return;
            case ComboBox cb: StyleCombo(cb); return;
            case TabControl tab: StyleTabs(tab); break;
            case TabPage tp: tp.UseVisualStyleBackColor = false; tp.BackColor = Current.Surface; return;
            case NumericUpDown n: n.BackColor = Current.Field; n.ForeColor = Current.Ink; return;
            case DateTimePicker d: d.CalendarMonthBackground = Current.Field; d.CalendarForeColor = Current.Ink; d.CalendarTitleBackColor = Current.Accent; d.CalendarTitleForeColor = Current.OnAccent; return;
            case ListBox or ListView or TreeView: c.BackColor = Current.Field; c.ForeColor = Current.Ink; return;
            case BieuDoCot or BieuDoThuChi or BieuDoTopKy or BieuDoNhiet: c.BackColor = Current.Surface; c.Invalidate(); return;
        }
        var back = backRoles.GetValueOrDefault(c.BackColor.ToArgb());
        if (back != Role.None) c.BackColor = Of(back);
        var fore = foreRoles.GetValueOrDefault(c.ForeColor.ToArgb());
        if (fore == Role.OnAccent) { if (back == Role.Accent) c.ForeColor = Current.OnAccent; }
        else if (fore != Role.None) c.ForeColor = Of(fore);
    }

    private static readonly ConditionalWeakTable<ComboBox, object> combos = new();
    // TV1: ô chọn tự vẽ để hộp và danh sách thả xuống theo màu giao diện (ô nhập tay giữ kiểu hệ thống)
    private static void StyleCombo(ComboBox cb)
    {
        cb.FlatStyle = cb.DropDownStyle == ComboBoxStyle.DropDownList ? FlatStyle.Flat : FlatStyle.Standard; cb.BackColor = Current.Field; cb.ForeColor = Current.Ink;
        if (cb.DropDownStyle != ComboBoxStyle.DropDownList || combos.TryGetValue(cb, out _)) { cb.Invalidate(); return; }
        combos.Add(cb, new object());
        cb.DrawMode = DrawMode.OwnerDrawFixed;
        cb.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var t = Current; bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var bg = new SolidBrush(hot ? t.AccentSoft : t.Field)) e.Graphics.FillRectangle(bg, e.Bounds);
            TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, new Rectangle(e.Bounds.X + 2, e.Bounds.Y, e.Bounds.Width - 2, e.Bounds.Height), hot ? t.Accent : t.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        };
    }

    private static readonly ConditionalWeakTable<TabControl, object> tabbed = new();
    // TV1: tab tự vẽ theo màu giao diện
    private static void StyleTabs(TabControl tab)
    {
        if (tabbed.TryGetValue(tab, out _)) { tab.Invalidate(); return; }
        tabbed.Add(tab, new object());
        tab.DrawMode = TabDrawMode.OwnerDrawFixed; tab.Appearance = TabAppearance.FlatButtons;
        tab.DrawItem += (_, e) =>
        {
            var t = Current; bool sel = e.Index == tab.SelectedIndex;
            using (var bg = new SolidBrush(sel ? t.Surface : t.Bg)) e.Graphics.FillRectangle(bg, e.Bounds);
            TextRenderer.DrawText(e.Graphics, tab.TabPages[e.Index].Text, tab.Font, e.Bounds, sel ? t.Accent : t.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (sel) { using var line = new SolidBrush(t.Accent); e.Graphics.FillRectangle(line, e.Bounds.X, e.Bounds.Y, e.Bounds.Width, 3); }
        };
    }

    // ---- Nút bo góc theo bản thiết kế ----
    public enum KieuNut { TuDong, Chinh, Phu, Nguy, Nhat, Chu }
    private sealed class NutInfo { public KieuNut Kieu; public string? Icon; public Size? CoDinh; }
    private static readonly ConditionalWeakTable<Button, NutInfo> nutInfo = new();

    // TV1: đặt kiểu và biểu tượng (mã ký tự Segoe Fluent/MDL2) cho một nút; trả lại chính nút để viết gọn
    public static T Nut<T>(T b, KieuNut kieu, string? icon = null, Size? coDinh = null) where T : Button
    {
        var info = nutInfo.GetOrCreateValue(b); info.Kieu = kieu; info.Icon = icon; info.CoDinh = coDinh;
        StyleButton(b); return b;
    }

    // Kiểu tự đoán theo chữ trên nút khi form chưa đặt kiểu riêng (giữ quy ước cũ của nhóm)
    private static KieuNut KieuCua(Button b)
    {
        if (nutInfo.TryGetValue(b, out var info) && info.Kieu != KieuNut.TuDong) return info.Kieu;
        bool primary = b.Text.StartsWith("Thêm") || b.Text.StartsWith("Lưu") || b.Text.StartsWith("Thanh toán") || b.Text.StartsWith("Xem báo cáo") || b.Text == "Xác nhận";
        bool danger = b.Text.StartsWith("Xóa") || b.Text.StartsWith("Hủy") || b.Text.StartsWith("Ngừng");
        return primary ? KieuNut.Chinh : danger ? KieuNut.Nguy : KieuNut.Phu;
    }

    // TV1: kiểu nút theo ý nghĩa (chính / nguy hiểm / phụ); nút tự vẽ bo góc nên mọi form cùng một kiểu
    public static void StyleButton(Button b)
    {
        var t = Current;
        b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = b.FlatAppearance.MouseDownBackColor = Color.Transparent;
        b.BackColor = t.Surface; b.ForeColor = KieuCua(b) == KieuNut.Chinh ? t.OnAccent : t.Ink; b.Cursor = Cursors.Hand;
        b.Font = Face("Segoe UI Semibold", 10);
        bool coIcon = nutInfo.TryGetValue(b, out var info) && info.Icon != null;
        b.Padding = new Padding(coIcon ? 34 : 12, 5, 12, 5);
        if (info?.CoDinh is Size co) { b.AutoSize = false; b.MinimumSize = Size.Empty; b.Padding = new Padding(2); b.Size = co; }
        else
        {
            b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowOnly;
            b.MinimumSize = new Size(info == null && (b.Parent is FlowLayoutPanel || b.Parent == null) ? Math.Max(b.MinimumSize.Width, RongNutToiThieu) : b.MinimumSize.Width, CaoNut);
        }
        if (!nutDaVe.TryGetValue(b, out _)) { nutDaVe.Add(b, new object()); b.Paint += VeNut; b.MouseEnter += (_, _) => b.Invalidate(); b.MouseLeave += (_, _) => b.Invalidate(); b.EnabledChanged += (_, _) => b.Invalidate(); }
    }

    private static readonly ConditionalWeakTable<Button, object> nutDaVe = new();

    // Màu nền của chỗ đặt nút (để góc bo hòa vào nền)
    private static Color NenCha(Control c)
    {
        for (var p = c.Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor;
        return Current.Bg;
    }

    // TV1: vẽ nút bo góc: nền, viền, biểu tượng và chữ; trạng thái rê chuột / nhấn / vô hiệu
    private static void VeNut(object? sender, PaintEventArgs e)
    {
        if (sender is not Button b) return;
        var t = Current; var g = e.Graphics; var kieu = KieuCua(b);
        bool hot = b.Enabled && b.ClientRectangle.Contains(b.PointToClient(Cursor.Position));
        bool down = hot && (Control.MouseButtons & MouseButtons.Left) != 0;
        var nen = NenCha(b);
        Color fill, line, ink;
        switch (kieu)
        {
            case KieuNut.Chinh: fill = down ? t.AccentDown : hot ? t.AccentHover : t.Accent; line = fill; ink = t.OnAccent; break;
            case KieuNut.Nguy: fill = hot ? t.DangerBg : t.Surface; line = Color.FromArgb(248, 180, 180); ink = t.Danger; break;
            case KieuNut.Nhat: fill = hot ? Color.FromArgb(222, 232, 248) : t.AccentSoft; line = fill; ink = t.Accent; break;
            case KieuNut.Chu: fill = hot ? t.AccentSoft : nen; line = fill; ink = t.Accent; break;
            default: fill = down ? t.Line : hot ? t.SurfaceAlt : t.Surface; line = t.Line; ink = t.Ink; break;
        }
        if (!b.Enabled) { fill = Tron(fill, nen, 0.45f); line = Tron(line, nen, 0.45f); ink = Tron(ink, fill, 0.45f); }
        g.Clear(nen);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
        int ban = b.LogicalToDeviceUnits(8);
        using (var path = BoGoc(r, ban)) using (var br = new SolidBrush(fill)) g.FillPath(br, path);
        using (var path = BoGoc(r, ban)) using (var pen = new Pen(line)) g.DrawPath(pen, path);
        if (b.Focused) { using var path = BoGoc(Rectangle.Inflate(r, -2, -2), ban); using var pen = new Pen(Color.FromArgb(120, t.Accent), 2); g.DrawPath(pen, path); }
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        string? icon = nutInfo.TryGetValue(b, out var info) ? info.Icon : null;
        var iconFont = IconFace(11.5f);
        int iw = icon == null ? 0 : b.LogicalToDeviceUnits(16), gap = icon == null || b.Text.Length == 0 ? 0 : b.LogicalToDeviceUnits(10);
        int tw = TextRenderer.MeasureText(g, b.Text, b.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        int total = iw + gap + tw;
        int x = b.TextAlign is ContentAlignment.MiddleLeft or ContentAlignment.TopLeft or ContentAlignment.BottomLeft ? b.LogicalToDeviceUnits(14) : Math.Max(4, (b.Width - total) / 2);
        if (icon != null) TextRenderer.DrawText(g, icon, iconFont, new Rectangle(x, 0, iw, b.Height), ink, flags | TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g, b.Text, b.Font, new Rectangle(x + iw + gap, 0, Math.Max(0, b.Width - x - iw - gap - 4), b.Height), ink, flags);
    }

    public static Color Tron(Color a, Color b, float veB) => Color.FromArgb((int)(a.R + (b.R - a.R) * veB), (int)(a.G + (b.G - a.G) * veB), (int)(a.B + (b.B - a.B) * veB));

    // TV1: kiểu bảng dữ liệu; chỉnh tại chỗ nên không mất định dạng cột của form
    public static void StyleGrid(DataGridView g)
    {
        var t = Current;
        g.BorderStyle = BorderStyle.None; g.BackgroundColor = t.Surface;
        g.EnableHeadersVisualStyles = false; g.GridColor = t.Line;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        var h = g.ColumnHeadersDefaultCellStyle;
        h.BackColor = t.HeadBg; h.ForeColor = t.HeadInk; h.SelectionBackColor = t.HeadBg; h.SelectionForeColor = t.HeadInk;
        h.WrapMode = DataGridViewTriState.True; h.Font = Face("Segoe UI Semibold", 10); h.Padding = new Padding(10, 8, 6, 8);
        var d = g.DefaultCellStyle;
        d.BackColor = t.Surface; d.ForeColor = t.Ink; d.SelectionBackColor = t.AccentSoft; d.SelectionForeColor = t.Ink;
        d.Padding = new Padding(10, 5, 6, 5); d.FormatProvider = Vietnamese; d.WrapMode = DataGridViewTriState.True;
        g.AlternatingRowsDefaultCellStyle.BackColor = t.Surface;
        g.RowTemplate.Height = t.RowHeight; g.RowTemplate.MinimumHeight = t.RowHeight - 2;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        if (!luoiCoHuyHieu.TryGetValue(g, out _)) { luoiCoHuyHieu.Add(g, new object()); g.CellPainting += VeHuyHieuTrangThai; }
    }

    // ---- Huy hiệu trạng thái (viên tròn có chấm màu) cho mọi cột "Trạng thái" ----
    private static readonly ConditionalWeakTable<DataGridView, object> luoiCoHuyHieu = new();
    private static readonly Color Cam = Color.FromArgb(194, 65, 12), CamNen = Color.FromArgb(255, 241, 230),
        Xanh = Color.FromArgb(29, 78, 216), XanhNen = Color.FromArgb(232, 240, 254),
        Tim = Color.FromArgb(109, 40, 217), TimNen = Color.FromArgb(241, 236, 254),
        La = Color.FromArgb(21, 128, 61), LaNen = Color.FromArgb(232, 247, 238),
        Do = Color.FromArgb(200, 30, 30), DoNen = Color.FromArgb(254, 236, 236),
        Xam = Color.FromArgb(71, 85, 105), XamNen = Color.FromArgb(241, 245, 249);

    // Màu chữ và màu nền của một giá trị trạng thái; null = không phải trạng thái đã biết (vẽ như chữ thường)
    public static (Color Chu, Color Nen)? MauTrangThai(string? s) => s?.Trim() switch
    {
        "Chờ xác nhận" or "Chờ duyệt" or "Sắp hết" or "Sắp diễn ra" or "Chưa bắt đầu" => (Cam, CamNen),
        "Đã xác nhận" or "Đang xử lý" => (Xanh, XanhNen),
        "Đang giao" => (Tim, TimNen),
        "Hoàn thành" or "Đang bán" or "Đã duyệt" or "Đang áp dụng" or "Đang hoạt động" or "Hoạt động" or "Đã nhập" or "Đã nhập kho" => (La, LaNen),
        "Đã hủy" or "Hết hàng" or "Từ chối" or "Đã từ chối" or "Bị khóa" or "Đã khóa" => (Do, DoNen),
        "Ngừng bán" or "Đã ẩn" or "Hết hạn" or "Đã kết thúc" or "Ngừng áp dụng" or "Nghỉ việc" or "Ngừng hoạt động" => (Xam, XamNen),
        _ => null
    };

    // TV1: vẽ ô trạng thái thành huy hiệu; chỉ áp cho cột có tên/thuộc tính chứa "TrangThai" để không đụng cột khác
    private static void VeHuyHieuTrangThai(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (sender is not DataGridView g || e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null) return;
        var col = g.Columns[e.ColumnIndex];
        if (!(col.Name.Contains("TrangThai", StringComparison.OrdinalIgnoreCase) || (col.DataPropertyName ?? "").Contains("TrangThai", StringComparison.OrdinalIgnoreCase))) return;
        var text = Convert.ToString(e.FormattedValue);
        if (MauTrangThai(text) is not var (chu, nen)) return;
        e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
        var gr = e.Graphics; var font = Face("Segoe UI Semibold", 9.5f);
        var sz = TextRenderer.MeasureText(gr, text, font, Size.Empty, TextFormatFlags.NoPadding);
        int h = sz.Height + 8, w = sz.Width + 30, x = e.CellBounds.X + 8, y = e.CellBounds.Y + (e.CellBounds.Height - h) / 2;
        w = Math.Min(w, e.CellBounds.Width - 12);
        gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var path = BoGoc(new Rectangle(x, y, w, h), h / 2)) using (var b = new SolidBrush(nen)) gr.FillPath(b, path);
        using (var dot = new SolidBrush(chu)) gr.FillEllipse(dot, x + 10, y + h / 2 - 3, 6, 6);
        TextRenderer.DrawText(gr, text, font, new Rectangle(x + 21, y, w - 25, h), chu, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        e.Handled = true;
    }

    // TV1: hình chữ nhật bo góc dùng chung (thẻ, huy hiệu, nút)
    public static System.Drawing.Drawing2D.GraphicsPath BoGoc(Rectangle r, int ban)
    {
        var p = new System.Drawing.Drawing2D.GraphicsPath(); int d = Math.Max(1, Math.Min(ban * 2, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    public static Label Title(string text, int size = 17) => new() { Text = text, AutoSize = true, Font = TitleFace(size), ForeColor = Current.Accent, Margin = new Padding(4, 8, 4, 8) };

    // Use the destination control's thread, even if a caller has no WinForms SynchronizationContext.
    public static bool OnUi(Form form, Action action)
    {
        bool Ended()=>form.IsDisposed || form.Disposing || States.TryGetValue(form,out var state) && state.Closed;
        if(Ended() || !form.IsHandleCreated)return false;
        try
        {
            if(form.InvokeRequired)form.Invoke((Action)(()=> { if(!Ended())action(); }));
            else action();
            return !form.IsDisposed;
        }
        catch(InvalidOperationException ex) when(Ended() && !ex.Message.Contains("CreateHandle",StringComparison.OrdinalIgnoreCase))
        { LifecycleDiagnostics.Record(form.GetType().Name+" skipped callback after close");return false; }
    }

    // The repository runs off the UI thread. Inputs must be captured before calling this method.
    // Each screen serializes loads and remains mounted when hidden by navigation.
    // TV1: tải và gắn dữ liệu bất đồng bộ, cho phép màn cung cấp trạng thái snapshot
    public static async Task<bool> Load<T>(Form form, Func<T> query, Action<T> bind, Func<T, bool>? empty = null,
        Func<T, string>? status = null)
    {
        var state = States.GetOrCreateValue(form);
        if (state.Busy || state.Closed || form.IsDisposed || form.Disposing) return false;
        LifecycleDiagnostics.Record(form.GetType().Name+" load begin");
        state.Busy = true;
        if (state.Status == null)
        {
            LifecycleDiagnostics.Track(form);
            form.FormClosed+=(_,_)=>state.Closed=true;
            form.Disposed+=(_,_)=>state.Closed=true;
            state.Status = new Label { Dock = DockStyle.Bottom, Height = form.Font.Height + 14, Padding = new Padding(8, 4, 8, 4), BackColor = Background, ForeColor = Muted };
            form.Controls.Add(state.Status);
        }
        var controls = form.Controls.Cast<Control>().Where(c => c != state.Status).Select(c => (Control:c, c.Enabled)).ToArray();
        foreach (var item in controls) item.Control.Enabled = false;
        state.Status.ForeColor = Muted;
        state.Status.Text = "Đang tải dữ liệu…";
        try
        {
            var result = await Task.Run(query);
            if (form.IsDisposed) return false;
            return OnUi(form,()=> {
                bind(result);
                state.Status.Text = empty?.Invoke(result) == true ? "Chưa có dữ liệu phù hợp. Hãy thay đổi bộ lọc hoặc thêm dữ liệu."
                    : status?.Invoke(result) ?? $"Đã cập nhật lúc {DateTime.Now:HH:mm:ss}";
            });
        }
        catch (Exception ex)
        {
            OnUi(form,()=> { state.Status.ForeColor = Color.Firebrick; state.Status.Text = "Lỗi: " + LoiCsdl.ThongBao(ex.GetBaseException()).Replace("\r\n", " ").Replace("\n", " "); state.Status.AutoEllipsis = true; });
            return false;
        }
        finally
        {
            OnUi(form,()=> { foreach (var item in controls) if (!item.Control.IsDisposed) item.Control.Enabled = item.Enabled; });
            state.Busy = false;
            LifecycleDiagnostics.Record(form.GetType().Name+" load end closed="+state.Closed);
        }
    }
}
