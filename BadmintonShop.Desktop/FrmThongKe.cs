using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: màn Thống kê theo bản thiết kế Figma: thanh lọc kỳ, 4 thẻ tổng hợp, 6 tab, cả trang cuộn dọc.
// Số liệu chỉ lấy từ KetQuaBaoCao. Mỗi bảng trong kết quả được giữ trong một DataGridView ẩn gắn thẳng vào DataTable.
public class FrmThongKe : Form, ITrangCoTieuDe
{
    private readonly DateTimePicker tu = TaoChonThang();
    private readonly DateTimePicker den = TaoChonThang();
    private readonly NumericUpDown nam = new() { Minimum = 1753, Maximum = 9998, Width = 70, BorderStyle = BorderStyle.None, Value = DateTime.Today.Year, AccessibleName = "Năm thống kê" };
    private readonly System.Windows.Forms.Timer henNapNam = new() { Interval = 400 };
    private ChonMuc loai = null!;
    private CuonDoc cuon = null!;
    private Panel noiDung = null!, kho = null!, khungKy = null!;
    private TheTrang theLoc = null!;
    private KhungO oNam = null!, oKhoang = null!;
    private Button nutXem = null!, nutLamMoi = null!;
    private ThanhTab tabs = null!;
    private KhoiVe theThu = null!, theChi = null!, theChenh = null!, theTb = null!;
    private readonly Button nutExcel, nutPdf;
    // Mỗi phần tử là một hàng của tab đang xem: các khối kèm tỷ lệ bề rộng và chiều cao (đơn vị 96 dpi, 0 = khối tự có chiều cao)
    private readonly List<(Control Khoi, float TiLe, int Cao)[]> hang = new();
    private bool dangSapXep;
    private int soThang;
    private int sapXepSP, cheDoKy = -1, namSP = -1, maSPChon;
    private KetQuaBaoCao? ketQua;
    // Ảnh thumbnail của tab Sản phẩm: nạp khi dựng tab, giải phóng khi dựng lại tab hoặc đóng form
    private readonly List<Image> anhDangDung = new();
    private Dictionary<int, string?>? khoaAnhSP;
    private const ChucNang Quyen=ChucNang.ThongKeBinhLuan;
    private readonly BoNhoPhien<(DateTime, DateTime, string?, bool), KetQuaBaoCao> boNho = new(BoNhoPhien<int, int>.ThoiHanMacDinh);

    public string? PhuDe => ketQua == null ? null : $"{ketQua.TuNgay:dd/MM/yyyy} – {ketQua.DenNgay:dd/MM/yyyy} · {(ketQua.LoaiBan == "Tất cả" ? "Tất cả kênh bán" : "Kênh " + ketQua.LoaiBan)}";
    public IReadOnlyList<Control> NutTieuDe => [nutExcel, nutPdf];
    public event EventHandler? TieuDeDoi;

    public FrmThongKe()
    {
        nutExcel = ShopTheme.Nut(new Button { Text = "Xuất Excel" }, ShopTheme.KieuNut.Phu, "\uE9F9");
        nutExcel.Click += (_, _) => Chay(() => Xuat(false));
        nutPdf = ShopTheme.Nut(new Button { Text = "Xuất PDF" }, ShopTheme.KieuNut.Phu, "\uE8A5");
        nutPdf.Click += (_, _) => Chay(() => Xuat(true));
        InitializeComponent();
    }
    private int S(int v) => LogicalToDeviceUnits(v);

    // TV1: khoi tao giao dien thong ke va hen nap khi doi nam
    private void InitializeComponent()
    {
        Text = "Thống kê & báo cáo";
        Size = new Size(1200, 820);
        MinimumSize = new Size(780, 540);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = ShopTheme.Background;
        tu.AccessibleName = "Từ tháng";
        den.AccessibleName = "Đến tháng";
        tu.Value = new DateTime(DateTime.Today.Year, 1, 1);

        cuon = new CuonDoc { Dock = DockStyle.Fill, BackColor = ShopTheme.Background };
        noiDung = new Panel { BackColor = ShopTheme.Background };
        // Bảng dữ liệu gốc của báo cáo: không hiển thị
        kho = new Panel { Visible = false, Size = Size.Empty };

        // ---- thanh lọc ----
        theLoc = new TheTrang();
        khungKy = new Panel { BackColor = MauThongKe.Nhat };
        foreach (var (ten, thang) in new[] { ("Theo quý", 0), ("3 tháng", 3), ("6 tháng", 6), ("9 tháng", 9), ("12 tháng", 12), ("Tùy chọn", -1) })
            khungKy.Controls.Add(TaoLuaChon(ten, thang));
        oNam = new KhungO();
        oNam.Controls.Add(new Label { Text = "Năm", AutoSize = true, ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface, Margin = new Padding(2, 5, 4, 0) });
        nam.Margin = new Padding(0, 5, 0, 0);
        oNam.Controls.Add(nam);
        oKhoang = new KhungO { Visible = false };
        tu.Margin = den.Margin = new Padding(0, 2, 0, 0);
        oKhoang.Controls.Add(tu);
        oKhoang.Controls.Add(new Label { Text = "–", AutoSize = true, ForeColor = ShopTheme.Muted, BackColor = ShopTheme.Surface, Margin = new Padding(4, 5, 4, 0) });
        oKhoang.Controls.Add(den);
        loai = new ChonMuc("Tất cả kênh bán", "Online", "Tại quầy");
        loai.DaChon += (_, _) => Chay(Nap);
        nutXem = ShopTheme.Nut(new Button { Text = "Xem báo cáo" }, ShopTheme.KieuNut.Chinh);
        nutXem.Click += (_, _) => Chay(Nap);
        theLoc.Controls.AddRange([khungKy, oNam, oKhoang, loai, nutXem]);
        theLoc.Resize += (_, _) => SapThanhLoc();
        oNam.SizeChanged += (_, _) => SapThanhLoc();
        oKhoang.SizeChanged += (_, _) => SapThanhLoc();

        // ---- thẻ tổng hợp ----
        theThu = new KhoiVe(); theChi = new KhoiVe(); theChenh = new KhoiVe(); theTb = new KhoiVe();
        GanTongHop(null);

        // ---- tab ----
        tabs = new ThanhTab("Thu – chi", "Theo thời gian", "Sản phẩm", "Trạng thái đơn", "Nhân viên", "Khách hàng") { BackColor = ShopTheme.Background };
        tabs.DaChon += (_, _) => DungTab();
        nutLamMoi = ShopTheme.Nut(new Button { Text = "Làm mới" }, ShopTheme.KieuNut.Chu, "\uE72C");
        nutLamMoi.Click += (_, _) => Chay(() => { boNho.Xoa(); Nap(); });

        noiDung.Controls.AddRange([theLoc, theThu, theChi, theChenh, theTb, tabs, nutLamMoi]);
        cuon.Controls.Add(noiDung);
        cuon.Controls.Add(kho);
        Controls.Add(cuon);
        cuon.ClientSizeChanged += (_, _) => SapXep();

        nam.ValueChanged += (_, _) =>
        {
            henNapNam.Stop();
            henNapNam.Start();
        };
        henNapNam.Tick += (_, _) =>
        {
            henNapNam.Stop();
            Chay(Nap);
        };
        ShopTheme.Apply(this);
        SapXep();
    }

    // TV1: tao o chon thang va nam
    private static DateTimePicker TaoChonThang() => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "MM/yyyy", ShowUpDown = true,
        Width = 100, MinDate = new DateTime(1753, 1, 1), MaxDate = new DateTime(9998, 12, 31)
    };

    // TV1: tao nut chon ky thong ke
    private RadioButton TaoLuaChon(string ten, int thang)
    {
        var nut = new NutKy { Text = ten, Checked = thang == 0 };
        nut.CheckedChanged += (_, _) =>
        {
            if (!nut.Checked) return;
            henNapNam.Stop();
            soThang = thang;
            oNam.Visible = thang == 0;
            oKhoang.Visible = thang < 0;
            SapThanhLoc();
            if (thang >= 0) Chay(Nap);
            else tu.Focus();
        };
        return nut;
    }

    // Xếp thanh lọc: nhóm chọn kỳ, ô năm hoặc khoảng tháng, kênh bán; nút xem nằm bên phải, thiếu chỗ thì xuống hàng
    private void SapThanhLoc()
    {
        if (khungKy == null || nutXem == null) return;
        int le = S(10), cao = ShopTheme.CaoNut + S(4), x = S(4);
        foreach (RadioButton b in khungKy.Controls)
        {
            int w = TextRenderer.MeasureText(b.Text, ShopTheme.Face("Segoe UI Semibold", 10f)).Width + S(14);
            b.SetBounds(x, S(4), w, cao - S(8));
            x += w;
        }
        khungKy.SetBounds(le, le, x + S(4), cao);
        int trai = khungKy.Right + le, tren = le;
        Control o = soThang < 0 ? oKhoang : oNam;
        bool coO = soThang <= 0;
        void Dat(Control c, int rong)
        {
            if (trai + rong > theLoc.Width - le && trai > le) { trai = le; tren += cao + S(8); }
            c.SetBounds(trai, tren, rong, cao);
            trai += rong + le;
        }
        if (coO) Dat(o, o.PreferredSize.Width);
        Dat(loai, loai.Width);
        int wXem = Math.Max(S(120), nutXem.PreferredSize.Width);
        if (trai + wXem > theLoc.Width - le) { trai = le; tren += cao + S(8); }
        nutXem.SetBounds(theLoc.Width - le - wXem, tren, wXem, cao);
        int caoThe = tren + cao + le;
        if (theLoc.Height != caoThe) { theLoc.Height = caoThe; SapXep(); }
    }

    // Xếp lại toàn trang theo bề rộng vùng cuộn
    private void SapXep()
    {
        if (dangSapXep || noiDung == null || tabs == null) return;
        dangSapXep = true;
        try
        {
            // thanh cuộn dọc xuất hiện làm hẹp vùng nhìn, nên xếp lại tối đa 2 lượt
            for (int lan = 0; lan < 2; lan++)
            {
                int rongKhung = cuon.ClientSize.Width;
                if (rongKhung <= 0) return;
                int traiLe = S(32), rong = Math.Max(S(600), rongKhung - traiLe - S(24)), khe = S(16), y = S(4);
                theLoc.SetBounds(traiLe, y, rong, Math.Max(theLoc.Height, ShopTheme.CaoNut + S(24)));
                SapThanhLoc();
                theLoc.SetBounds(traiLe, y, rong, theLoc.Height);
                y = theLoc.Bottom + khe;
                DatHang([(theThu, 1, 108), (theChi, 1, 108), (theChenh, 1, 108), (theTb, 1, 108)], traiLe, rong, ref y);
                int wLamMoi = nutLamMoi.PreferredSize.Width;
                tabs.SetBounds(traiLe, y, rong - wLamMoi - khe, S(48));
                nutLamMoi.SetBounds(traiLe + rong - wLamMoi, y + S(4), wLamMoi, ShopTheme.CaoNut);
                y += S(48) + khe;
                foreach (var h in hang) DatHang(h, traiLe, rong, ref y);
                noiDung.SetBounds(0, cuon.AutoScrollPosition.Y, rongKhung, y + S(4));
                if (cuon.ClientSize.Width == rongKhung) break;
            }
        }
        finally { dangSapXep = false; }
    }

    // TV1: xếp các khối theo hàng và chừa chỗ cho thanh cuộn ngang của bảng
    private void DatHang((Control Khoi, float TiLe, int Cao)[] o, int x, int rong, ref int y)
    {
        int khe = S(16), conLai = rong - khe * (o.Length - 1), caoHang = 0;
        float tong = o.Sum(p => p.TiLe);
        for (int i = 0; i < o.Length; i++)
        {
            int w = i == o.Length - 1 && o.Length > 1 ? Math.Max(0, rong - (x - S(32))) : (int)(conLai * o[i].TiLe / tong);
            if (o.Length == 1) w = rong;
            int cao = o[i].Cao > 0 ? S(o[i].Cao) : o[i].Khoi switch
            {
                BangVe bang => bang.CaoCan,
                BangCuonNgang bang => bang.CaoCan(w),
                _ => o[i].Khoi.Height
            };
            o[i].Khoi.SetBounds(x, y, w, cao);
            caoHang = Math.Max(caoHang, cao);
            x += w + khe;
        }
        y += caoHang + khe;
    }

    protected override void OnLoad(EventArgs e)
    { base.OnLoad(e);SapXep();if(DesignMode || !QuyenForm.KiemTraKhiMo(this,Quyen))return;Chay(Nap); }

    // TV1: huy bo hen nap nam va giai phong anh san pham khi giai phong form
    protected override void Dispose(bool disposing)
    {
        if (disposing) { henNapNam.Dispose(); GiaiPhongAnh(); }
        base.Dispose(disposing);
    }

    private void Chay(Action a)=>Sv4Ui.Chay(this,Quyen,a);
    // SV4: nạp thành công mới thay kết quả, bảng và biểu đồ cùng dùng snapshot này.
    // TV1: nap bao cao theo ky va kenh ban da chon
    private async void Nap()
    {
        henNapNam.Stop();
        var homNay = DateTime.Today;
        var dauThang = new DateTime(homNay.Year, homNay.Month, 1);
        var theoQuy = soThang == 0;
        var from = theoQuy ? new DateTime((int)nam.Value, 1, 1)
            : soThang > 0 ? dauThang.AddMonths(1 - soThang) : new DateTime(tu.Value.Year, tu.Value.Month, 1);
        var thangCuoi = theoQuy ? from.AddMonths(11)
            : soThang > 0 ? dauThang : new DateTime(den.Value.Year, den.Value.Month, 1);
        if (from > thangCuoi)
        {
            MessageBox.Show(this, "Tháng bắt đầu phải trước hoặc bằng tháng kết thúc.", "Kỳ thống kê", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var to = thangCuoi.AddMonths(1).AddDays(-1);
        var saleType = loai.Chon <= 0 ? null : loai.TenChon;
        var scope=$"{DbHelper.ConnectionString}|{PhienDangNhap.MaTK}|{PhienDangNhap.VaiTro}|{DbHelper.DauHieuDuLieu}";
        await ShopTheme.Load(this, () => boNho.Lay((from, to, saleType, theoQuy), scope,
            () => BaoCaoService.TaoTheoKy(new BaoCaoRepository().LayDuLieuBaoCao(from, to, null), from, to, saleType, theoQuy)), HienThi,
            kq => kq.Bang[BaoCaoService.BangThuChi].AsEnumerable().All(r => r.Field<decimal>("Thu") == 0 && r.Field<decimal>("Chi") == 0)
                && kq.Bang["Trạng thái đơn"].AsEnumerable().All(r => r.Field<int>("Số đơn") == 0));
    }

    // TV1: hien thi so tong hop, bang va bieu do
    private void HienThi(KetQuaBaoCao kq)
    {
        // Cùng một kết quả (lấy từ bộ nhớ phiên) thì giữ nguyên màn đang xem
        if (ReferenceEquals(kq, ketQua)) return;
        var cu = ketQua;
        ketQua = kq;
        if (cu == null || cu.TuNgay != kq.TuNgay || cu.DenNgay != kq.DenNgay) { cheDoKy = -1; namSP = -1; }
        foreach (var luoi in kho.Controls.Cast<Control>().ToArray()) { kho.Controls.Remove(luoi); luoi.Dispose(); }
        foreach (var (ten, dt) in kq.Bang)
        {
            var luoi = new DataGridView { Name = ten, ReadOnly = true, AutoGenerateColumns = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false };
            kho.Controls.Add(luoi);
            luoi.DataSource = dt;
        }
        GanTongHop(kq);
        DungTab();
        TieuDeDoi?.Invoke(this, EventArgs.Empty);
    }

    // ---- số liệu chung ----
    // TV1: Đọc các kỳ thu–chi cho biểu đồ và bảng chi tiết, bỏ dòng tổng cuối.
    private static (string Ky, decimal Thu, decimal Chi, decimal ChenhLech)[] ThuChi(KetQuaBaoCao kq) => kq.Bang[BaoCaoService.BangThuChi].AsEnumerable()
        .SkipLast(1).Select(r => (r.Field<string>("Kỳ")!, r.Field<decimal>("Thu"), r.Field<decimal>("Chi"), r.Field<decimal>("Thu − Chi"))).ToArray();
    private static (string Ten, int So)[] TrangThai(KetQuaBaoCao kq) => kq.Bang["Trạng thái đơn"].AsEnumerable()
        .Select(r => (r.Field<string>("Trạng thái")!, r.Field<int>("Số đơn"))).ToArray();
    private static long DaBan(KetQuaBaoCao kq) => kq.Bang["Bán chạy"].AsEnumerable().Sum(r => r.Field<long>("Số lượng"));
    private static string TenKy(KetQuaBaoCao kq) => ThuChi(kq).FirstOrDefault().Ky?.StartsWith('Q') == true ? "quý" : "tháng";
    // Dòng của bảng nhân viên/khách hàng, bỏ dòng "Tất cả"; xếp theo tổng giảm dần
    private static (int? Ma, string Ten, DataRow Dong, decimal Tong)[] Nhom(KetQuaBaoCao kq, string bang) => kq.Bang[bang].AsEnumerable()
        .Where(r => !(r.IsNull("Mã") && r.Field<string>("Tên") == "Tất cả"))
        .Select(r => (r.Field<int?>("Mã"), r.Field<string>("Tên")!, r, r.Field<decimal>("Tổng")))
        .OrderByDescending(x => x.Item4).ThenBy(x => x.Item2).ToArray();
    private static string[] BangSanPham(KetQuaBaoCao kq) => kq.Bang.Keys.Where(k => k.StartsWith("Theo sản phẩm", StringComparison.Ordinal)).ToArray();

    // ---- 4 thẻ tổng hợp ----
    // TV1: Hiển thị các thẻ tổng hợp từ dòng tổng thu–chi của báo cáo.
    private void GanTongHop(KetQuaBaoCao? kq)
    {
        string thu = "—", chi = "—", chenh = "—", tb = "—", gThu = "Chưa có báo cáo", gChi = gThu, gChenh = gThu, gTb = gThu;
        decimal lech = 0;
        if (kq != null)
        {
            var tc = ThuChi(kq);
            var tong = kq.Bang[BaoCaoService.BangThuChi].Rows[^1];
            lech = tong.Field<decimal>("Thu − Chi");
            var tt = TrangThai(kq); int soDon = tt.Sum(x => x.So), xong = tt.Where(x => x.Ten == "Hoàn thành").Sum(x => x.So), huy = tt.Where(x => x.Ten == "Đã hủy").Sum(x => x.So);
            bool locKenh = kq.LoaiBan != "Tất cả";
            thu = MauThongKe.Tien(tong.Field<decimal>("Thu")); chi = MauThongKe.Tien(tong.Field<decimal>("Chi")); chenh = MauThongKe.Tien(lech);
            tb = xong == 0 ? "—" : MauThongKe.Tien(Math.Round(kq.TongDoanhThu / xong));
            gThu = locKenh ? $"Toàn cửa hàng · {kq.LoaiBan}: {MauThongKe.RutGon(kq.TongDoanhThu)}" : $"{soDon:N0} đơn · {DaBan(kq):N0} sản phẩm đã bán";
            var chiLon = tc.OrderByDescending(x => x.Chi).FirstOrDefault();
            gChi = chiLon.Chi == 0 ? "Chưa có phiếu nhập trong kỳ" : $"Nhập nhiều nhất: {chiLon.Ky}";
            gChenh = "Không phải lợi nhuận kế toán";
            gTb = $"{xong:N0} đơn hoàn thành · hủy {MauThongKe.PhanTram(huy, soDon)}";
        }
        VeThe(theThu, "\uE8C7", "Tổng thu (doanh thu)", thu, gThu, MauThongKe.Tang, MauThongKe.TangNen, ShopTheme.Ink);
        VeThe(theChi, "\uE896", "Tổng chi (nhập hàng)", chi, gChi, ShopTheme.Warn, ShopTheme.Current.WarnBg, ShopTheme.Ink);
        VeThe(theChenh, "\uE9D2", "Chênh lệch thu – chi", chenh, gChenh, MauThongKe.Giam, MauThongKe.GiamNen, lech < 0 ? ShopTheme.Danger : ShopTheme.Ink);
        VeThe(theTb, "\uE7BF", "Giá trị TB / đơn", tb, gTb, ShopTheme.Accent, ShopTheme.AccentSoft, ShopTheme.Ink);
    }

    private static void VeThe(KhoiVe the, string icon, string ten, string giaTri, string ghiChu, Color mauIcon, Color nenIcon, Color mauSo)
    {
        the.AccessibleName = ten; the.AccessibleDescription = $"{giaTri}. {ghiChu}";
        the.VeNoiDung = (g, k) =>
        {
            var o = new Rectangle(k.S(14), k.S(16), k.S(38), k.S(38));
            Ve.Hop(g, o, k.S(9), nenIcon);
            Ve.BieuTuong(g, icon, 13, o, mauIcon);
            int x = o.Right + k.S(10), w = k.Width - x - k.S(8);
            Ve.Chu(g, ten, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(x, k.S(14), w, k.S(20)), ShopTheme.Muted);
            Ve.Chu(g, giaTri, MauThongKe.Vua(g, giaTri, w, 17f, 15f, 13.5f, 12f), new Rectangle(x, k.S(34), w, k.S(28)), mauSo);
            Ve.Chu(g, ghiChu, ShopTheme.Face("Segoe UI", 9f), new Rectangle(k.S(14), k.S(74), k.Width - k.S(22), k.S(20)), ShopTheme.Muted);
        };
        the.Invalidate();
    }

    // ---- dựng nội dung tab ----
    // TV1: dựng lại nội dung tab đang chọn, hủy khối cũ rồi mới giải phóng ảnh sản phẩm của tab trước
    private void DungTab()
    {
        var kq = ketQua;
        int viTri = -cuon.AutoScrollPosition.Y;
        noiDung.SuspendLayout();
        var cuaTab = hang.SelectMany(h => h).Select(p => p.Khoi).ToArray();
        hang.Clear();
        foreach (var c in cuaTab) { noiDung.Controls.Remove(c); c.Dispose(); }
        GiaiPhongAnh();
        if (kq != null)
        {
            switch (tabs.Chon)
            {
                case 0: TabThuChi(kq); break;
                case 1: TabThoiGian(kq); break;
                case 2: TabSanPham(kq); break;
                case 3: TabTrangThai(kq); break;
                case 4: TabNhanVien(kq); break;
                default: TabKhachHang(kq); break;
            }
        }
        noiDung.ResumeLayout();
        SapXep();
        cuon.AutoScrollPosition = new Point(0, viTri);
    }

    // Dựng lại tab sau khi bấm bộ chọn nằm trong chính tab đó (chờ xong sự kiện mới hủy control)
    private void DungLaiSau() { if (IsHandleCreated) BeginInvoke(DungTab); else DungTab(); }

    private void Them(params (Control Khoi, float TiLe, int Cao)[] o)
    {
        foreach (var p in o) noiDung.Controls.Add(p.Khoi);
        hang.Add(o);
    }

    // ---- tab Thu – chi ----
    // TV1: Hiển thị thu, chi và chênh lệch theo kỳ cùng dòng tổng báo cáo.
    private void TabThuChi(KetQuaBaoCao kq)
    {
        var tc = ThuChi(kq); var donVi = TenKy(kq);
        var tongThuChi = kq.Bang[BaoCaoService.BangThuChi].Rows[^1];
        var chenhLech = tongThuChi.Field<decimal>("Thu − Chi");
        var bieuDo = new BieuDoKy($"Thu và chi theo {donVi}", "Toàn cửa hàng, đơn vị: đồng", tc.Select(x => x.Ky).ToArray(), true,
            ("Thu", MauThongKe.Thu, tc.Select(x => x.Thu).ToArray()), ("Chi", MauThongKe.Chi, tc.Select(x => x.Chi).ToArray()));
        var chiTiet = new BangVe(
            new CotVe("Kỳ", 0, 1f, false, (g, o, r) =>
            {
                var lech = tc[r].ChenhLech;
                Ve.Chu(g, tc[r].Ky, ShopTheme.Face("Segoe UI", 10f), new Rectangle(o.X, o.Y + S(5), o.Width, S(20)), ShopTheme.Ink);
                Ve.Chu(g, "Chênh " + MauThongKe.RutGon(lech), ShopTheme.Face("Segoe UI", 8.5f), new Rectangle(o.X, o.Y + S(25), o.Width, S(18)), lech < 0 ? ShopTheme.Danger : lech == 0 ? ShopTheme.Muted : MauThongKe.Tang);
            }),
            BangVe.Chu("Thu", r => MauThongKe.Tien(tc[r].Thu), co: 1.15f, phai: true),
            BangVe.Chu("Chi", r => MauThongKe.Tien(tc[r].Chi), co: 1.15f, phai: true))
        {
            Ten = "Chi tiết theo kỳ", SoDong = tc.Length, CaoDong = 50,
            Tong = [tongThuChi.Field<string>("Kỳ")!, MauThongKe.Tien(tongThuChi.Field<decimal>("Thu")), MauThongKe.Tien(tongThuChi.Field<decimal>("Chi"))],
            GhiChuTong = "Chênh lệch: " + MauThongKe.Tien(chenhLech),
            MauGhiChuTong = chenhLech < 0 ? ShopTheme.Danger : MauThongKe.Tang
        };
        Them((bieuDo, 1.75f, 370), (chiTiet, 1f, 0));

        // ---- 3 thẻ tóm tắt ----
        var trangThai = new KhoiVe();
        var tt = TrangThai(kq);
        trangThai.VeNoiDung = (g, k) =>
        {
            int tong = tt.Sum(x => x.So);
            k.TieuDe(g, "Trạng thái đơn hàng", $"{tong:N0} đơn trong kỳ");
            int dk = k.S(104), y = k.S(88);
            VeVong(g, new Rectangle(k.S(16), y, dk, dk), tt, tong.ToString("N0"), "đơn");
            int x = k.S(16) + dk + k.S(10), dong = k.S(24);
            for (int i = 0; i < tt.Length; i++)
            {
                int yy = y - k.S(8) + i * dong;
                Ve.Hop(g, new Rectangle(x, yy + k.S(8), k.S(8), k.S(8)), k.S(4), MauThongKe.TrangThai(tt[i].Ten));
                Ve.Chu(g, tt[i].Ten, ShopTheme.Face("Segoe UI", 9f), new Rectangle(x + k.S(13), yy, k.Width - x - k.S(52), dong), ShopTheme.Ink);
                Ve.Chu(g, tt[i].So.ToString("N0"), ShopTheme.Face("Segoe UI Semibold", 9.5f), new Rectangle(k.Width - k.S(52), yy, k.S(36), dong), ShopTheme.Ink, TextFormatFlags.Right);
            }
        };

        var banChay = kq.Bang["Bán chạy"].AsEnumerable().Take(5).Select(r => (Ten: r.Field<string>("Sản phẩm")!, So: r.Field<long>("Số lượng"))).ToArray();
        var sanPham = new KhoiVe();
        sanPham.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, "Sản phẩm bán chạy", null, k.S(80));
            if (banChay.Length == 0) VeTrong(g, k);
            for (int i = 0; i < banChay.Length; i++)
            {
                int y = k.S(56) + i * k.S(36);
                var so = new Rectangle(k.S(16), y + k.S(4), k.S(24), k.S(24));
                Ve.Hop(g, so, k.S(7), ShopTheme.AccentSoft);
                Ve.Chu(g, (i + 1).ToString(), ShopTheme.Face("Segoe UI Semibold", 9f), so, ShopTheme.Accent, TextFormatFlags.HorizontalCenter);
                int x = so.Right + k.S(10), w = k.Width - x - k.S(16);
                Ve.Chu(g, banChay[i].Ten, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(x, y, w - k.S(50), k.S(22)), ShopTheme.Ink);
                Ve.Chu(g, $"{banChay[i].So:N0} SP", ShopTheme.Face("Segoe UI Semibold", 9.5f), new Rectangle(x + w - k.S(50), y, k.S(50), k.S(22)), ShopTheme.Ink, TextFormatFlags.Right);
                BangVe.Thanh(g, new Rectangle(x, y + k.S(25), w, k.S(5)), (float)banChay[i].So / banChay[0].So, MauThongKe.Thu);
            }
        };
        if (banChay.Length > 0) sanPham.LienKetGoc("Xem tất cả", () => Chay(() => XemTatCa(kq, kq.Bang["Bán chạy"])));

        var khach = Nhom(kq, "Theo khách hàng").Where(x => x.Ma != null && x.Tong > 0).Take(5).ToArray();
        var khachHang = new KhoiVe();
        khachHang.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, "Khách mua nhiều", null, k.S(80));
            if (khach.Length == 0) VeTrong(g, k);
            for (int i = 0; i < khach.Length; i++)
            {
                int y = k.S(56) + i * k.S(36);
                VeChung.AnhDaiDien(g, new Rectangle(k.S(16), y + k.S(1), k.S(30), k.S(30)), khach[i].Ten);
                var f = ShopTheme.Face("Segoe UI Semibold", 9.5f);
                var tien = MauThongKe.Tien(khach[i].Tong); int wt = Ve.Rong(g, tien, f) + 4;
                Ve.Chu(g, khach[i].Ten, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(k.S(54), y, k.Width - k.S(70) - wt, k.S(32)), ShopTheme.Ink);
                Ve.Chu(g, tien, f, new Rectangle(k.Width - k.S(16) - wt, y, wt, k.S(32)), ShopTheme.Ink, TextFormatFlags.Right);
            }
        };
        if (khach.Length > 0) khachHang.LienKetGoc("Xem tất cả", () => tabs.Chon = 5);
        Them((trangThai, 1, 250), (sanPham, 1, 250), (khachHang, 1, 250));
    }

    private static void VeTrong(Graphics g, KhoiVe k) =>
        Ve.Chu(g, "Chưa có dữ liệu trong kỳ", ShopTheme.Face("Segoe UI", 10), new Rectangle(0, k.S(56), k.Width, k.Height - k.S(70)), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);

    // Biểu đồ vành khuyên số đơn theo trạng thái, chữ lớn ở giữa
    private static void VeVong(Graphics g, Rectangle o, (string Ten, int So)[] phan, string giua, string duoi)
    {
        int tong = phan.Sum(x => x.So);
        float day = o.Width * 0.17f;
        var vong = RectangleF.Inflate(o, -day / 2, -day / 2);
        using (var nen = new Pen(MauThongKe.Nhat, day)) g.DrawEllipse(nen, vong);
        float goc = -90; bool nhieu = phan.Count(x => x.So > 0) > 1;
        foreach (var (ten, so) in phan.Where(x => x.So > 0))
        {
            float quet = 360f * so / tong;
            using var but = new Pen(MauThongKe.TrangThai(ten), day);
            g.DrawArc(but, vong, goc, Math.Max(0.5f, quet - (nhieu ? 1.5f : 0)));
            goc += quet;
        }
        bool lon = o.Width > 150;
        var f = ShopTheme.Face("Segoe UI", lon ? 22 : 15, FontStyle.Bold);
        int cao = f.Height, tren = o.Y + o.Height / 2 - cao * 2 / 3;
        Ve.Chu(g, giua, f, new Rectangle(o.X, tren, o.Width, cao), ShopTheme.Ink, TextFormatFlags.HorizontalCenter);
        Ve.Chu(g, duoi, ShopTheme.Face("Segoe UI", 9f), new Rectangle(o.X, tren + cao, o.Width, cao), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);
    }

    // ---- tab Theo thời gian ----
    private const int ToiDaDong = 100;
    private void TabThoiGian(KetQuaBaoCao kq)
    {
        if (cheDoKy < 0) cheDoKy = TenKy(kq) == "quý" ? 2 : 1;
        var tenBang = new[] { "Theo ngày", "Theo tháng", "Theo quý", "Theo năm" }[cheDoKy];
        var soTheoKy = kq.Bang[tenBang].AsEnumerable().ToDictionary(r => r.Field<string>("Kỳ")!, r => r.Field<decimal>("Doanh thu"));
        var ky = new List<(string Nhan, decimal So)>();
        var vi = System.Globalization.CultureInfo.InvariantCulture;
        if (cheDoKy == 0)
            ky.AddRange(soTheoKy.OrderBy(x => x.Key).Select(x => (DateTime.ParseExact(x.Key, "yyyy-MM-dd", vi).ToString("dd/MM/yyyy", vi), x.Value)));
        else if (cheDoKy == 1)
            for (var d = new DateTime(kq.TuNgay.Year, kq.TuNgay.Month, 1); d <= kq.DenNgay; d = d.AddMonths(1))
                ky.Add((d.ToString("MM/yyyy", vi), soTheoKy.GetValueOrDefault(d.ToString("yyyy-MM", vi))));
        else if (cheDoKy == 2)
            for (var d = new DateTime(kq.TuNgay.Year, (kq.TuNgay.Month - 1) / 3 * 3 + 1, 1); d <= kq.DenNgay; d = d.AddMonths(3))
                ky.Add(($"Q{(d.Month - 1) / 3 + 1}/{d.Year}", soTheoKy.GetValueOrDefault($"{d.Year}-Q{(d.Month - 1) / 3 + 1}")));
        else
            for (int n = kq.TuNgay.Year; n <= kq.DenNgay.Year; n++)
                ky.Add((n.ToString(vi), soTheoKy.GetValueOrDefault(n.ToString("0000", vi))));
        var donVi = new[] { "ngày", "tháng", "quý", "năm" }[cheDoKy];
        // Nhiều kỳ quá thì chỉ hiện các kỳ gần nhất; tổng vẫn tính đủ
        var hien = ky.Skip(Math.Max(0, ky.Count - ToiDaDong)).ToArray();
        decimal tong = ky.Sum(x => x.So);

        var thanh = new KhoiVe();
        var chon = new ChonDoan("Ngày", "Tháng", "Quý", "Năm") { BackColor = ShopTheme.Surface, Chon = cheDoKy, AccessibleName = "Chia kỳ theo" };
        chon.DaChon += (_, _) => { cheDoKy = chon.Chon; DungLaiSau(); };
        thanh.Controls.Add(chon); thanh.DatGocPhai(chon, S(10));
        thanh.VeNoiDung = (g, k) => Ve.Chu(g, $"Doanh thu {(kq.LoaiBan == "Tất cả" ? "tất cả kênh" : "kênh " + kq.LoaiBan)} · chia theo {donVi}",
            ShopTheme.Face("Segoe UI", 10.5f), new Rectangle(k.S(20), 0, k.Width - chon.Width - k.S(50), k.Height), ShopTheme.Ink);
        Them((thanh, 1, 62));

        var bieuDo = new BieuDoKy($"Doanh thu theo {donVi}", cheDoKy == 0 ? "Chỉ gồm những ngày có doanh thu" : "Đơn hoàn thành theo ngày lập",
            hien.Select(x => x.Nhan).ToArray(), false, ("Doanh thu", MauThongKe.Thu, hien.Select(x => x.So).ToArray())) { Duong = cheDoKy == 0 && hien.Length > 20 };
        Them((bieuDo, 1, 340));

        decimal lonNhat = hien.Length == 0 ? 0 : hien.Max(x => x.So);
        var bang = new BangVe(
            BangVe.Chu("Kỳ", r => hien[r].Nhan, co: 1f, dam: true),
            BangVe.Chu("Doanh thu", r => MauThongKe.Tien(hien[r].So), co: 1.2f, phai: true),
            BangVe.TyTrong("Tỷ trọng", r => hien[r].So, () => tong, () => lonNhat, co: 1.8f),
            new CotVe($"So với {donVi} trước", 170, 0, false, (g, o, r) =>
            {
                decimal truoc = r == 0 ? 0 : hien[r - 1].So;
                if (truoc == 0) { Ve.Chu(g, "—", ShopTheme.Face("Segoe UI", 10), o, ShopTheme.Muted); return; }
                var d = (hien[r].So - truoc) * 100 / truoc;
                var chu = (d >= 0 ? "↗ +" : "↘ ") + d.ToString("#,##0.#", ShopTheme.Vietnamese) + "%";
                var f = ShopTheme.Face("Segoe UI Semibold", 9.5f);
                var vien = new Rectangle(o.X, o.Y + (o.Height - S(24)) / 2, Math.Min(o.Width, Ve.Rong(g, chu, f) + S(20)), S(24));
                Ve.Hop(g, vien, S(12), d >= 0 ? MauThongKe.TangNen : MauThongKe.GiamNen);
                Ve.Chu(g, chu, f, vien, d >= 0 ? MauThongKe.Tang : MauThongKe.Giam, TextFormatFlags.HorizontalCenter);
            }))
        {
            Ten = $"Chi tiết theo {donVi}", Phu = hien.Length < ky.Count ? $"Hiện {hien.Length} kỳ gần nhất trong {ky.Count} kỳ; xuất Excel để xem đủ" : null,
            SoDong = hien.Length, Tong = ["Cả kỳ lọc", MauThongKe.Tien(tong)]
        };
        Them((bang, 1, 0));
    }

    // ---- tab Sản phẩm ----
    // TV1: dựng tab Sản phẩm: Top 10 bán chạy cạnh doanh thu quý của sản phẩm chọn, bảng quý đầy đủ và doanh thu theo danh mục
    private void TabSanPham(KetQuaBaoCao kq)
    {
        var banChay = kq.Bang["Bán chạy"];
        var bangNam = BangSanPham(kq);
        if (namSP < 0 || namSP >= bangNam.Length) namSP = bangNam.Length - 1;   // mặc định năm cuối của khoảng lọc
        var theoQuy = kq.Bang[bangNam[namSP]];
        int nam = kq.TuNgay.Year + namSP;
        var doanhThu = bangNam.SelectMany(k => kq.Bang[k].AsEnumerable()).Where(r => !r.IsNull("Mã SP"))
            .GroupBy(r => r.Field<int>("Mã SP")).ToDictionary(g => g.Key, g => g.Sum(r => r.Field<decimal>("Tổng")));
        var tatCa = banChay.AsEnumerable().Select(r => (Ma: r.Field<int>("Mã SP"), Ten: r.Field<string>("Sản phẩm")!, So: r.Field<long>("Số lượng"),
            Tien: doanhThu.GetValueOrDefault(r.Field<int>("Mã SP")))).ToArray();
        var top = (sapXepSP == 1 ? tatCa.OrderByDescending(x => x.Tien).ThenBy(x => x.Ma) : tatCa.AsEnumerable()).Take(10).ToArray();
        var quyCuaSP = theoQuy.AsEnumerable().Where(r => !r.IsNull("Mã SP"))
            .ToDictionary(r => r.Field<int>("Mã SP"), r => Enumerable.Range(1, 4).Select(q => r.Field<decimal>($"Q{q}")).ToArray());
        var dong = theoQuy.AsEnumerable().OrderBy(r => r.IsNull("Mã SP")).ThenByDescending(r => r.Field<decimal>("Tổng")).ToArray();
        var quyTatCa = dong.Where(r => r.IsNull("Mã SP")).Select(r => Enumerable.Range(1, 4).Select(q => r.Field<decimal>($"Q{q}")).ToArray()).FirstOrDefault() ?? new decimal[4];
        // -1 = dòng "Tất cả"; mã không còn trong kỳ lọc (hoặc chưa chọn) thì về sản phẩm đứng đầu
        if (maSPChon != -1 && tatCa.All(x => x.Ma != maSPChon)) maSPChon = top.Length > 0 ? top[0].Ma : 0;
        var khoaAnh = khoaAnhSP ??= TaiKhoaAnhSP();
        var anhTop = top.ToDictionary(x => x.Ma, x => TaiAnhSP(khoaAnh.GetValueOrDefault(x.Ma)));

        // ---- hàng 1 bên trái: Top 10 sản phẩm bán chạy; bấm một dòng để xem doanh thu quý của sản phẩm đó ----
        bool tron1Nam = kq.TuNgay.Year == kq.DenNgay.Year && kq.TuNgay.Month == 1 && kq.TuNgay.Day == 1 && kq.DenNgay.Month == 12 && kq.DenNgay.Day == 31;
        string khoang = tron1Nam ? $"trong năm {kq.TuNgay.Year}" : "trong kỳ lọc";
        var bangTop = new BangVe(
            new CotVe("#", 44, 0, false, (g, o, r) =>
            {
                var so = new Rectangle(o.X, o.Y + (o.Height - S(26)) / 2, S(26), S(26));
                Ve.Hop(g, so, S(8), ShopTheme.AccentSoft);
                Ve.Chu(g, (r + 1).ToString(), ShopTheme.Face("Segoe UI Semibold", 9.5f), so, ShopTheme.Accent, TextFormatFlags.HorizontalCenter);
            }),
            new CotVe("Sản phẩm", 0, 2.4f, false, (g, o, r) =>
            {
                int d = S(28); var anh = new Rectangle(o.X, o.Y + (o.Height - d) / 2, d, d);
                VeAnhSP(g, anh, top[r].Ma, top[r].Ten, anhTop.GetValueOrDefault(top[r].Ma));
                Ve.Chu(g, top[r].Ten, ShopTheme.Face("Segoe UI Semibold", 10f), new Rectangle(anh.Right + S(10), o.Y, Math.Max(0, o.Width - d - S(10)), o.Height), ShopTheme.Ink);
            }),
            BangVe.Chu("Đã bán", r => top[r].So.ToString("N0"), rong: 66, phai: true),
            BangVe.Chu("Doanh thu", r => MauThongKe.Tien(top[r].Tien), rong: 128, phai: true, dam: true))
        {
            SoDong = top.Length, CaoDong = 40, Vien = ShopTheme.Surface, AccessibleName = "Top 10 sản phẩm bán chạy"
        };
        var sapXep = new ChonDoan("Số lượng", "Doanh thu") { BackColor = ShopTheme.Surface, Chon = sapXepSP, AccessibleName = "Xếp sản phẩm theo" };
        sapXep.DaChon += (_, _) => { sapXepSP = sapXep.Chon; DungLaiSau(); };
        var theTop = new KhoiVe { AccessibleName = "Top 10 sản phẩm bán chạy" };
        theTop.Controls.Add(bangTop); theTop.Controls.Add(sapXep); theTop.DatGocPhai(sapXep, S(14));
        Button? xem = null;
        if (tatCa.Length > 0)
        {
            xem = ShopTheme.Nut(new Button { Text = $"Xem tất cả {tatCa.Length:N0} sản phẩm đã bán" }, ShopTheme.KieuNut.Chu);
            xem.Click += (_, _) => Chay(() => XemTatCa(kq, banChay));
            theTop.Controls.Add(xem);
        }
        theTop.VeNoiDung = (g, k) => VeDauThe(g, k, "", "Top 10 sản phẩm bán chạy",
            $"Theo {(sapXepSP == 0 ? "số lượng bán" : "doanh thu")} {khoang}", k.Width - sapXep.Left + k.S(12));
        theTop.Resize += (_, _) =>
        {
            bangTop.SetBounds(S(1), S(68), Math.Max(0, theTop.Width - S(2)), bangTop.CaoCan);
            if (xem != null) xem.Location = new Point(S(12), theTop.Height - xem.Height - S(8));
        };

        // ---- hàng 1 bên phải: doanh thu Q1–Q4 của sản phẩm đang chọn ----
        var maTheoMuc = new[] { -1 }.Concat(tatCa.Select(x => x.Ma)).ToArray();
        var chonSP = new ChonMuc(new[] { "Tất cả sản phẩm" }.Concat(tatCa.Select(x => x.Ten)).ToArray()) { BackColor = ShopTheme.Surface };
        chonSP.AccessibleName = "Chọn sản phẩm xem doanh thu theo quý";
        ChonMuc? chonNamQuy = null;
        if (bangNam.Length > 1) { chonNamQuy = TaoChonNam(kq, bangNam.Length, nam); chonNamQuy.AccessibleName = "Chọn năm của biểu đồ theo quý"; }
        var chart = new BieuDoQuySanPham { ThongBaoTrong = $"Chưa có doanh thu trong năm {nam}" };
        var theQuy = new KhoiVe { AccessibleName = "Doanh thu theo quý của sản phẩm" };
        theQuy.Controls.Add(chart); theQuy.Controls.Add(chonSP);
        if (chonNamQuy != null) theQuy.Controls.Add(chonNamQuy);
        bool haiHang = false; int caoDau = S(70);

        // TV1: sản phẩm đang chọn: doanh thu bốn quý của năm đang xem, tên và số lượng đã bán trong kỳ lọc
        (decimal[] Quy, string Ten, long DaBan) DangChon()
        {
            if (maSPChon == -1) return (quyTatCa, "Tất cả sản phẩm", DaBan(kq));
            var sp = tatCa.FirstOrDefault(x => x.Ma == maSPChon);
            return (quyCuaSP.TryGetValue(maSPChon, out var q) ? q : new decimal[4], sp.Ten ?? "Chưa có sản phẩm", sp.So);
        }
        // TV1: xếp bộ chọn lên góc phải hoặc xuống hàng dưới khi thẻ hẹp, rồi đặt vùng biểu đồ giữa đầu thẻ và hai ô tổng
        void XepThePhai()
        {
            int rong = theQuy.Width; if (rong <= 0) return;
            int pW = chonSP.Width + (chonNamQuy == null ? 0 : S(8) + chonNamQuy.Width);
            int tieuW = TextRenderer.MeasureText("Doanh thu theo quý của sản phẩm", ShopTheme.Face("Segoe UI", 12f, FontStyle.Bold)).Width;
            haiHang = rong < S(20 + 40 + 12 + 16 + 18) + tieuW + pW;
            int y = haiHang ? S(68) : S(16), x = haiHang ? S(20) : rong - S(18) - pW;
            chonSP.Location = new Point(x, y);
            if (chonNamQuy != null) chonNamQuy.Location = new Point(x + chonSP.Width + S(8), y);
            caoDau = haiHang ? S(68) + chonSP.Height + S(10) : S(70);
            chart.SetBounds(S(8), caoDau, Math.Max(0, rong - S(16)), Math.Max(0, theQuy.Height - caoDau - S(96)));
            theQuy.Invalidate();
        }
        theQuy.Resize += (_, _) => XepThePhai();
        theQuy.VeNoiDung = (g, k) =>
        {
            var c = DangChon();
            VeDauThe(g, k, "", "Doanh thu theo quý của sản phẩm", "Sản phẩm: " + c.Ten + (bangNam.Length > 1 ? $" · năm {nam}" : ""), haiHang ? k.S(18) : k.Width - chonSP.Left + k.S(12));
            int fy = k.Height - k.S(96), mid = k.Width / 2;
            using (var ke = new Pen(ShopTheme.Line)) { g.DrawLine(ke, k.S(20), fy, k.Width - k.S(20), fy); g.DrawLine(ke, mid, fy + k.S(18), mid, k.Height - k.S(18)); }
            VeToNgan(g, k, new Rectangle(k.S(20), fy + k.S(12), mid - k.S(36), k.S(72)), "", MauThongKe.Tang, MauThongKe.TangNen,
                "Tổng doanh thu sản phẩm", MauThongKe.Tien(c.Quy.Sum()));
            VeToNgan(g, k, new Rectangle(mid + k.S(20), fy + k.S(12), k.Width - mid - k.S(40), k.S(72)), "", ShopTheme.Accent, ShopTheme.AccentSoft,
                "Tổng đã bán", $"{c.DaBan:N0} sản phẩm");
        };

        // ---- bảng đầy đủ theo yêu cầu: doanh thu từng sản phẩm theo quý ----
        var bangQuy = new BangVe(
            new[] { BangVe.Chu("Sản phẩm", r => dong[r].Field<string>("Sản phẩm")!, co: 2.2f, dam: true) }
            .Concat(Enumerable.Range(1, 4).Select(q => BangVe.Chu($"Q{q}", r => MauThongKe.RutGon(dong[r].Field<decimal>($"Q{q}")), co: 0.8f, phai: true)))
            .Append(BangVe.Chu("Tổng", r => MauThongKe.RutGon(dong[r].Field<decimal>("Tổng")), co: 0.9f, phai: true, dam: true)).ToArray())
        {
            Ten = $"Doanh thu theo quý {nam}", Phu = "Bảng đầy đủ theo yêu cầu · chọn dòng để xem biểu đồ", SoDong = dong.Length, CaoDong = 38
        };
        if (bangNam.Length > 1)
        {
            var chonNam = TaoChonNam(kq, bangNam.Length, nam);
            bangQuy.Controls.Add(chonNam); bangQuy.DatGocPhai(chonNam, S(14));
        }

        // ---- đồng bộ lựa chọn giữa bảng Top 10, ô chọn sản phẩm, bảng quý và biểu đồ ----
        bool dangDong = false;
        // TV1: chọn một sản phẩm (-1 = tất cả): ghi nhớ mã, đồng bộ ba nơi chọn rồi vẽ lại biểu đồ và hai ô tổng
        void ChonSP(int ma)
        {
            maSPChon = ma; dangDong = true;
            try
            {
                int vtMuc = Array.IndexOf(maTheoMuc, ma); if (vtMuc >= 0) chonSP.Chon = vtMuc;
                bangTop.Chon = Array.FindIndex(top, x => x.Ma == ma);
                bangQuy.Chon = Array.FindIndex(dong, r => ma == -1 ? r.IsNull("Mã SP") : !r.IsNull("Mã SP") && r.Field<int>("Mã SP") == ma);
            }
            finally { dangDong = false; }
            var c = DangChon();
            chart.DuLieu = c.Quy;
            theQuy.AccessibleDescription = $"{c.Ten}: {MauThongKe.Tien(c.Quy.Sum())} doanh thu, đã bán {c.DaBan:N0}";
            theQuy.Invalidate();
        }
        chonSP.DaChon += (_, _) => { if (!dangDong) ChonSP(maTheoMuc[chonSP.Chon]); };
        bangTop.BamDong = r => ChonSP(top[r].Ma);
        bangQuy.BamDong = r => ChonSP(dong[r].IsNull("Mã SP") ? -1 : dong[r].Field<int>("Mã SP"));
        ChonSP(maSPChon);

        var danhMuc = kq.Bang["Theo danh mục"].AsEnumerable().Select(r => (Ten: r.Field<string>("Danh mục")!, So: r.Field<decimal>("Doanh thu")))
            .OrderByDescending(x => x.So).ToArray();
        var theDM = VeThanhNgang("Doanh thu theo danh mục", "Cả kỳ lọc", danhMuc.Select(x => (x.Ten, x.So, MauThongKe.Tien(x.So), MauThongKe.Thu)).ToArray());
        int caoHang1 = Math.Max(500, 68 + 40 + 40 * Math.Max(1, top.Length) + 6 + 56);
        Them((theTop, 1.05f, caoHang1), (theQuy, 1f, caoHang1));
        Them((bangQuy, 1, 0));
        Them((theDM, 1f, Math.Max(150, 80 + danhMuc.Length * 34)));
    }

    // TV1: ô chọn năm của tab Sản phẩm; chọn xong dựng lại tab theo năm mới
    private ChonMuc TaoChonNam(KetQuaBaoCao kq, int soNam, int nam)
    {
        var chonNam = new ChonMuc(Enumerable.Range(kq.TuNgay.Year, soNam).Select(n => $"Năm {n}").ToArray()) { BackColor = ShopTheme.Surface };
        chonNam.DatMuc(chonNam.Muc.ToArray(), $"Năm {nam}");
        chonNam.DaChon += (_, _) => { namSP = chonNam.Chon; DungLaiSau(); };
        return chonNam;
    }

    // TV1: vẽ đầu thẻ: ô biểu tượng bo góc, tiêu đề đậm và dòng phụ xám; chuaPhai là bề rộng bên phải dành cho bộ chọn
    private static void VeDauThe(Graphics g, KhoiVe k, string bieuTuong, string tieuDe, string phu, int chuaPhai)
    {
        var o = new Rectangle(k.S(20), k.S(14), k.S(40), k.S(40));
        Ve.Hop(g, o, k.S(10), ShopTheme.AccentSoft);
        Ve.BieuTuong(g, bieuTuong, 13, o, ShopTheme.Accent);
        int x = o.Right + k.S(12), w = Math.Max(0, k.Width - x - chuaPhai);
        Ve.Chu(g, tieuDe, ShopTheme.Face("Segoe UI", 12f, FontStyle.Bold), new Rectangle(x, k.S(12), w, k.S(26)), ShopTheme.Ink);
        Ve.Chu(g, phu, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(x, k.S(38), w, k.S(20)), ShopTheme.Muted);
    }

    // TV1: vẽ một ô tổng ở chân thẻ: biểu tượng trong ô màu, nhãn xám và số lớn đậm vừa bề rộng
    private static void VeToNgan(Graphics g, KhoiVe k, Rectangle vung, string bieuTuong, Color mau, Color nen, string nhan, string giaTri)
    {
        var o = new Rectangle(vung.X, vung.Y + (vung.Height - k.S(44)) / 2, k.S(44), k.S(44));
        Ve.Hop(g, o, k.S(10), nen);
        Ve.BieuTuong(g, bieuTuong, 14, o, mau);
        int x = o.Right + k.S(12), w = Math.Max(0, vung.Right - x);
        Ve.Chu(g, nhan, ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(x, vung.Y + k.S(8), w, k.S(22)), ShopTheme.Muted);
        Ve.Chu(g, giaTri, MauThongKe.Vua(g, giaTri, w, 16f, 14f, 12.5f, 11f), new Rectangle(x, vung.Y + k.S(30), w, k.S(32)), ShopTheme.Ink);
    }

    // TV1: vẽ ảnh sản phẩm bo góc (cắt vuông giữa ảnh); chưa có ảnh thì ô giữ chỗ màu nhạt kèm chữ cái đầu của tên
    private static void VeAnhSP(Graphics g, Rectangle r, int ma, string ten, Image? anh)
    {
        int bk = Math.Max(2, r.Width / 5);
        if (anh != null && anh.Width > 0 && anh.Height > 0)
        {
            var luu = g.Save();
            try
            {
                using var path = Ve.BoGoc(r, bk);
                g.SetClip(path, System.Drawing.Drawing2D.CombineMode.Intersect);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                int canh = Math.Min(anh.Width, anh.Height);
                g.DrawImage(anh, r, new Rectangle((anh.Width - canh) / 2, (anh.Height - canh) / 2, canh, canh), GraphicsUnit.Pixel);
            }
            finally { g.Restore(luu); }
            return;
        }
        Ve.Hop(g, r, bk, VeChung.MauAnh(ma));
        var chu = ten.FirstOrDefault(char.IsLetterOrDigit);
        if (chu != default) Ve.Chu(g, char.ToUpperInvariant(chu).ToString(), ShopTheme.Face("Segoe UI Semibold", 10f), r, Color.FromArgb(100, 116, 139), TextFormatFlags.HorizontalCenter);
    }

    // TV1: nạp một lần khóa ảnh của mọi sản phẩm (một truy vấn, không truy vấn từng dòng); lỗi thì dùng ô giữ chỗ
    private static Dictionary<int, string?> TaiKhoaAnhSP()
    {
        try { return new SanPhamRepository().LayDanhSachHienThi().AsEnumerable().ToDictionary(r => r.Field<int>("MaSP"), r => r.Field<string?>("HinhAnh")); }
        catch (Exception) { return new Dictionary<int, string?>(); }
    }

    // TV1: đọc ảnh sản phẩm từ kho ảnh và ghi vào danh sách để giải phóng khi dựng lại tab; không có ảnh thì trả null
    private Image? TaiAnhSP(string? khoa)
    {
        try
        {
            var path = KhoAnhSanPham.DuongDanDayDu(khoa);
            if (path == null || !File.Exists(path)) return null;
            var anh = AnhSanPham.Doc(path); anhDangDung.Add(anh); return anh;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { return null; }
    }

    // TV1: giải phóng ảnh sản phẩm đã nạp cho tab
    private void GiaiPhongAnh()
    {
        foreach (var anh in anhDangDung) anh.Dispose();
        anhDangDung.Clear();
    }

    // Thẻ danh sách thanh ngang: nhãn, thanh theo tỉ lệ, giá trị
    private static KhoiVe VeThanhNgang(string ten, string phu, (string Nhan, decimal So, string Chu, Color Mau)[] dong)
    {
        var the = new KhoiVe { AccessibleName = ten + ": " + string.Join(", ", dong.Select(d => $"{d.Nhan} {d.Chu}")) };
        the.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, ten, phu);
            if (dong.Length == 0) VeTrong(g, k);
            decimal max = dong.Length == 0 ? 0 : dong.Max(d => d.So);
            var f = ShopTheme.Face("Segoe UI", 9.5f); var fb = ShopTheme.Face("Segoe UI Semibold", 9.5f);
            int wNhan = Math.Min(k.Width * 36 / 100, k.S(180)), wSo = dong.Length == 0 ? 0 : dong.Max(d => Ve.Rong(g, d.Chu, fb)) + k.S(4);
            for (int i = 0; i < dong.Length; i++)
            {
                int y = k.S(72) + i * k.S(34);
                Ve.Chu(g, dong[i].Nhan, f, new Rectangle(k.S(20), y, wNhan, k.S(26)), ShopTheme.Ink);
                int x = k.S(20) + wNhan + k.S(10), w = k.Width - x - wSo - k.S(30);
                BangVe.Thanh(g, new Rectangle(x, y + k.S(7), w, k.S(12)), max == 0 ? 0 : (float)(dong[i].So / max), dong[i].Mau);
                Ve.Chu(g, dong[i].Chu, fb, new Rectangle(k.Width - k.S(20) - wSo, y, wSo, k.S(26)), ShopTheme.Ink, TextFormatFlags.Right);
            }
        };
        return the;
    }

    // ---- tab Trạng thái đơn ----
    private void TabTrangThai(KetQuaBaoCao kq)
    {
        var tt = TrangThai(kq); int tong = tt.Sum(x => x.So);
        var thuTu = new[] { "Hoàn thành", "Chờ xác nhận", "Đã xác nhận", "Đang giao", "Đã hủy" };
        var xep = thuTu.Select(ten => (Ten: ten, So: tt.Where(x => x.Ten == ten).Sum(x => x.So))).ToArray();
        Them(xep.Select(p =>
        {
            var the = new KhoiVe { AccessibleName = $"{p.Ten}: {p.So} đơn" };
            the.VeNoiDung = (g, k) =>
            {
                Ve.Hop(g, new Rectangle(k.S(16), k.S(20), k.S(9), k.S(9)), k.S(5), MauThongKe.TrangThai(p.Ten));
                Ve.Chu(g, p.Ten, ShopTheme.Face("Segoe UI", 10), new Rectangle(k.S(32), k.S(13), k.Width - k.S(38), k.S(22)), ShopTheme.Ink);
                var f = ShopTheme.Face("Segoe UI", 20, FontStyle.Bold);
                var so = p.So.ToString("N0"); int w = Ve.Rong(g, so, f) + 4;
                Ve.Chu(g, so, f, new Rectangle(k.S(16), k.S(40), w, k.S(36)), ShopTheme.Ink);
                Ve.Chu(g, $"đơn · {MauThongKe.PhanTram(p.So, tong)}", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(k.S(16) + w + k.S(6), k.S(46), k.Width - w - k.S(26), k.S(26)), ShopTheme.Muted);
            };
            return ((Control)the, 1f, 92);
        }).ToArray());

        int xong = xep[0].So;
        var tron = new KhoiVe();
        tron.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, "Tỷ lệ trạng thái", $"{tong:N0} đơn trong kỳ");
            int dk = Math.Min(k.S(210), k.Width - k.S(40));
            VeVong(g, new Rectangle((k.Width - dk) / 2, k.S(78), dk, dk), xep, MauThongKe.PhanTram(xong, tong), "tỷ lệ hoàn thành");
        };
        var xuLy = xep.Where(p => p.Ten is "Chờ xác nhận" or "Đã xác nhận" or "Đang giao").ToArray();
        var canXuLy = VeThanhNgang("Đơn chưa hoàn tất", $"{xuLy.Sum(x => x.So):N0} đơn còn cần xử lý trong kỳ",
            xuLy.Select(x => (x.Ten, (decimal)x.So, $"{x.So:N0} đơn", MauThongKe.TrangThai(x.Ten))).ToArray());
        if (PhienDangNhap.CoQuyen(ChucNang.DonHangPOS))
        {
            var mo = ShopTheme.Nut(new Button { Text = "Mở trang Đơn hàng" }, ShopTheme.KieuNut.Chinh);
            mo.Click += (_, _) => Application.OpenForms.OfType<FrmMain>().FirstOrDefault()?.MoTrangDonHang();
            canXuLy.Controls.Add(mo);
            canXuLy.Resize += (_, _) => mo.Location = new Point(S(20), canXuLy.Height - mo.Height - S(20));
        }
        Them((tron, 1f, 320), (canXuLy, 1.4f, 320));
    }

    // TV1: tách doanh số bảng "Theo nhân viên": tổng đội (chỉ đơn có nhân viên), đơn chưa gán nhân viên, số người có doanh thu, TB/người
    public static (decimal TongDoi, decimal ChuaGan, int SoNguoi, decimal TrungBinh) TongDoiNhanVien(KetQuaBaoCao kq)
    {
        var dong = Nhom(kq, "Theo nhân viên");
        decimal tongDoi = dong.Where(x => x.Ma != null).Sum(x => x.Tong);
        decimal chuaGan = dong.Where(x => x.Ma == null).Sum(x => x.Tong);
        int soNguoi = dong.Count(x => x.Ma != null && x.Tong > 0);
        return (tongDoi, chuaGan, soNguoi, soNguoi > 0 ? Math.Round(tongDoi / soNguoi) : 0m);
    }

    // ---- tab Nhân viên ----
    // TV1: hiện cột năm của nhân viên và tách đơn chưa gán khỏi tổng đội (DSK-09)
    private void TabNhanVien(KetQuaBaoCao kq)
    {
        const string tenBang = "Theo nhân viên";
        var tatCa = Nhom(kq, tenBang);
        decimal tong = tatCa.Sum(x => x.Tong);                              // tổng doanh thu cả kỳ (mẫu số của tỷ trọng)
        var (tongDoi, chuaGan, soNguoi, trungBinh) = TongDoiNhanVien(kq);   // tổng/TB chỉ tính đơn có nhân viên
        var coTen = tatCa.Where(x => x.Ma != null && x.Tong > 0).ToArray();
        var huyChuong = new[] { Color.FromArgb(240, 180, 0), Color.FromArgb(148, 163, 184), Color.FromArgb(205, 127, 50) };
        var the = coTen.Take(3).Select((p, i) =>
        {
            var o = new KhoiVe { AccessibleName = $"Hạng {i + 1}: {p.Ten}", Vien = i == 0 ? Color.FromArgb(246, 196, 120) : ShopTheme.Line };
            o.VeNoiDung = (g, k) =>
            {
                var anh = new Rectangle(k.S(18), k.S(18), k.S(46), k.S(46));
                VeChung.AnhDaiDien(g, anh, p.Ten);
                var hang = new Rectangle(anh.Right - k.S(16), anh.Bottom - k.S(16), k.S(20), k.S(20));
                Ve.Hop(g, hang, k.S(10), huyChuong[i]);
                Ve.Chu(g, (i + 1).ToString(), ShopTheme.Face("Segoe UI Semibold", 8.5f), hang, Color.White, TextFormatFlags.HorizontalCenter);
                Ve.Chu(g, p.Ten, ShopTheme.Face("Segoe UI Semibold", 10.5f), new Rectangle(anh.Right + k.S(12), anh.Y, k.Width - anh.Right - k.S(18), anh.Height), ShopTheme.Ink);
                var tien = MauThongKe.Tien(p.Tong);
                Ve.Chu(g, tien, MauThongKe.Vua(g, tien, k.Width - k.S(30), 15f, 13f, 11.5f), new Rectangle(k.S(18), k.S(78), k.Width - k.S(26), k.S(28)), ShopTheme.Accent);
                Ve.Chu(g, $"{MauThongKe.PhanTram(p.Tong, tong)} doanh thu", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(k.S(18), k.S(108), k.Width - k.S(26), k.S(20)), ShopTheme.Muted);
            };
            return ((Control)o, 1f, 142);
        }).ToList();
        var doi = new KhoiVe { Nen = ShopTheme.Accent, Vien = ShopTheme.Accent, AccessibleName = "Tổng của đội" };
        doi.VeNoiDung = (g, k) =>
        {
            var phu = Color.FromArgb(200, 214, 240);
            Ve.Chu(g, "Tổng của đội", ShopTheme.Face("Segoe UI", 10), new Rectangle(k.S(18), k.S(18), k.Width - k.S(26), k.S(22)), phu);
            var tien = MauThongKe.Tien(tongDoi);
            Ve.Chu(g, tien, MauThongKe.Vua(g, tien, k.Width - k.S(30), 18f, 15f, 12.5f), new Rectangle(k.S(18), k.S(44), k.Width - k.S(26), k.S(32)), Color.White);
            Ve.Chu(g, $"{soNguoi:N0} nhân viên có doanh thu", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(k.S(18), k.S(78), k.Width - k.S(26), k.S(20)), phu);
            if (soNguoi > 0) Ve.Chu(g, $"TB {MauThongKe.Tien(trungBinh)} / người", ShopTheme.Face("Segoe UI Semibold", 9.5f),
                new Rectangle(k.S(18), k.S(108), k.Width - k.S(26), k.S(20)), Color.White);
        };
        the.Add((doi, 1f, 142));
        if (chuaGan > 0)
        {
            // đơn không ghi nhân viên: thẻ riêng, không cộng vào "Tổng của đội"
            var khac = new KhoiVe { AccessibleName = "Chưa gán nhân viên", Vien = ShopTheme.Line };
            khac.VeNoiDung = (g, k) =>
            {
                Ve.Chu(g, "Chưa gán nhân viên", ShopTheme.Face("Segoe UI Semibold", 10.5f), new Rectangle(k.S(18), k.S(18), k.Width - k.S(26), k.S(22)), ShopTheme.Ink);
                var tien = MauThongKe.Tien(chuaGan);
                Ve.Chu(g, tien, MauThongKe.Vua(g, tien, k.Width - k.S(30), 15f, 13f, 11.5f), new Rectangle(k.S(18), k.S(48), k.Width - k.S(26), k.S(28)), ShopTheme.Accent);
                Ve.Chu(g, $"{MauThongKe.PhanTram(chuaGan, tong)} doanh thu", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(k.S(18), k.S(80), k.Width - k.S(26), k.S(20)), ShopTheme.Muted);
                Ve.Chu(g, "Không tính vào tổng đội", ShopTheme.Face("Segoe UI", 9.5f), new Rectangle(k.S(18), k.S(108), k.Width - k.S(26), k.S(20)), ShopTheme.Muted);
            };
            the.Add((khac, 1f, 142));
        }
        // luôn chia 4 cột để thẻ không bị kéo giãn khi ít nhân viên
        while (the.Count < 4) the.Add((new Panel { BackColor = ShopTheme.Background }, 1f, 142));
        Them(the.ToArray());

        var veThanh = tatCa.Where(x => x.Tong > 0).Take(10).ToArray();
        Them((VeThanhNgang("Doanh thu theo nhân viên", veThanh.Length < tatCa.Count(x => x.Tong > 0) ? "10 người cao nhất" : "Cả kỳ lọc",
            veThanh.Select(x => (x.Ten, x.Tong, MauThongKe.Tien(x.Tong), MauThongKe.Thu)).ToArray()), 1f, Math.Max(150, 80 + veThanh.Length * 34)));
        Them((BangNhom(kq.Bang[tenBang], "Nhân viên", "Chi tiết theo nhân viên", tatCa, tong), 1f, 0));
    }

    // TV1: lấy các cột doanh thu từng năm theo thứ tự của bảng xuất Excel
    private static string[] LayCotNam(DataTable bang)
        => bang.Columns.Cast<DataColumn>()
            .Where(c => c.DataType == typeof(decimal) && int.TryParse(c.ColumnName, out _))
            .Select(c => c.ColumnName).ToArray();

    // TV1: dựng bảng xếp hạng có đủ cột năm và cuộn ngang khi cần
    private BangCuonNgang BangNhom(DataTable duLieu, string cotTen, string ten, (int? Ma, string Ten, DataRow Dong, decimal Tong)[] tatCa, decimal tong)
    {
        var hien = tatCa.Take(ToiDaDong).ToArray();
        decimal lonNhat = hien.Length == 0 ? 0 : hien.Max(x => x.Tong);
        var cotNam = LayCotNam(duLieu);
        var cot = new List<CotVe>
        {
            BangVe.Chu("#", r => (r + 1).ToString(), rong: 44),
            new(cotTen, 0, 2f, false, (g, o, r) =>
            {
                int d = S(32);
                VeChung.AnhDaiDien(g, new Rectangle(o.X, o.Y + (o.Height - d) / 2, d, d), hien[r].Ten);
                Ve.Chu(g, hien[r].Ten, ShopTheme.Face("Segoe UI Semibold", 10), new Rectangle(o.X + d + S(10), o.Y, o.Width - d - S(10), o.Height), ShopTheme.Ink);
            })
        };
        foreach (var nam in cotNam)
            cot.Add(BangVe.Chu(nam, r => MauThongKe.RutGon(hien[r].Dong.Field<decimal>(nam)), co: 0.8f, phai: true));
        cot.Add(BangVe.Chu("Doanh thu", r => MauThongKe.Tien(hien[r].Tong), co: 1.2f, phai: true, dam: true));
        cot.Add(BangVe.TyTrong("Tỷ trọng", r => hien[r].Tong, () => tong, () => lonNhat, co: 1.4f));
        var bang = new BangVe(cot.ToArray())
        {
            Ten = ten, Phu = hien.Length < tatCa.Length ? $"Hiện {hien.Length} dòng đầu trong {tatCa.Length}; xuất Excel để xem đủ" : null,
            SoDong = hien.Length, CaoDong = 48
        };
        return new BangCuonNgang(bang, S(500 + 80 * cotNam.Length));
    }

    // TV1: hiện thống kê khách hàng và các cột năm từ bảng báo cáo
    private void TabKhachHang(KetQuaBaoCao kq)
    {
        const string tenBang = "Theo khách hàng";
        var tatCa = Nhom(kq, tenBang);
        var khach = tatCa.Where(x => x.Ma != null && x.Tong > 0).ToArray();
        decimal tong = tatCa.Sum(x => x.Tong), coTaiKhoan = khach.Sum(x => x.Tong), vangLai = tong - coTaiKhoan;
        // TV1: dựng thẻ chỉ số cho tab khách hàng
        KhoiVe The(string icon, string ten, string so, string ghiChu, Color mau, Color nen)
        {
            var k = new KhoiVe(); VeThe(k, icon, ten, so, ghiChu, mau, nen, ShopTheme.Ink); return k;
        }
        Them((The("\uE716", "Khách đã mua", khach.Length.ToString("N0"), "Khách có tài khoản", ShopTheme.Accent, ShopTheme.AccentSoft), 1f, 108),
             (The("\uE7BF", "Doanh thu từ khách", MauThongKe.Tien(coTaiKhoan), $"{MauThongKe.PhanTram(coTaiKhoan, tong)} doanh thu", MauThongKe.Tang, MauThongKe.TangNen), 1f, 108),
             (The("\uE8C7", "Chi tiêu TB / khách", khach.Length == 0 ? "—" : MauThongKe.Tien(Math.Round(coTaiKhoan / khach.Length)), $"Trên {khach.Length:N0} khách đã mua", ShopTheme.Accent, ShopTheme.AccentSoft), 1f, 108),
             (The("\uE77B", "Khách vãng lai", MauThongKe.Tien(vangLai), $"{MauThongKe.PhanTram(vangLai, tong)} doanh thu", ShopTheme.Warn, ShopTheme.Current.WarnBg), 1f, 108));

        var dau = khach.Take(6).ToArray();
        var topThanh = VeThanhNgang("Khách chi tiêu nhiều nhất", "Cả kỳ lọc", dau.Select(x => (x.Ten, x.Tong, MauThongKe.Tien(x.Tong), MauThongKe.Thu)).ToArray());
        (string Ten, int So, Color Mau)[] muc =
        [
            ("Từ 5 triệu", khach.Count(x => x.Tong >= 5_000_000), ShopTheme.Warn),
            ("2 – dưới 5 triệu", khach.Count(x => x.Tong >= 2_000_000 && x.Tong < 5_000_000), Color.FromArgb(52, 64, 84)),
            ("Dưới 2 triệu", khach.Count(x => x.Tong < 2_000_000), MauThongKe.Thu)
        ];
        var phanKhuc = VeThanhNgang("Phân khúc khách hàng", "Theo tổng chi tiêu trong kỳ", muc.Select(x => (x.Ten, (decimal)x.So, x.So.ToString("N0"), x.Mau)).ToArray());
        Them((topThanh, 1.3f, 290), (phanKhuc, 1f, 290));
        Them((BangNhom(kq.Bang[tenBang], "Khách hàng", "Top khách hàng", khach, tong), 1f, 0));
    }

    // TV1: mo danh sach day du san pham da ban trong ky
    private void XemTatCa(KetQuaBaoCao kq, DataTable dt)
    {
        using var form = new Form { Text = "Tất cả sản phẩm đã bán", Size = new Size(760, 570), MinimumSize = new Size(520, 360) };
        var grid = Sv4Ui.Luoi();
        grid.DataBindingComplete += (_, _) => CanGiuaSo(grid);
        grid.DataSource = dt;
        form.Controls.Add(grid);
        form.Controls.Add(new Label
        {
            Text = $"{kq.TuNgay:dd/MM/yyyy} – {kq.DenNgay:dd/MM/yyyy} | {kq.LoaiBan} | {dt.Rows.Count:N0} mặt hàng",
            Dock = DockStyle.Top, Height = 42, Padding = new Padding(12, 10, 0, 0)
        });
        ShopTheme.Apply(form);
        form.ShowDialog(this);
    }

    // Cột số (số lượng, mã) canh giữa cùng tiêu đề; chạy sau định dạng chung (vốn canh phải số)
    private static void CanGiuaSo(DataGridView grid)
    {
        foreach (DataGridViewColumn c in grid.Columns)
        {
            var t = Nullable.GetUnderlyingType(c.ValueType ?? typeof(string)) ?? c.ValueType;
            if (t != typeof(decimal) && t != typeof(int) && t != typeof(long) && t != typeof(double)) continue;
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
    }

    // CO-06: bảng "Quý — doanh thu" của dòng đang chọn (chưa chọn thì lấy dòng đầu); không có dòng thì bảng rỗng.
    public static DataTable QuyCuaDong(DataTable nguon,DataGridView? grid,DataRow? dong=null)
    {
        var row=dong ?? (grid?.CurrentRow?.DataBoundItem as DataRowView)?.Row ?? nguon.Rows.Cast<DataRow>().FirstOrDefault();
        var kq=new DataTable();kq.Columns.Add("Quý",typeof(string));
        kq.Columns.Add(row==null?"Doanh thu":$"Doanh thu — {Convert.ToString(row["Sản phẩm"])}",typeof(decimal));
        if(row!=null)for(int q=1;q<=4;q++)kq.Rows.Add($"Quý {q}",row.IsNull($"Q{q}")?0m:row.Field<decimal>($"Q{q}"));
        return kq;
    }
    private void Xuat(bool pdf)
    {
        var kq=ketQua??throw new InvalidOperationException("Hãy xem báo cáo trước.");
        using var d=new SaveFileDialog { Filter=pdf?"PDF|*.pdf":"Excel|*.xlsx",FileName=$"BaoCao_{kq.TuNgay:yyyyMMdd}_{kq.DenNgay:yyyyMMdd}."+(pdf?"pdf":"xlsx") };
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        GhiBaoCao(d.FileName,kq,pdf);
    }
    private async void GhiBaoCao(string path,KetQuaBaoCao kq,bool pdf)
    {
        var success=await ShopTheme.Load(this,()=> { if(pdf)XuatTaiLieu.BaoCaoPdf(path,kq);else XuatTaiLieu.Excel(path,kq);return true; },_=>{});
        if(success)MessageBox.Show(this,"Đã xuất kết quả đang hiển thị, gồm bộ lọc và quy tắc thống kê.");
    }
}
