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
    private int sapXepSP, namSP = -1, namNV = -1;
    private bool boCucHep;
    // Cách chọn kỳ của kết quả đang xem (cùng quy ước soThang), dùng để tự chọn đơn vị thời gian
    private int soThangDaNap;
    private KetQuaBaoCao? ketQua;
    // Ảnh thumbnail của tab Sản phẩm: nạp khi dựng tab, giải phóng khi dựng lại tab hoặc đóng form
    private readonly List<Image> anhDangDung = new();
    private Dictionary<int, string?>? khoaAnhSP;
    private const ChucNang Quyen=ChucNang.ThongKeBinhLuan;
    private readonly BoNhoPhien<(DateTime, DateTime, string?, bool), KetQuaBaoCao> boNho = new(BoNhoPhien<int, int>.ThoiHanMacDinh);

    public string? PhuDe => ketQua == null ? null : $"{(ketQua.TuNgay.Date == ketQua.DenNgay.Date ? ketQua.TuNgay.ToString("dd/MM/yyyy") : $"{ketQua.TuNgay:dd/MM/yyyy} – {ketQua.DenNgay:dd/MM/yyyy}")} · {(ketQua.LoaiBan == "Tất cả" ? "Tất cả kênh bán" : "Kênh " + ketQua.LoaiBan)}";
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
        foreach (var (ten, thang) in new[] { ("Theo quý", 0), ("3 tháng", 3), ("6 tháng", 6), ("9 tháng", 9), ("12 tháng", 12), ("Ngày", -2), ("Tùy chọn", -1) })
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
        cuon.ClientSizeChanged += (_, _) => { SapXep(); KiemTraBoCuc(); };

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
            oKhoang.Visible = thang == -1;
            SapThanhLoc();
            if (thang != -1) Chay(Nap);
            else tu.Focus();
        };
        return nut;
    }

    // TV1: xếp thanh lọc: nhóm chọn kỳ, ô năm hoặc khoảng tháng (preset Ngày không có ô nào), kênh bán; nút xem bên phải, thiếu chỗ thì xuống hàng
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
        Control o = soThang == -1 ? oKhoang : oNam;
        bool coO = soThang is -1 or 0;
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
    // TV1: tính khoảng ngày thống kê theo cách chọn kỳ: -2 hôm nay, 0 cả năm, >0 N tháng gần nhất, -1 khoảng tháng tự chọn
    internal static (DateTime Tu, DateTime Den) KhoangTheoKy(int soThang, int nam, DateTime tuChon, DateTime denChon, DateTime homNay)
    {
        if (soThang == -2) return (homNay.Date, homNay.Date);
        var dauThang = new DateTime(homNay.Year, homNay.Month, 1);
        var from = soThang == 0 ? new DateTime(nam, 1, 1) : soThang > 0 ? dauThang.AddMonths(1 - soThang) : new DateTime(tuChon.Year, tuChon.Month, 1);
        var thangCuoi = soThang == 0 ? from.AddMonths(11) : soThang > 0 ? dauThang : new DateTime(denChon.Year, denChon.Month, 1);
        return (from, thangCuoi.AddMonths(1).AddDays(-1));
    }

    // SV4: nạp thành công mới thay kết quả, bảng và biểu đồ cùng dùng snapshot này.
    // TV1: nap bao cao theo ky va kenh ban da chon
    private async void Nap()
    {
        henNapNam.Stop();
        var theoQuy = soThang == 0;
        soThangDaNap = soThang;
        var (from, to) = KhoangTheoKy(soThang, (int)nam.Value, tu.Value, den.Value, DateTime.Today);
        if (from > to)
        {
            MessageBox.Show(this, "Tháng bắt đầu phải trước hoặc bằng tháng kết thúc.", "Kỳ thống kê", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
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
        if (cu == null || cu.TuNgay != kq.TuNgay || cu.DenNgay != kq.DenNgay) { namSP = -1; namNV = -1; }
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
    private static string TenKy(KetQuaBaoCao kq) => kq.TuNgay.Date == kq.DenNgay.Date ? "ngày" : ThuChi(kq).FirstOrDefault().Ky?.StartsWith('Q') == true ? "quý" : "tháng";

    // TV1: tự chọn đơn vị tab Theo thời gian từ cách chọn kỳ: 0 ngày, 1 tháng, 2 quý
    internal static int DonViTheoKy(int soThang, DateTime tu, DateTime den)
    {
        if (soThang == -2) return 0;
        if (soThang == 0) return 2;
        if (soThang > 0) return 1;
        int soThangKhoang = (den.Year - tu.Year) * 12 + den.Month - tu.Month + 1;
        return soThangKhoang <= 2 ? 0 : soThangKhoang <= 24 ? 1 : 2;
    }
    // Cách chia kỳ của biểu đồ tab Sản phẩm / Nhân viên
    internal enum CheDoBieuDo { Ngay, Thang, Quy }

    // TV1: chọn cách chia kỳ cho biểu đồ Sản phẩm / Nhân viên: lọc đúng một ngày thì theo ngày; nút Năm hoặc khoảng hơn 12 tháng thì theo quý; còn lại (3/6/9/12 tháng, tùy chọn ngắn) theo từng tháng trong khoảng
    internal static (CheDoBieuDo CheDo, DateTime[] Thang) KyBieuDo(int soThang, DateTime tu, DateTime den)
    {
        if (tu.Date == den.Date) return (CheDoBieuDo.Ngay, [new DateTime(tu.Year, tu.Month, 1)]);
        int soThangKhoang = (den.Year - tu.Year) * 12 + den.Month - tu.Month + 1;
        if (soThang == 0 || soThangKhoang > 12) return (CheDoBieuDo.Quy, []);
        var dau = new DateTime(tu.Year, tu.Month, 1);
        return (CheDoBieuDo.Thang, Enumerable.Range(0, soThangKhoang).Select(dau.AddMonths).ToArray());
    }

    // TV1: nhãn tháng; khoảng vắt qua hai năm thì kèm năm ("T4/26", "Tháng 4/2026") để không nhầm
    internal static string NhanThang(DateTime thang, bool ngan, bool kemNam) =>
        ngan ? (kemNam ? $"T{thang.Month}/{thang.Year % 100:00}" : $"T{thang.Month}") : (kemNam ? $"Tháng {thang.Month}/{thang.Year}" : $"Tháng {thang.Month}");

    // TV1: doanh thu theo tháng gom theo mã: tên và mảng doanh thu khớp thứ tự các tháng, xếp tổng giảm dần
    private static (int Ma, string Ten, decimal[] So)[] TheoThang(IReadOnlyList<DoanhThuThang> nguon, DateTime[] thang) =>
        nguon.GroupBy(x => x.Ma)
            .Select(g => (g.Key, g.First().Ten, thang.Select(t => g.Where(x => x.Thang == t).Sum(x => x.Tien)).ToArray()))
            .Where(x => x.Item3.Sum() > 0)
            .OrderByDescending(x => x.Item3.Sum()).ThenBy(x => x.Key).ToArray();

    // TV1: thẻ chứa một biểu đồ: tiêu đề + dòng phụ, bộ chọn năm (nếu có) ở góc phải hoặc xuống hàng khi hẹp, biểu đồ chiếm phần còn lại
    private KhoiVe TheBieuDo(string ten, string phu, Control bieuDo, ChonMuc? chon)
    {
        var the = new KhoiVe { AccessibleName = ten, AccessibleDescription = bieuDo.AccessibleName };
        the.Controls.Add(bieuDo);
        if (chon != null) the.Controls.Add(chon);
        bool haiHang = false;
        the.Resize += (_, _) =>
        {
            int rong = the.Width; if (rong <= 0) return;
            int pW = chon?.Width ?? 0;
            int tieuW = TextRenderer.MeasureText(ten, ShopTheme.Face("Segoe UI", 12f, FontStyle.Bold)).Width;
            haiHang = chon != null && rong < S(20 + 40 + 12 + 16 + 18) + tieuW + pW;
            if (chon != null) chon.Location = haiHang ? new Point(S(20), S(68)) : new Point(rong - S(18) - pW, S(16));
            int caoDau = haiHang ? S(68) + chon!.Height + S(10) : S(70);
            bieuDo.SetBounds(S(12), caoDau, Math.Max(0, rong - S(24)), Math.Max(0, the.Height - caoDau - S(14)));
            the.Invalidate();
        };
        the.VeNoiDung = (g, k) => VeDauThe(g, k, "", ten, phu, haiHang || chon == null ? k.S(18) : k.Width - chon.Left + k.S(12));
        return the;
    }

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

    // TV1: trang hẹp (dưới 1000 đơn vị thiết kế) thì các tab Nhân viên và Khách hàng xếp các thẻ thành một cột
    private bool TrangHep() => cuon.ClientSize.Width < S(1000);

    // TV1: dựng lại tab Nhân viên / Khách hàng khi bề rộng vượt ngưỡng hẹp–rộng để bố cục luôn vừa
    private void KiemTraBoCuc()
    {
        if (ketQua != null && tabs.Chon is 4 or 5 && TrangHep() != boCucHep) DungLaiSau();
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
    }

    private static void VeTrong(Graphics g, KhoiVe k) =>
        Ve.Chu(g, "Chưa có dữ liệu trong kỳ", ShopTheme.Face("Segoe UI", 10), new Rectangle(0, k.S(56), k.Width, k.Height - k.S(70)), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);

    // TV1: biểu đồ vành khuyên số đơn theo trạng thái, chữ lớn ở giữa
    private static void VeVong(Graphics g, Rectangle o, (string Ten, int So)[] phan, string giua, string duoi) =>
        VeVongMau(g, o, phan.Select(x => ((decimal)x.So, MauThongKe.TrangThai(x.Ten))).ToArray(), giua, duoi);

    // TV1: vẽ vành khuyên theo các phần có màu riêng; chữ lớn ở giữa tự thu nhỏ cho vừa lòng vành, dòng nhỏ phía dưới
    private static void VeVongMau(Graphics g, Rectangle o, (decimal So, Color Mau)[] phan, string giua, string duoi)
    {
        decimal tong = phan.Sum(x => x.So);
        float day = o.Width * 0.17f;
        var vong = RectangleF.Inflate(o, -day / 2, -day / 2);
        using (var nen = new Pen(MauThongKe.Nhat, day)) g.DrawEllipse(nen, vong);
        float goc = -90; bool nhieu = phan.Count(x => x.So > 0) > 1;
        foreach (var (so, mau) in phan.Where(x => x.So > 0))
        {
            float quet = 360f * (float)(so / tong);
            using var but = new Pen(mau, day);
            g.DrawArc(but, vong, goc, Math.Max(0.5f, quet - (nhieu ? 1.5f : 0)));
            goc += quet;
        }
        bool lon = o.Width > 150;
        var f = MauThongKe.Vua(g, giua, (int)(o.Width * 0.62f), lon ? new[] { 22f, 20f, 17f, 15f, 13f, 11f, 10f } : new[] { 15f, 13f, 11f, 10f, 9f });
        var fDuoi = ShopTheme.Face("Segoe UI", lon ? 9f : 8f);
        int cao = f.Height, caoDuoi = fDuoi.Height, tren = o.Y + (o.Height - cao - caoDuoi) / 2;
        Ve.Chu(g, giua, f, new Rectangle(o.X, tren, o.Width, cao), ShopTheme.Ink, TextFormatFlags.HorizontalCenter);
        Ve.Chu(g, duoi, fDuoi, new Rectangle(o.X + o.Width / 6, tren + cao - 2, o.Width * 2 / 3, caoDuoi), ShopTheme.Muted, TextFormatFlags.HorizontalCenter);
    }

    // ---- tab Theo thời gian ----
    private const int ToiDaDong = 100;
    // TV1: dựng tab Theo thời gian: biểu đồ doanh thu theo kỳ và bảng chi tiết; đơn vị kỳ tự chọn theo cách chọn kỳ
    private void TabThoiGian(KetQuaBaoCao kq)
    {
        int cheDoKy = DonViTheoKy(soThangDaNap, kq.TuNgay, kq.DenNgay);
        var tenBang = new[] { "Theo ngày", "Theo tháng", "Theo quý" }[cheDoKy];
        var soTheoKy = kq.Bang[tenBang].AsEnumerable().ToDictionary(r => r.Field<string>("Kỳ")!, r => r.Field<decimal>("Doanh thu"));
        var ky = new List<(string Nhan, decimal So)>();
        var vi = System.Globalization.CultureInfo.InvariantCulture;
        if (cheDoKy == 0)
            for (var d = kq.TuNgay.Date; d <= kq.DenNgay.Date; d = d.AddDays(1))
                ky.Add((d.ToString("dd/MM/yyyy", vi), soTheoKy.GetValueOrDefault(d.ToString("yyyy-MM-dd", vi))));
        else if (cheDoKy == 1)
            for (var d = new DateTime(kq.TuNgay.Year, kq.TuNgay.Month, 1); d <= kq.DenNgay; d = d.AddMonths(1))
                ky.Add((d.ToString("MM/yyyy", vi), soTheoKy.GetValueOrDefault(d.ToString("yyyy-MM", vi))));
        else
            for (var d = new DateTime(kq.TuNgay.Year, (kq.TuNgay.Month - 1) / 3 * 3 + 1, 1); d <= kq.DenNgay; d = d.AddMonths(3))
                ky.Add(($"Q{(d.Month - 1) / 3 + 1}/{d.Year}", soTheoKy.GetValueOrDefault($"{d.Year}-Q{(d.Month - 1) / 3 + 1}")));
        var donVi = new[] { "ngày", "tháng", "quý" }[cheDoKy];
        // Nhiều kỳ quá thì chỉ hiện các kỳ gần nhất; tổng vẫn tính đủ
        var hien = ky.Skip(Math.Max(0, ky.Count - ToiDaDong)).ToArray();
        decimal tong = ky.Sum(x => x.So);

        var bieuDo = new BieuDoKy($"Doanh thu theo {donVi}", cheDoKy == 0 ? "Đơn hoàn thành theo ngày lập, gồm cả ngày chưa có doanh thu" : "Đơn hoàn thành theo ngày lập",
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
    // TV1: dựng tab Sản phẩm: Top 10 bán chạy cạnh biểu đồ Top 5 sản phẩm (chia kỳ theo bộ lọc) và doanh thu theo danh mục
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
        var khoaAnh = khoaAnhSP ??= TaiKhoaAnhSP();
        var anhTop = top.ToDictionary(x => x.Ma, x => TaiAnhSP(khoaAnh.GetValueOrDefault(x.Ma)));

        // ---- hàng 1 bên trái: Top 10 sản phẩm bán chạy ----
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
        theTop.VeNoiDung = (g, k) => VeDauThe(g, k, "", "Top 10 sản phẩm bán chạy",
            $"Theo {(sapXepSP == 0 ? "số lượng bán" : "doanh thu")} {khoang}", k.Width - sapXep.Left + k.S(12));
        theTop.Resize += (_, _) => bangTop.SetBounds(S(1), S(68), Math.Max(0, theTop.Width - S(2)), bangTop.CaoCan);

        // ---- hàng 1 bên phải: biểu đồ Top 5 sản phẩm, chia kỳ theo bộ lọc (ngày / tháng / quý) ----
        var theQuy = TheTopSanPham(kq, theoQuy, nam, bangNam.Length);

        var danhMuc = kq.Bang["Theo danh mục"].AsEnumerable().Select(r => (Ten: r.Field<string>("Danh mục")!, So: r.Field<decimal>("Doanh thu")))
            .OrderByDescending(x => x.So).ToArray();
        var theDM = VeThanhNgang("Doanh thu theo danh mục", "Cả kỳ lọc", danhMuc.Select(x => (x.Ten, x.So, MauThongKe.Tien(x.So), MauThongKe.Thu)).ToArray());
        int caoHang1 = Math.Max(500, 68 + 40 + 40 * Math.Max(1, top.Length) + 6 + 12);
        Them((theTop, 1.05f, caoHang1), (theQuy, 1f, caoHang1));
        Them((theDM, 1f, Math.Max(150, 80 + danhMuc.Length * 34)));
    }

    // TV1: thẻ Top 5 sản phẩm theo bộ lọc: một ngày → thanh ngang Top 5 trong ngày; ≤ 6 tháng → cột nhóm Top 5 từng tháng; 7–12 tháng → bảng nhiệt Top 5 cả kỳ × tháng; năm hoặc hơn 12 tháng → cột nhóm Top 5 từng quý kèm chọn năm
    private KhoiVe TheTopSanPham(KetQuaBaoCao kq, DataTable theoQuy, int nam, int soNam)
    {
        var (cheDo, thang) = KyBieuDo(soThangDaNap, kq.TuNgay, kq.DenNgay);
        string khoangLoc = $"{kq.TuNgay:dd/MM/yyyy} – {kq.DenNgay:dd/MM/yyyy}";
        if (cheDo == CheDoBieuDo.Ngay)
        {
            var trongNgay = TheoThang(kq.SanPhamTheoThang, thang).Take(BieuDoTopKy.SoHang).ToArray();
            return VeThanhNgang($"Top 5 sản phẩm ngày {kq.TuNgay:dd/MM/yyyy}", "Chỉ một ngày nên không chia kỳ · xếp theo doanh thu trong ngày",
                trongNgay.Select((x, i) => (x.Ten, x.So[0], MauThongKe.Tien(x.So[0]), MauThongKe.HangTop[i])).ToArray());
        }
        if (cheDo == CheDoBieuDo.Thang)
        {
            bool kemNam = thang[0].Year != thang[^1].Year;
            var dong = TheoThang(kq.SanPhamTheoThang, thang);
            if (thang.Length <= 6)
            {
                var cot = new BieuDoTopKy { Ky = thang.Select(t => NhanThang(t, false, kemNam)).ToArray(), ThongBaoTrong = "Chưa có doanh thu trong kỳ lọc" };
                cot.DuLieu = thang.Select((_, i) => dong.Select(x => (x.Ten, x.So[i])).ToArray()).ToArray();
                return TheBieuDo("Top 5 sản phẩm theo tháng", "Xếp theo doanh thu trong từng tháng · " + khoangLoc, cot, null);
            }
            var nhiet = new BieuDoNhiet { Cot = thang.Select(t => NhanThang(t, true, kemNam)).ToArray(), ThongBaoTrong = "Chưa có doanh thu trong kỳ lọc" };
            nhiet.TenCotDayDu = thang.Select(t => NhanThang(t, false, true)).ToArray();
            nhiet.Dong = dong.Take(BieuDoTopKy.SoHang).Select(x => (x.Ten, x.So)).ToArray();
            return TheBieuDo("Top 5 sản phẩm · doanh thu theo tháng", "5 sản phẩm doanh thu cao nhất cả kỳ, ô càng đậm doanh thu càng cao · " + khoangLoc, nhiet, null);
        }
        ChonMuc? chonNam = null;
        if (soNam > 1) { chonNam = TaoChonNam(kq, soNam, nam, i => namSP = i); chonNam.AccessibleName = "Chọn năm của biểu đồ theo quý"; }
        var dongSP = theoQuy.AsEnumerable().Where(r => !r.IsNull("Mã SP")).ToArray();
        var quy = new BieuDoTopKy { ThongBaoTrong = $"Chưa có doanh thu trong năm {nam}" };
        quy.DuLieu = Enumerable.Range(1, 4).Select(q => dongSP.Select(r => (r.Field<string>("Sản phẩm")!, r.Field<decimal>($"Q{q}"))).ToArray()).ToArray();
        return TheBieuDo("Top 5 sản phẩm theo quý", $"Xếp theo doanh thu trong từng quý · năm {nam}", quy, chonNam);
    }

    // TV1: ô chọn năm dùng chung cho biểu đồ theo quý; chọn xong ghi năm mới qua luu rồi dựng lại tab
    private ChonMuc TaoChonNam(KetQuaBaoCao kq, int soNam, int nam, Action<int> luu)
    {
        var chonNam = new ChonMuc(Enumerable.Range(kq.TuNgay.Year, soNam).Select(n => $"Năm {n}").ToArray()) { BackColor = ShopTheme.Surface };
        chonNam.DatMuc(chonNam.Muc.ToArray(), $"Năm {nam}");
        chonNam.DaChon += (_, _) => { luu(chonNam.Chon); DungLaiSau(); };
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

    // TV1: tách doanh số bảng "Theo nhân viên": tổng đội (chỉ đơn có nhân viên), đơn mua online (không có nhân viên), số người có doanh thu, TB/người
    public static (decimal TongDoi, decimal ChuaGan, int SoNguoi, decimal TrungBinh) TongDoiNhanVien(KetQuaBaoCao kq)
    {
        var dong = Nhom(kq, "Theo nhân viên");
        decimal tongDoi = dong.Where(x => x.Ma != null).Sum(x => x.Tong);
        decimal chuaGan = dong.Where(x => x.Ma == null).Sum(x => x.Tong);
        int soNguoi = dong.Count(x => x.Ma != null && x.Tong > 0);
        return (tongDoi, chuaGan, soNguoi, soNguoi > 0 ? Math.Round(tongDoi / soNguoi) : 0m);
    }

    // ---- tab Nhân viên ----
    // TV1: dựng tab Nhân viên: biểu đồ doanh thu theo nhân viên chia kỳ theo bộ lọc (ngày / ≤ 3 tháng cột nhóm / 4–12 tháng bảng nhiệt / năm theo quý), vành cơ cấu doanh thu, top nhân viên và bảng chi tiết
    private void TabNhanVien(KetQuaBaoCao kq)
    {
        boCucHep = TrangHep();
        const string tenBang = "Theo nhân viên";
        var vi = System.Globalization.CultureInfo.InvariantCulture;
        var tatCa = Nhom(kq, tenBang);
        decimal tong = tatCa.Sum(x => x.Tong);                              // tổng doanh thu cả kỳ (mẫu số của tỷ trọng)
        var coTen = tatCa.Where(x => x.Ma != null && x.Tong > 0).ToArray();
        int soNam = kq.DenNgay.Year - kq.TuNgay.Year + 1;
        if (namNV < 0 || namNV >= soNam) namNV = soNam - 1;                 // mặc định năm cuối của khoảng lọc
        int nam = kq.TuNgay.Year + namNV;
        var quyNV = kq.Bang.TryGetValue(BaoCaoService.BangNhanVienQuy, out var bangQuyNV)
            ? bangQuyNV.AsEnumerable().Where(r => !r.IsNull("Mã") && r.Field<string>("Năm") == nam.ToString(vi))
                .ToDictionary(r => r.Field<int>("Mã"), r => Enumerable.Range(1, 4).Select(q => r.Field<decimal>($"Q{q}")).ToArray())
            : new Dictionary<int, decimal[]>();
        const int toiDaCot = 8;
        var (cheDo, thang) = KyBieuDo(soThangDaNap, kq.TuNgay, kq.DenNgay);
        string khoangLoc = $"{kq.TuNgay:dd/MM/yyyy} – {kq.DenNgay:dd/MM/yyyy}";
        KhoiVe bieuDo;
        if (cheDo == CheDoBieuDo.Ngay)
        {
            // một ngày: thanh ngang doanh thu từng nhân viên trong ngày, không chia kỳ
            bieuDo = VeThanhNgang($"Doanh thu nhân viên ngày {kq.TuNgay:dd/MM/yyyy}", "Chỉ một ngày nên không chia kỳ",
                coTen.Take(toiDaCot).Select(x => (x.Ten, x.Tong, MauThongKe.Tien(x.Tong), MauThongKe.Thu)).ToArray());
        }
        else if (cheDo == CheDoBieuDo.Thang && thang.Length <= 3)
        {
            // tối đa 3 tháng: mỗi nhân viên một nhóm cột, mỗi tháng một cột (tháng cũ nhạt → tháng mới đậm)
            bool kemNam = thang[0].Year != thang[^1].Year;
            var theoThang = TheoThang(kq.NhanVienTheoThang, thang);
            var hienT = theoThang.Take(toiDaCot).ToArray();
            var mauThang = new[] { MauThongKe.HangTop[4], MauThongKe.HangTop[2], MauThongKe.HangTop[0] }.Skip(3 - thang.Length).ToArray();
            bieuDo = new BieuDoKy("Doanh thu theo nhân viên",
                $"So sánh {thang.Length} tháng của từng người · {khoangLoc}" + (hienT.Length < theoThang.Length ? $" · {hienT.Length} người cao nhất" : ""),
                hienT.Select(x => x.Ten).ToArray(), false,
                thang.Select((t, i) => (NhanThang(t, false, kemNam), mauThang[i], hienT.Select(x => x.So[i]).ToArray())).ToArray())
            { HienNhanCot = false };
        }
        else if (cheDo == CheDoBieuDo.Thang)
        {
            // 4–12 tháng: bảng nhiệt nhân viên × tháng
            bool kemNam = thang[0].Year != thang[^1].Year;
            var theoThang = TheoThang(kq.NhanVienTheoThang, thang);
            var nhiet = new BieuDoNhiet { Cot = thang.Select(t => NhanThang(t, true, kemNam)).ToArray(), ThongBaoTrong = "Chưa có doanh thu trong kỳ lọc" };
            nhiet.TenCotDayDu = thang.Select(t => NhanThang(t, false, true)).ToArray();
            nhiet.Dong = theoThang.Take(toiDaCot).Select(x => (x.Ten, x.So)).ToArray();
            bieuDo = TheBieuDo("Doanh thu nhân viên theo tháng",
                "Mỗi dòng một người, ô càng đậm doanh thu càng cao · " + khoangLoc + (toiDaCot < theoThang.Length ? $" · {toiDaCot} người cao nhất" : ""), nhiet, null);
        }
        else
        {
            var nhomNam = coTen.Select(x => (x.Ten, Quy: quyNV.GetValueOrDefault(x.Ma!.Value) ?? new decimal[4])).Where(x => x.Quy.Sum() > 0)
                .OrderByDescending(x => x.Quy.Sum()).ToArray();
            var hien = nhomNam.Take(toiDaCot).ToArray();
            var mauQuy = new[] { Color.FromArgb(190, 210, 242), Color.FromArgb(124, 168, 236), Color.FromArgb(58, 115, 210), MauThongKe.Thu };
            var cotQuy = new BieuDoKy("Doanh thu theo nhân viên",
                $"So sánh doanh thu 4 quý trong năm {nam}" + (hien.Length < nhomNam.Length ? $" · {hien.Length} người cao nhất" : ""),
                hien.Select(x => x.Ten).ToArray(), false,
                Enumerable.Range(0, 4).Select(q => ($"Q{q + 1}", mauQuy[q], hien.Select(x => x.Quy[q]).ToArray())).ToArray())
            { HienNhanCot = false };
            if (soNam > 1) { var chonNam = TaoChonNam(kq, soNam, nam, i => namNV = i); chonNam.AccessibleName = "Chọn năm của biểu đồ nhân viên"; cotQuy.GanBoChon(chonNam); }
            bieuDo = cotQuy;
        }

        // ---- cơ cấu doanh thu: 5 nhân viên đầu, phần còn lại gộp "Nhân viên khác", đơn không có nhân viên là "Mua online" ----
        var xanh = new[] { MauThongKe.Thu, Color.FromArgb(74, 126, 214), Color.FromArgb(120, 168, 240), Color.FromArgb(176, 203, 245), Color.FromArgb(96, 112, 150) };
        var phan = new List<(string Ten, decimal So, Color Mau)>();
        for (int i = 0; i < Math.Min(5, coTen.Length); i++) phan.Add((coTen[i].Ten, coTen[i].Tong, xanh[i]));
        decimal khac = coTen.Skip(5).Sum(x => x.Tong), online = tatCa.Where(x => x.Ma == null).Sum(x => x.Tong);
        if (khac > 0) phan.Add(("Nhân viên khác", khac, Color.FromArgb(148, 163, 184)));
        if (online > 0) phan.Add(("Mua online", online, Color.FromArgb(209, 213, 219)));
        var coCau = new KhoiVe { AccessibleName = "Cơ cấu doanh thu theo nhân viên: " + string.Join(", ", phan.Select(p => $"{p.Ten} {MauThongKe.PhanTram(p.So, tong)}")) };
        coCau.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, "Cơ cấu doanh thu theo nhân viên");
            if (tong == 0) { VeTrong(g, k); return; }
            int dk = Math.Min(k.S(170), Math.Min(k.Width * 38 / 100, k.Height - k.S(76)));
            var o = new Rectangle(k.S(20), k.S(56) + (k.Height - k.S(56) - k.S(14) - dk) / 2, dk, dk);
            VeVongMau(g, o, phan.Select(p => (p.So, p.Mau)).ToArray(), MauThongKe.RutGonCach(tong), "Tổng doanh thu");
            int x = o.Right + k.S(18), w = Math.Max(0, k.Width - x - k.S(20)), dong = k.S(26);
            int y = o.Y + (dk - phan.Count * dong) / 2;
            var f = ShopTheme.Face("Segoe UI", 9.5f); var fb = ShopTheme.Face("Segoe UI Semibold", 9.5f);
            foreach (var p in phan)
            {
                Ve.Hop(g, new Rectangle(x, y + k.S(9), k.S(8), k.S(8)), k.S(4), p.Mau);
                var pt = MauThongKe.PhanTram(p.So, tong); int wp = Ve.Rong(g, pt, fb) + 2;
                Ve.Chu(g, p.Ten, f, new Rectangle(x + k.S(16), y, Math.Max(0, w - wp - k.S(20)), dong), ShopTheme.Ink);
                Ve.Chu(g, pt, fb, new Rectangle(x + w - wp, y, wp, dong), ShopTheme.Ink, TextFormatFlags.Right);
                y += dong;
            }
        };
        int caoCoCau = 56 + Math.Max(176, phan.Count * 26) + 14;

        // ---- bảng đầy đủ bên dưới; liên kết "Xem tất cả" của thẻ top cuộn tới đây ----
        var bangChiTiet = BangNhom(kq.Bang[tenBang], "Nhân viên", "Chi tiết theo nhân viên", tatCa, tong);

        // ---- top nhân viên doanh thu cao nhất: huy hiệu hạng, thanh ngang và số tiền ----
        var top = coTen.Take(5).ToArray();
        var huyHieu = new[] { Color.FromArgb(240, 180, 0), Color.FromArgb(148, 163, 184), Color.FromArgb(205, 127, 50), Color.FromArgb(120, 168, 240), Color.FromArgb(176, 203, 245) };
        var theTop = new KhoiVe { AccessibleName = "Top nhân viên doanh thu cao nhất" };
        theTop.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, "Top nhân viên doanh thu cao nhất", null, k.S(84));
            if (top.Length == 0) { VeTrong(g, k); return; }
            var f = ShopTheme.Face("Segoe UI", 9.5f); var fb = ShopTheme.Face("Segoe UI Semibold", 9.5f);
            int wTien = top.Max(x => Ve.Rong(g, MauThongKe.Tien(x.Tong), fb)) + k.S(4), wTen = Math.Min(k.S(130), (k.Width - k.S(100)) * 30 / 100);
            for (int i = 0; i < top.Length; i++)
            {
                int y = k.S(56) + i * k.S(42);
                var hang = new Rectangle(k.S(20), y + k.S(7), k.S(24), k.S(24));
                Ve.Hop(g, hang, k.S(12), huyHieu[i]);
                Ve.Chu(g, (i + 1).ToString(), ShopTheme.Face("Segoe UI Semibold", 9f), hang, i < 3 ? Color.White : ShopTheme.Accent, TextFormatFlags.HorizontalCenter);
                int x = hang.Right + k.S(10);
                Ve.Chu(g, top[i].Ten, f, new Rectangle(x, y, wTen, k.S(38)), ShopTheme.Ink);
                int xb = x + wTen + k.S(8), wb = Math.Max(0, k.Width - k.S(20) - wTien - k.S(10) - xb);
                BangVe.Thanh(g, new Rectangle(xb, y + k.S(13), wb, k.S(11)), (float)(top[i].Tong / top[0].Tong), xanh[i]);
                Ve.Chu(g, MauThongKe.Tien(top[i].Tong), fb, new Rectangle(k.Width - k.S(20) - wTien, y, wTien, k.S(38)), ShopTheme.Ink, TextFormatFlags.Right);
            }
        };
        if (top.Length > 0) theTop.LienKetGoc("Xem tất cả", () => cuon.AutoScrollPosition = new Point(0, Math.Max(0, bangChiTiet.Top - S(8))));
        int caoTop = 56 + Math.Max(1, top.Length) * 42 + 14;

        if (boCucHep)
        {
            Them((bieuDo, 1, 420)); Them((coCau, 1, caoCoCau)); Them((theTop, 1, caoTop)); Them((bangChiTiet, 1f, 0));
            return;
        }
        // hai thẻ bên phải xếp chồng trong một vùng chứa
        var cotPhai = new Panel { BackColor = ShopTheme.Background };
        cotPhai.Controls.Add(coCau); cotPhai.Controls.Add(theTop);
        cotPhai.Resize += (_, _) =>
        {
            coCau.SetBounds(0, 0, cotPhai.Width, S(caoCoCau));
            theTop.SetBounds(0, S(caoCoCau + 16), cotPhai.Width, S(caoTop));
        };
        int caoHang = Math.Max(420, caoCoCau + 16 + caoTop);
        Them((bieuDo, 1.5f, caoHang), (cotPhai, 1f, caoHang));
        Them((bangChiTiet, 1f, 0));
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

    // TV1: dựng tab Khách hàng: top chi tiêu, vành tỷ trọng vãng lai / có tài khoản, bảng top khách và các điểm nổi bật
    private void TabKhachHang(KetQuaBaoCao kq)
    {
        boCucHep = TrangHep();
        const string tenBang = "Theo khách hàng";
        var tatCa = Nhom(kq, tenBang);
        var khach = tatCa.Where(x => x.Ma != null && x.Tong > 0).ToArray();
        decimal tong = tatCa.Sum(x => x.Tong), coTaiKhoan = khach.Sum(x => x.Tong), vangLai = tong - coTaiKhoan;
        var mauVangLai = MauThongKe.Thu; var mauTaiKhoan = Color.FromArgb(150, 190, 245);

        var dau = khach.Take(5).ToArray();
        var topThanh = VeThanhNgang("Top khách hàng chi tiêu nhiều nhất", "Cả kỳ lọc", dau.Select(x => (x.Ten, x.Tong, MauThongKe.Tien(x.Tong), MauThongKe.Thu)).ToArray());

        // ---- vành tỷ trọng doanh thu: khách vãng lai và khách có tài khoản ----
        var cacPhan = new[] { ("Khách vãng lai", vangLai, mauVangLai), ("Khách có tài khoản", coTaiKhoan, mauTaiKhoan) };
        var tyTrong = new KhoiVe { AccessibleName = "Tỷ trọng doanh thu khách hàng: " + string.Join(", ", cacPhan.Select(p => $"{p.Item1} {MauThongKe.Tien(p.Item2)} ({MauThongKe.PhanTram(p.Item2, tong)})")) };
        tyTrong.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, "Tỷ trọng doanh thu khách hàng", "Theo doanh thu trong kỳ");
            if (tong == 0) { VeTrong(g, k); return; }
            int dk = Math.Min(k.S(176), Math.Min(k.Width * 38 / 100, k.Height - k.S(92)));
            var o = new Rectangle(k.S(20), k.S(68) + (k.Height - k.S(68) - k.S(14) - dk) / 2, dk, dk);
            VeVongMau(g, o, cacPhan.Select(p => (p.Item2, p.Item3)).ToArray(), MauThongKe.Tien(tong), "Tổng doanh thu");
            int x = o.Right + k.S(20), w = Math.Max(0, k.Width - x - k.S(20)), khoi = k.S(60);
            int y = o.Y + (dk - khoi * cacPhan.Length) / 2;
            var f = ShopTheme.Face("Segoe UI", 9.5f); var fb = ShopTheme.Face("Segoe UI Semibold", 9.5f);
            foreach (var (ten, so, mau) in cacPhan)
            {
                var pt = MauThongKe.PhanTram(so, tong); int wp = Ve.Rong(g, pt, fb) + k.S(18);
                Ve.Hop(g, new Rectangle(x, y + k.S(8), k.S(10), k.S(10)), k.S(3), mau);
                Ve.Chu(g, ten, fb, new Rectangle(x + k.S(18), y, Math.Max(0, w - wp - k.S(26)), k.S(26)), ShopTheme.Ink);
                Ve.Chu(g, MauThongKe.Tien(so), f, new Rectangle(x + k.S(18), y + k.S(26), Math.Max(0, w - k.S(18)), k.S(22)), ShopTheme.Muted);
                var vien = new Rectangle(x + w - wp, y + k.S(1), wp, k.S(24));
                Ve.Hop(g, vien, k.S(12), MauThongKe.Nhat);
                Ve.Chu(g, pt, fb, vien, ShopTheme.Ink, TextFormatFlags.HorizontalCenter);
                y += khoi;
            }
        };
        if (!boCucHep) Them((topThanh, 1.3f, 280), (tyTrong, 1f, 280));
        else { Them((topThanh, 1, 280)); Them((tyTrong, 1, 280)); }

        // ---- bảng top khách hàng ----
        var hien = khach.Take(10).ToArray();
        decimal lonNhat = hien.Length == 0 ? 0 : hien.Max(x => x.Tong);
        var bang = new BangVe(
            BangVe.Chu("#", r => (r + 1).ToString(), rong: 44),
            new CotVe("Khách hàng", 0, 2f, false, (g, o, r) =>
            {
                int d = S(32);
                VeChung.AnhDaiDien(g, new Rectangle(o.X, o.Y + (o.Height - d) / 2, d, d), hien[r].Ten);
                Ve.Chu(g, hien[r].Ten, ShopTheme.Face("Segoe UI Semibold", 10), new Rectangle(o.X + d + S(10), o.Y, Math.Max(0, o.Width - d - S(10)), o.Height), ShopTheme.Ink);
            }),
            BangVe.Chu("Tổng chi tiêu", r => MauThongKe.Tien(hien[r].Tong), co: 1.2f, phai: true),
            BangVe.Chu("Doanh thu", r => MauThongKe.Tien(hien[r].Tong), co: 1.2f, phai: true, dam: true),
            BangVe.TyTrong("Tỷ trọng", r => hien[r].Tong, () => tong, () => lonNhat, co: 1.5f))
        {
            Ten = "Top khách hàng", Phu = hien.Length < khach.Length ? $"Hiện {hien.Length} khách đầu trong {khach.Length}; xuất Excel để xem đủ" : null,
            SoDong = hien.Length, CaoDong = 46
        };

        // ---- điểm nổi bật ----
        var noiBat = new KhoiVe { AccessibleName = "Điểm nổi bật" };
        string tenDau = khach.Length == 0 ? "—" : khach[0].Ten;
        string tb = khach.Length == 0 ? "—" : MauThongKe.Tien(Math.Round(coTaiKhoan / khach.Length));
        string chiem = $"{MauThongKe.PhanTram(coTaiKhoan, tong)} doanh thu";
        var muc = new[] { ("", "Khách chi tiêu cao nhất:", tenDau), ("", "Chi tiêu TB / khách:", tb), ("", "Khách có tài khoản chiếm:", chiem) };
        noiBat.AccessibleDescription = string.Join("; ", muc.Select(m => $"{m.Item2} {m.Item3}"));
        noiBat.VeNoiDung = (g, k) =>
        {
            k.TieuDe(g, "Điểm nổi bật");
            for (int i = 0; i < muc.Length; i++)
            {
                var o = new Rectangle(k.S(16), k.S(58) + i * k.S(74), k.Width - k.S(32), k.S(64));
                Ve.Hop(g, o, k.S(10), ShopTheme.Current.SurfaceAlt);
                var bt = new Rectangle(o.X + k.S(12), o.Y + (o.Height - k.S(36)) / 2, k.S(36), k.S(36));
                Ve.Hop(g, bt, k.S(10), ShopTheme.AccentSoft);
                Ve.BieuTuong(g, muc[i].Item1, 12, bt, ShopTheme.Accent);
                int x = bt.Right + k.S(12), w = Math.Max(0, o.Right - x - k.S(10));
                Ve.Chu(g, muc[i].Item2, ShopTheme.Face("Segoe UI", 9f), new Rectangle(x, o.Y + k.S(8), w, k.S(20)), ShopTheme.Muted);
                Ve.Chu(g, muc[i].Item3, MauThongKe.Vua(g, muc[i].Item3, w, 12f, 11f, 10f, 9f), new Rectangle(x, o.Y + k.S(28), w, k.S(28)), ShopTheme.Ink);
            }
        };
        if (!boCucHep) Them((new BangCuonNgang(bang, S(560)), 1.9f, 0), (noiBat, 1f, 292));
        else { Them((new BangCuonNgang(bang, S(560)), 1, 0)); Them((noiBat, 1, 292)); }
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
