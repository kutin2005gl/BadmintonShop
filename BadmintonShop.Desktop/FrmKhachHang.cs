using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

/// <summary>Danh sach khach hang: tim theo ten/SDT/email, xem so don + tong mua, khoa/mo khoa tai khoan.</summary>
public class FrmKhachHang : Form, ITrangCoTieuDe
{
    private const ChucNang Quyen = ChucNang.DonHangPOS;
    private readonly KhachHangRepository _repo = new();
    private readonly BoNhoPhien<int, DataTable> boNho = new(BoNhoPhien<int, DataTable>.ThoiHanMacDinh);
    private DataGridView luoi = null!;
    private OTimKiem tim = null!;
    private ChonMuc trangThai = null!, sapXep = null!;
    private Label tong = null!;
    private Label moTaLoc = null!;
    private FlowLayoutPanel dongLoc = null!;
    private DataTable? data;
    private Func<DataRow, bool>? locNangCao;
    private string tuKhoaDaTim = "";

    public string? PhuDe => data == null ? null
        : $"{data.Rows.Count:N0} khách hàng · {data.AsEnumerable().Count(r => r.Field<bool>("TrangThai")):N0} đang hoạt động";
    public IReadOnlyList<Control> NutTieuDe => [nutExcel];
    public event EventHandler? TieuDeDoi;

    private readonly Button nutExcel;

    public FrmKhachHang()
    {
        // TV1: nhập khách hàng mới từ file Excel (plan mục 4)
        nutExcel = ShopTheme.Nut(new Button { Text = "Nhập Excel" }, ShopTheme.KieuNut.Phu, "");
        nutExcel.Click += (_, _) => Sv4Ui.Chay(this, Quyen, () => { using var f = new FrmNhapKhachHangExcel(); f.ShowDialog(this); if (f.DaNhap) Nap(taiMoi: true); });
        InitializeComponent();
    }
    private int S(int v) => LogicalToDeviceUnits(v);

    // TV1: Khởi tạo lưới khách hàng, thanh lọc và dòng mô tả điều kiện.
    private void InitializeComponent()
    {
        Text = "Khách hàng";
        Size = new Size(1100, 700);
        MinimumSize = new Size(900, 540);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = ShopTheme.Background;
        Padding = new Padding(S(32), 0, S(28), S(16));

        tim = new OTimKiem("Tìm tên, SĐT hoặc email, rồi nhấn Enter") { Width = S(340) };
        tim.Hop.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Nap(); } };
        trangThai = new ChonMuc("Mọi trạng thái", "Hoạt động", "Đã khóa");
        sapXep = new ChonMuc("Mới nhất", "Mua nhiều tiền nhất", "Nhiều đơn nhất", "Tên A–Z");
        trangThai.DaChon += (_, _) => GanBoLoc();
        sapXep.DaChon += (_, _) => GanBoLoc();
        var loc = ShopTheme.Nut(new Button { Text = "Lọc nâng cao" }, ShopTheme.KieuNut.Phu, "\uE71C");
        loc.Click += (_, _) => MoLocNangCao();
        var taiLai = ShopTheme.Nut(new Button { Text = "Tải lại" }, ShopTheme.KieuNut.Nhat, "\uE72C");
        taiLai.Click += (_, _) => { tim.Hop.Clear(); Nap(taiMoi: true); };
        var thanhLoc = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = ShopTheme.Background, Padding = new Padding(0, S(4), 0, S(12)) };
        foreach (Control c in new Control[] { tim, trangThai, sapXep, loc, taiLai }) { c.Margin = new Padding(0, 0, S(10), S(6)); thanhLoc.Controls.Add(c); }

        moTaLoc = new Label { AutoSize = true, UseMnemonic = false, ForeColor = ShopTheme.Accent, Margin = new Padding(0, S(6), S(10), 0) };
        var boLoc = new LinkLabel { Text = "Bỏ lọc", AutoSize = true, LinkColor = ShopTheme.Danger, Margin = new Padding(0, S(6), 0, 0) };
        boLoc.LinkClicked += (_, _) => DatLocNangCao(null, "");
        dongLoc = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Visible = false, Padding = new Padding(0, 0, 0, S(10)) };
        dongLoc.SizeChanged += (_, _) => moTaLoc.MaximumSize = new Size(Math.Max(1, dongLoc.ClientSize.Width - S(90)), 0);
        dongLoc.Controls.AddRange([moTaLoc, boLoc]);

        luoi = LuoiTrang.Tao();
        luoi.Columns.Add(new DataGridViewTextBoxColumn { Name = "Them", ReadOnly = true });
        luoi.DataBindingComplete += (_, _) => DinhDangCot();
        luoi.CellPainting += VeO;
        luoi.CellClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && luoi.Columns[e.ColumnIndex].Name == "Them") MoMenu(e.RowIndex, e.ColumnIndex); };
        luoi.CellMouseEnter += (_, e) => luoi.Cursor = e.RowIndex >= 0 && e.ColumnIndex >= 0 && luoi.Columns[e.ColumnIndex].Name == "Them" ? Cursors.Hand : Cursors.Default;
        luoi.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            luoi.CurrentCell = luoi.Rows[e.RowIndex].Cells[e.ColumnIndex];
            MoMenu(e.RowIndex, e.ColumnIndex);
        };

        tong = new Label { Dock = DockStyle.Bottom, Height = S(40), BackColor = ShopTheme.Surface, ForeColor = ShopTheme.Muted, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(S(18), 0, 0, 0) };
        var theBang = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(1, S(6), 1, S(6)) };
        theBang.Controls.Add(luoi);
        theBang.Controls.Add(tong);
        Controls.Add(theBang);
        Controls.Add(dongLoc);
        Controls.Add(thanhLoc);
        ShopTheme.Apply(this);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (DesignMode || !QuyenForm.KiemTraKhiMo(this, Quyen)) return;
        Nap();
    }

    // TV1: Nạp toàn bộ khách từ cache phiên và cập nhật bộ lọc từ khóa.
    private async void Nap(bool taiMoi = false)
    {
        if (!QuyenForm.DuQuyen(Quyen)) return;
        var tuKhoa = tim.Hop.Text.Trim();
        var phamVi = $"{DbHelper.ConnectionString}|{PhienDangNhap.MaTK}|{PhienDangNhap.VaiTro}|{DbHelper.DauHieuDuLieu}";
        await ShopTheme.Load(this, () => boNho.Lay(0, phamVi, () => _repo.LayDanhSach(), taiMoi), dt =>
        {
            bool duLieuDoi = !ReferenceEquals(data, dt);
            data = dt;
            tuKhoaDaTim = tuKhoa;
            GanBoLoc();
            if (duLieuDoi) TieuDeDoi?.Invoke(this, EventArgs.Empty);
        }, dt => dt.Rows.Count == 0);
    }

    // TV1: Mở trình tạo điều kiện trên danh sách khách đã nạp.
    private void MoLocNangCao()
    {
        if (!QuyenForm.DuQuyen(Quyen)) return;
        if (data == null)
        {
            MessageBox.Show(this, "Hãy tải danh sách khách hàng trước.", "Bộ lọc khách hàng");
            return;
        }
        using var dialog = new FrmLocNangCaoKhachHang(data);
        if (dialog.ShowDialog(this) == DialogResult.OK) DatLocNangCao(dialog.KetQua, dialog.MoTa);
    }

    // TV1: Hiện hoặc bỏ bộ lọc nâng cao và áp dụng ngay trên dữ liệu đã nạp.
    private void DatLocNangCao(Func<DataRow, bool>? kiemTra, string moTa)
    {
        locNangCao = kiemTra;
        moTaLoc.Text = $"Bộ lọc nâng cao: {moTa}";
        dongLoc.Visible = kiemTra != null;
        // Qua Nap: kiểm lại quyền và dấu hiệu dữ liệu/TTL của cache (trùng thì không chạy SQL) trước khi hiện kết quả
        Nap();
    }

    // TV1: Kết hợp từ khóa, trạng thái và điều kiện nâng cao rồi sắp xếp trong bộ nhớ.
    private void GanBoLoc()
    {
        if (data == null) return;
        var ketQuaTim = data.AsEnumerable().Where(KhopTuKhoaDaTim).ToArray();
        var rows = ketQuaTim.Where(r => (trangThai.Chon == 0 || r.Field<bool>("TrangThai") == (trangThai.Chon == 1))
            && (locNangCao?.Invoke(r) ?? true));
        rows = sapXep.Chon switch
        {
            1 => rows.OrderByDescending(r => Convert.ToDecimal(r["TongMua"])),
            2 => rows.OrderByDescending(r => Convert.ToInt32(r["SoDon"])),
            3 => rows.OrderBy(r => r.Field<string>("HoTen"), StringComparer.Create(ShopTheme.Vietnamese, true)),
            _ => rows
        };
        var view = data.Clone();
        foreach (var r in rows) view.ImportRow(r);
        luoi.DataSource = view;
        DinhDangCot();
        luoi.ClearSelection();
        tong.Text = $"Hiển thị {view.Rows.Count:N0} khách hàng" + (view.Rows.Count < ketQuaTim.Length ? $" trên {ketQuaTim.Length:N0}" : "");
    }

    // TV1: Tìm từ khóa theo từng cột tên, số điện thoại hoặc email trong bộ nhớ.
    private bool KhopTuKhoaDaTim(DataRow dong)
        => tuKhoaDaTim.Length == 0
            || dong.Field<string>("HoTen")?.Contains(tuKhoaDaTim, StringComparison.CurrentCultureIgnoreCase) == true
            || dong.Field<string>("SDT")?.Contains(tuKhoaDaTim, StringComparison.CurrentCultureIgnoreCase) == true
            || dong.Field<string>("Email")?.Contains(tuKhoaDaTim, StringComparison.CurrentCultureIgnoreCase) == true;

    // TV1: Định dạng lưới khách hàng và ghi rõ phạm vi tổng mua.
    private void DinhDangCot()
    {
        LuoiTrang.DinhDang(luoi, 60,
            ("HoTen", "Khách hàng", 210, 190, false), ("SDT", "Điện thoại", 100, 114, false), ("DiaChi", "Địa chỉ", 170, 110, false),
            ("NgayDangKy", "Ngày đăng ký", 95, 122, false), ("SoDon", "Số đơn", 55, 76, true), ("TongMua", "Tổng mua", 100, 112, true),
            ("TrangThai", "Trạng thái", 105, 130, false), ("Them", "", 0, 44, false));
        if (luoi.Columns.Contains("NgayDangKy")) luoi.Columns["NgayDangKy"]!.DefaultCellStyle.Format = "dd/MM/yyyy";
        if (luoi.Columns.Contains("TongMua")) luoi.Columns["TongMua"]!.ToolTipText = "Tổng tiền các đơn đã hoàn thành";
    }

    // TV1: Vẽ ô khách hàng, tổng mua (gồm 0 đồng), trạng thái và menu.
    private void VeO(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null) return;
        var cot = luoi.Columns[e.ColumnIndex].Name;
        if (cot is not ("HoTen" or "TongMua" or "TrangThai" or "Them")) return;
        if (luoi.Rows[e.RowIndex].DataBoundItem is not DataRowView v) return;
        var r = v.Row; var t = ShopTheme.Current; var cb = e.CellBounds;
        var g = LuoiTrang.BatDau(luoi, e, cot == "HoTen");
        switch (cot)
        {
            case "HoTen":
            {
                var ten = r.Field<string>("HoTen")!;
                int d = S(38); var anh = new Rectangle(cb.X + S(16), cb.Y + (cb.Height - d) / 2, d, d);
                VeChung.AnhDaiDien(g, anh, ten);
                var f1 = ShopTheme.Face("Segoe UI Semibold", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9f);
                int x = anh.Right + S(12), w = cb.Right - x - S(6), y = cb.Y + (cb.Height - LuoiTrang.CaoChu(g, f1) - LuoiTrang.CaoChu(g, f2)) / 2;
                TextRenderer.DrawText(g, ten, f1, new Rectangle(x, y, w, LuoiTrang.CaoChu(g, f1)), t.Ink, LuoiTrang.Chu);
                TextRenderer.DrawText(g, Convert.ToString(r["Email"]), f2, new Rectangle(x, y + LuoiTrang.CaoChu(g, f1), w, LuoiTrang.CaoChu(g, f2)), t.Muted, LuoiTrang.Chu);
                break;
            }
            case "TongMua":
            {
                var tien = Convert.ToDecimal(r["TongMua"]);
                TextRenderer.DrawText(g, DinhDang.Tien(tien), ShopTheme.Face("Segoe UI Semibold", 10f), new Rectangle(cb.X, cb.Y, cb.Width - S(8), cb.Height), t.Ink,
                    LuoiTrang.Chu | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                break;
            }
            case "TrangThai":
                LuoiTrang.Vien(g, luoi, new Rectangle(cb.X + S(8), cb.Y, cb.Width - S(10), cb.Height), r.Field<bool>("TrangThai") ? "Hoạt động" : "Đã khóa");
                break;
            default:
                LuoiTrang.BieuTuong(g, "\uE712", cb, t.Muted);
                break;
        }
        LuoiTrang.KetThuc(e);
    }

    // Menu thao tác của một dòng
    private void MoMenu(int row, int col)
    {
        if (luoi.Rows[row].DataBoundItem is not DataRowView v) return;
        bool hoatDong = v.Row.Field<bool>("TrangThai");
        var menu = new ContextMenuStrip { Font = ShopTheme.Face("Segoe UI", 10f) };
        var muc = new ToolStripMenuItem(hoatDong ? "Khóa tài khoản" : "Mở khóa tài khoản") { ForeColor = hoatDong ? ShopTheme.Danger : ShopTheme.Ink };
        muc.Click += (_, _) => DoiTrangThai();
        menu.Items.Add(muc);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        var o = luoi.GetCellDisplayRectangle(col, row, false);
        menu.Show(luoi, new Point(o.Right - menu.PreferredSize.Width, o.Bottom - S(10)));
    }

    // TV1: Khóa hoặc mở khóa tài khoản và tải lại danh sách sau khi lưu.
    private void DoiTrangThai()
        => Sv4Ui.Chay(this, Quyen, () =>
        {
            if (Sv4Ui.MaDong(luoi, "MaKH") is not int ma)
            {
                MessageBox.Show(this, "Chọn một khách hàng trước.", "Thông báo");
                return;
            }
            bool hienTai = (bool)luoi.CurrentRow!.Cells["TrangThai"].Value;
            string ten = luoi.CurrentRow.Cells["HoTen"].Value?.ToString() ?? "";
            if (!Sv4Ui.XacNhan(this, (hienTai ? "Khóa" : "Mở khóa") + $" tài khoản của {ten}?")) return;
            _repo.DatTrangThai(ma, !hienTai);
            Nap(taiMoi: true);
        });
}
