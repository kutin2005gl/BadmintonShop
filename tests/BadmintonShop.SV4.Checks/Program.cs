using System.Data;
using System.Text;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using BadmintonShop.Desktop;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Microsoft.Data.SqlClient;
using PdfSharp.Pdf.IO;

// SV4: bộ kiểm tra chạy thật, không gọi vào CSDL BadmintonShop; integration luôn tạo CSDL tên riêng mới.
internal static partial class Program
{
    private static int passed,failed;private static string root="",output="";private static int nv,ncc,sp1,sp2,dm1,dm2;
    private static readonly List<string> log=[];
    private const string TienToDbTest="BadmintonShop_SV4_Test_";
    private const string TienToDbSeed="BadmintonShop_SV4_Seed_";
    private static readonly List<(string Server,string Name)> dbTamDaTao=[];
    // TV1: chạy kiểm tra, dọn CSDL tạm theo chế độ đã chọn và trả lỗi nếu dọn thất bại
    [STAThread]
    private static int Main(string[] args)
    {
        int ketQua;
        bool donThanhCong=true;
        try { ketQua=Chay(args); }
        finally
        {
            bool giu=args.Contains("--keep-db") || args.Contains("--acceptance-ui-setup");
            if(giu) { foreach(var d in dbTamDaTao)Console.WriteLine("Kept test database: "+d.Name); }
            else donThanhCong=DonCsdlTest();
        }
        return donThanhCong?ketQua:1;
    }
    // TV1: thân chương trình kiểm tra (trước đây là Main)
    private static int Chay(string[] args)
    {
        Console.OutputEncoding=Encoding.UTF8;
        if(args.Contains("--cache-signal-child"))return CacheSignalChild();
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
        root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        if (!File.Exists(Path.Combine(root,"BadmintonShop.sln")) && File.Exists(Path.Combine(Environment.CurrentDirectory,"BadmintonShop.sln"))) root=Environment.CurrentDirectory;
        output=Path.Combine(Path.GetTempPath(),"BadmintonShop-SV4-Checks",DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(output);
        if(args.Contains("--schema-readonly"))return SchemaReadOnly();
        if(args.Contains("--lifecycle-debug"))return LifecycleDebug();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        // Keep one STA UI context while opening/closing many independent test forms, as Application.Run does.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        if(args.Contains("--acceptance-desktop-review"))return AcceptanceDesktopReview();
        if(args.Contains("--acceptance") || args.Contains("--acceptance-ui-setup"))return Acceptance(args);
        // DoEvents trong WaitUi tự gỡ ngữ cảnh khi thoát vòng thông điệp, làm phần sau await chạy sai luồng; từ đây giữ nguyên ngữ cảnh đã đặt.
        WindowsFormsSynchronizationContext.AutoInstall=false;
        Unit();
        Test("DSK-10 new promotion form starts with no unsaved changes", () =>
        {
            using var form = new FrmKhuyenMai();
            True(!form.HasUnsavedWork);
        });
        Test("DSK-10 GUI layout validation rules", KiemQuyTacBoCucKhuyenMai);
        KiemBoCucGioPOS();
        PromotionFixUnit();
        GiaoDienWebUnit();
        LocNhieuLuaChonUnit();
        NhapKhachHangUnit();
        BoLocSanPhamUnit();
        BoLocDonKhachUnit();
        BusUnit();
        DanhGiaUnit();
        DatabaseP2Unit();
        SecurityP5Unit();
        PhanQuyenP8Unit();
        SecurityP6Unit();
        LienKetDonUnit();
        DoiPhuongThucUnit();
        ReportProgressChecks();
        CacheChecks();
        TongQuanCacheUnit();
        AdvancedSearchChecks();
        CustomerAdvancedSearchChecks();
        ExportProgressChecks();
        if(args.Contains("--report-integration") || args.Contains("--report-demo-only"))
        {
            int index=Array.IndexOf(args,"--server");
            if(index<0 || index+1>=args.Length)throw new ArgumentException("Report integration requires --server; creates a separate database.");
            try
            {
                TaoCsdlTest(args[index+1]);ReportDatabaseChecks();
                if(!args.Contains("--report-demo-only"))
                { DesktopCacheChecks();WebCatalogChecks();MainSubChecks();ImportChecks();AdvancedSearchIntegrationChecks();CrossProcessCacheChecks();TongQuanCacheIntegration(); }
            }
            catch(Exception ex) { failed++;Ghi("FAIL REPORT SETUP: "+ex); }
        }
        if(args.Contains("--install-checks"))
        {
            int serverIndex=Array.IndexOf(args,"--server");
            if(serverIndex<0 || serverIndex+1>=args.Length)throw new ArgumentException("Install checks require --server; creates an isolated test database.");
            FreshInstallChecks(args[serverIndex+1]);
        }
        if(args.Contains("--lifecycle-checks"))LifecycleChecks();
        if(args.Contains("--ui-readonly")) UiReadOnly();
        if(args.Contains("--integration"))
        {
            int index=Array.IndexOf(args,"--server");
            if(index<0 || index+1>=args.Length)throw new ArgumentException("Integration yêu cầu --server <SQL Server>; luôn tạo CSDL test mới.");
            try { TaoCsdlTest(args[index+1]);Integration();PromotionIntegration();MultiPromotionChecks();PromotionFixChecks();WebHttpChecks();GiaoDienWebChecks();DanhGiaChecks();Render();UiReadOnly(true);FinalIntegrationChecks();FinalReconciliation();DatabaseP2Checks();SecurityP5Checks();PhanQuyenP8Checks();SecurityP6Checks();LienKetDonIntegration();DoiPhuongThucIntegration();CustomerAdvancedSearchIntegrationChecks();CaiMoiChecks(args[index+1]);TongQuanCacheIntegration();NhapKhachHangIntegration(); }
            catch(Exception ex) { failed++;Ghi("FAIL SETUP: "+ex); }
        }
        Ghi($"RESULT: {passed} passed, {failed} failed. Output: {output}");
        File.WriteAllLines(Path.Combine(output,"results.txt"),log);return failed==0?0:1;
    }
    // TV1: SEC-04 ket thuc phien rieng cua mot bo kiem tra: dang chay tren CSDL test (da co nv) thi tra ve phien Admin gia de cac bo sau van ghi duoc qua chot quyen Core; chua co CSDL test thi dang xuat
    private static void KetThucPhienTest() { if(nv>0)PhienDangNhap.BatDau(1,nv,"sv4-test","SV4 TEST",VaiTro.Admin);else PhienDangNhap.DangXuat(); }
    private static void Ghi(string message) { Console.WriteLine(message);log.Add(message); }
    private static void Test(string ten,Action a)
    { try { a();passed++;Ghi("PASS "+ten); }catch(Exception ex) { failed++;Ghi("FAIL "+ten+": "+ex); } }
    private static void Eq<T>(T expected,T actual) { if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new Exception($"Expected {expected}, actual {actual}"); }
    private static void True(bool ok) { if(!ok)throw new Exception("Assertion failed"); }
    private static void Reject(Action a)
    {
        try { a(); }catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or SqlException) { return; }
        throw new Exception("Expected rejection");
    }
    private static DataTable Source()
    {
        var t=new DataTable();foreach(var (n,ty) in new (string,Type)[]{("MaHD",typeof(int)),("NgayLap",typeof(DateTime)),("LoaiBan",typeof(string)),
            ("TrangThai",typeof(string)),("TongTien",typeof(decimal)),("MaSP",typeof(int)),("TenSP",typeof(string)),("MaDM",typeof(int)),
            ("TenDanhMuc",typeof(string)),("SoLuong",typeof(int)),("ThanhTien",typeof(decimal)),
            ("MaNV",typeof(int)),("TenNhanVien",typeof(string)),("MaKH",typeof(int)),("TenKhachHang",typeof(string))})t.Columns.Add(n,ty);
        return t;
    }
    private static KetQuaBaoCao Fixture()
    {
        var t=Source();var date=new DateTime(2026,1,2);
        t.Rows.Add(1,date,"Online","Hoàn thành",101m,1,"Vợt kiểm thử",1,"Vợt",1,100m);
        t.Rows.Add(1,date,"Online","Hoàn thành",101m,2,"Cầu kiểm thử",2,"Cầu",2,100m);
        t.Rows.Add(2,date.AddMonths(1),"Tại quầy","Hoàn thành",60m,1,"Vợt kiểm thử",1,"Vợt",3,60m);
        t.Rows.Add(3,date,"Online","Đã hủy",500m,1,"Vợt kiểm thử",1,"Vợt",99,500m);
        return BaoCaoService.Tao(t,date,date.AddMonths(2),null);
    }
    private static void Unit()
    {
        Test("U01 required name / trim / length",()=> { Eq("Vợt",QuyTacBanHang.BatBuoc(" Vợt ",100,"Tên"));Reject(()=>QuyTacBanHang.BatBuoc("  ",100,"Tên"));Reject(()=>QuyTacBanHang.BatBuoc(new string('a',101),100,"Tên")); });
        Test("U02 money range and whole dong",()=> { QuyTacBanHang.KiemTraTien(0);Reject(()=>QuyTacBanHang.KiemTraTien(-1));Reject(()=>QuyTacBanHang.KiemTraTien(0.5m));Reject(()=>QuyTacBanHang.KiemTraTien(1000000000000000000m)); });
        Test("U03 all 25 state pairs",()=>
        { var valid=new HashSet<(string,string)> { ("Chờ xác nhận","Đã xác nhận"),("Đã xác nhận","Đang giao"),("Đang giao","Hoàn thành"),("Chờ xác nhận","Đã hủy"),("Đã xác nhận","Đã hủy") };
          foreach(var a in QuyTacBanHang.TrangThaiDon)foreach(var b in QuyTacBanHang.TrangThaiDon)Eq(valid.Contains((a,b)),QuyTacBanHang.DuocChuyen(a,b)); });
        Test("U04 role matrix and session",()=>
        { PhienDangNhap.DangXuat();True(!PhienDangNhap.CoQuyen(ChucNang.DonHangPOS));
          foreach(var q in Enum.GetValues<ChucNang>()) { True(PhanQuyen.CoQuyen(VaiTro.Admin,q));Eq(q==ChucNang.DonHangPOS,PhanQuyen.CoQuyen(VaiTro.NhanVien,q));Eq(q==ChucNang.NhaCungCapPhieuNhap,PhanQuyen.CoQuyen(VaiTro.Kho,q)); }
          Eq("Thủ kho",PhanQuyen.TenVaiTro(VaiTro.Kho));
          True(!PhanQuyen.CoQuyen("INVALID",ChucNang.DonHangPOS));True(!PhanQuyen.CoQuyen(VaiTro.QuanLy,ChucNang.SaoLuuPhucHoi)); });
        Test("U05 relative image safety",()=>
        { True(KhoAnhSanPham.DuongDanDayDu("products/test.jpg")!.StartsWith(KhoAnhSanPham.ThuMucGoc));
          foreach(var p in new[]{"C:/private/a.jpg","/etc/passwd","products/../a.jpg","products//a.jpg","https://example.com/a.jpg","products/..\\a.jpg"})Reject(()=>KhoAnhSanPham.DuongDanDayDu(p)); });
        Test("U06 allocation rounding tie and zero",()=> { var a=BaoCaoService.PhanBo(101,new Dictionary<int,decimal>{{1,100},{2,100}});Eq(51m,a[1]);Eq(50m,a[2]);Eq(0m,BaoCaoService.PhanBo(0,new Dictionary<int,decimal>{{1,0}})[1]); });
        Test("U07 allocation 1000 random and large money",()=>
        { var r=new Random(4);for(int i=0;i<1000;i++) { var w=Enumerable.Range(1,20).ToDictionary(x=>x,_=>(decimal)r.Next(1,10000));var net=r.Next(100000);var a=BaoCaoService.PhanBo(net,w);Eq((decimal)net,a.Values.Sum());True(a.Values.All(x=>x>=0)); }
          Eq(999999999999999999m,BaoCaoService.PhanBo(999999999999999999m,new Dictionary<int,decimal>{{1,999999999999999999m},{2,1}}).Values.Sum()); });
        Test("U08 report complete only / counts / quantities / category sum",()=>
        { var k=Fixture();Eq(161m,k.TongDoanhThu);foreach(var n in new[]{"Theo ngày","Theo tháng","Theo năm","Theo danh mục"})Eq(k.TongDoanhThu,k.Bang[n].AsEnumerable().Sum(r=>r.Field<decimal>("Doanh thu")));
          Eq(4L,k.Bang["Bán chạy"].Rows[0].Field<long>("Số lượng"));Eq(3,k.Bang["Trạng thái đơn"].AsEnumerable().Sum(r=>r.Field<int>("Số đơn"))); });
        Test("U09 empty report",()=> { var k=BaoCaoService.Tao(Source(),DateTime.Today,DateTime.Today,null);Eq(0m,k.TongDoanhThu);Eq(0,k.Bang["Theo ngày"].Rows.Count);Eq(5,k.Bang["Trạng thái đơn"].Rows.Count); });
        Test("U10 constructors safe without DB or login",()=> { foreach(var f in Forms())using(f)True(!f.IsDisposed); });
        Test("U11 XLSX roundtrip and OpenXML schema",()=>
        { var path=Path.Combine(output,"report.xlsx");XuatTaiLieu.Excel(path,Fixture());using(var wb=new XLWorkbook(path)) { Eq(Fixture().Bang.Count,wb.Worksheets.Count);Eq(161m,wb.Worksheet("Theo tháng").Cell(3,2).GetValue<decimal>());Eq(161m,wb.Worksheet("Theo tháng").Range("B7:B8").Cells().Sum(c=>c.GetValue<decimal>())); }
          using var doc=SpreadsheetDocument.Open(path,false);var errors=new OpenXmlValidator().Validate(doc).ToList();True(errors.Count==0); });
        Test("U11b CO-06 chọn sản phẩm → doanh số Q1–Q4 đúng dòng / dòng Tất cả / bảng rỗng",()=>
        {
            var k=Fixture();var bang=k.Bang.First(b=>b.Key.StartsWith("Theo sản phẩm",StringComparison.Ordinal)).Value;
            foreach(DataRow r in bang.Rows)
            {
                var quy=FrmThongKe.QuyCuaDong(bang,null,r);Eq(4,quy.Rows.Count);
                for(int q=1;q<=4;q++)Eq(r.Field<decimal>($"Q{q}"),quy.Rows[q-1].Field<decimal>(1));
                Eq(r.Field<decimal>("Tổng"),quy.AsEnumerable().Sum(x=>x.Field<decimal>(1)));
            }
            Eq(0,FrmThongKe.QuyCuaDong(bang.Clone(),null).Rows.Count);
        });
        Test("U11d tab Sản phẩm: bảng Top 10 theo quý và biểu đồ Top 10 sản phẩm của từng quý (xếp theo doanh thu trong quý, bỏ 0 đồng) ở 100% và 150% / không còn ô chọn sản phẩm và bảng quý đầy đủ",()=>
        {
            var k=BaoCaoService.TaoTheoKy(ReportProgressFixture(),new DateTime(2025,1,1),new DateTime(2026,12,31),null,true);
            var nb=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var dong2026=k.Bang["Theo sản phẩm 2026"].AsEnumerable().Where(r=>!r.IsNull("Mã SP")).ToArray();
            (string,decimal)[] Top(int q)=>dong2026.Select(r=>(r.Field<string>("Sản phẩm")!,r.Field<decimal>($"Q{q}"))).Where(x=>x.Item2>0)
                .OrderByDescending(x=>x.Item2).Take(10).ToArray();
            True(Enumerable.Range(1,4).Any(q=>Top(q).Length>0));
            // control tự lọc: bỏ 0 đồng, giữ tối đa 5, xếp giảm dần
            var thu=new BieuDoTopKy{DuLieu=[[("A",1m),("B",0m),("C",5m),("D",2m),("E",3m),("F",4m),("G",6m)],[],[("X",0m)]]};
            True(thu.DuLieu.Length==4 && thu.DuLieu[0].Select(x=>x.Ten).SequenceEqual(new[]{"G","C","F","E","D"}) && thu.DuLieu[1].Length==0 && thu.DuLieu[2].Length==0 && thu.DuLieu[3].Length==0);
            // thẻ Top 10: 12 sản phẩm → bảng giữ 10 sản phẩm tổng năm cao nhất, dòng tổng chỉ cộng 10 dòng đó; biểu đồ xếp lại theo từng quý
            using(var the=new TheTop10Quy(2026,Enumerable.Range(1,12).Select(i=>($"SP{i}",new[]{i*10m,(13-i)*1m,0m,0m})).ToArray(),null))
            {
                var bang=Controls(the).OfType<BangTopQuy>().Single();var bieuDo=Controls(the).OfType<BieuDoTopKy>().Single();
                True(bang.Dong.Select(x=>x.Ten).SequenceEqual(Enumerable.Range(3,10).Reverse().Select(i=>$"SP{i}")));
                True(bang.TongQuy.SequenceEqual(new[]{750m,55m,0m,0m}));
                Eq(10,bieuDo.DuLieu[0].Length);Eq("SP12",bieuDo.DuLieu[0][0].Ten);Eq("SP1",bieuDo.DuLieu[1][0].Ten);Eq(0,bieuDo.DuLieu[2].Length);
                foreach(int rong in new[]{600,900,1200,1700})   // hẹp thì xếp chồng, rộng thì cạnh nhau; không bao giờ đè nhau hay tràn thẻ
                {
                    the.Size=new Size(the.S(rong),the.CaoCan(the.S(rong)));
                    True(!bang.Bounds.IntersectsWith(bieuDo.Bounds) && the.ClientRectangle.Contains(bang.Bounds) && the.ClientRectangle.Contains(bieuDo.Bounds));
                    True(bang.Height>=bang.CaoCan(bang.Width) && bieuDo.Height>bieuDo.CaoChuThich(bieuDo.Width));
                }
            }
            foreach(float factor in new[]{1f,1.5f})
            using(var f=new FrmThongKe())
            {
                _=f.Handle;f.PerformLayout();typeof(FrmThongKe).GetField("khoaAnhSP",nb)!.SetValue(f,new Dictionary<int,string?>());   // không truy vấn DB lấy ảnh
                typeof(FrmThongKe).GetMethod("HienThi",nb)!.Invoke(f,[k]);
                ((ThanhTab)typeof(FrmThongKe).GetField("tabs",nb)!.GetValue(f)!).Chon=2;
                if(factor!=1f)f.Scale(new SizeF(factor,factor));   // không DoEvents: nạp DB nền sẽ xóa dữ liệu giả lập
                True(!Controls(f).OfType<BangVe>().Any(b=>b.Ten!=null && b.Ten.StartsWith("Doanh thu theo quý",StringComparison.Ordinal)));
                True(!Controls(f).OfType<ChonMuc>().Any(c=>c.AccessibleName!=null && c.AccessibleName.Contains("sản phẩm",StringComparison.OrdinalIgnoreCase)));
                True(!Controls(f).OfType<Button>().Any(b=>b.Text.StartsWith("Xem tất cả",StringComparison.Ordinal)));
                var top=Controls(f).OfType<BangVe>().Single(b=>b.AccessibleName=="Top 10 sản phẩm bán chạy");
                var chart=Controls(f).OfType<BieuDoTopKy>().Single();
                True(top.Width>0 && top.Height>0 && chart.Width>0 && chart.Height>0);
                for(int q=1;q<=4;q++)True(chart.DuLieu[q-1].SequenceEqual(Top(q)));   // năm mặc định là năm cuối (2026)
                foreach(var c in Controls(f).Where(c=>c is KhoiVe or BieuDoTopKy or BangTopQuy))
                { using var bmp=new Bitmap(Math.Max(1,c.Width),Math.Max(1,c.Height));c.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size)); }
            }
        });
        Test("U11f tab Sản phẩm / Nhân viên chia kỳ theo bộ lọc: Ngày → thanh ngang, ≤ 6 tháng SP → Top 5 từng tháng, ≤ 3 tháng NV → cột theo người, còn lại ≤ 12 tháng → cột theo tháng của Top 5 cả kỳ, Năm hoặc > 12 tháng → quý; doanh thu tháng khớp hóa đơn",()=>
        {
            var nb=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            (string[] Ky,(string Ten,Color Mau,decimal[] So)[] Chuoi) Doc(BieuDoKy b)=>((string[])typeof(BieuDoKy).GetField("ky",nb)!.GetValue(b)!,
                ((string,Color,decimal[])[])typeof(BieuDoKy).GetField("chuoi",nb)!.GetValue(b)!);
            BieuDoKy Ten(FrmThongKe f,string ten)=>Controls(f).OfType<BieuDoKy>().Single(b=>b.AccessibleName!=null && b.AccessibleName.StartsWith(ten+":",StringComparison.Ordinal));
            // chọn chế độ
            Eq(FrmThongKe.CheDoBieuDo.Ngay,FrmThongKe.KyBieuDo(-2,new DateTime(2026,12,7),new DateTime(2026,12,7)).CheDo);
            var ba=FrmThongKe.KyBieuDo(3,new DateTime(2026,10,1),new DateTime(2026,12,31));
            Eq(FrmThongKe.CheDoBieuDo.Thang,ba.CheDo);True(ba.Thang.SequenceEqual(new[]{new DateTime(2026,10,1),new DateTime(2026,11,1),new DateTime(2026,12,1)}));
            var vat=FrmThongKe.KyBieuDo(12,new DateTime(2026,4,1),new DateTime(2027,3,31));
            Eq(FrmThongKe.CheDoBieuDo.Thang,vat.CheDo);Eq(12,vat.Thang.Length);Eq("T4/26",FrmThongKe.NhanThang(vat.Thang[0],true,true));Eq("Tháng 3",FrmThongKe.NhanThang(vat.Thang[^1],false,false));
            Eq(FrmThongKe.CheDoBieuDo.Quy,FrmThongKe.KyBieuDo(0,new DateTime(2026,1,1),new DateTime(2026,12,31)).CheDo);
            Eq(FrmThongKe.CheDoBieuDo.Quy,FrmThongKe.KyBieuDo(-1,new DateTime(2025,1,1),new DateTime(2026,12,31)).CheDo);
            // dữ liệu tháng: đáp án ghi tay theo fixture (HD1 chia 51/50; HD3 không có nhân viên)
            var k25=BaoCaoService.TaoTheoKy(ReportProgressFixture(),new DateTime(2025,1,1),new DateTime(2025,12,31),null,false);
            True(k25.SanPhamTheoThang.Select(x=>(x.Ma,x.Thang.Month,x.Tien)).SequenceEqual(new[]{(1,1,51m),(2,1,50m),(1,3,60m),(2,4,90m),(1,7,120m),(2,12,40m)}));
            Eq(k25.TongDoanhThu,k25.SanPhamTheoThang.Sum(x=>x.Tien));
            True(k25.NhanVienTheoThang.Select(x=>(x.Ma,x.Thang.Month,x.Tien)).SequenceEqual(new[]{(1,1,101m),(1,3,60m),(2,7,120m),(2,12,40m)}));
            True(k25.Bang.Keys.All(t=>!t.Contains("tháng",StringComparison.OrdinalIgnoreCase) || t=="Theo tháng"));   // không thêm bảng xuất Excel/PDF
            // giao diện theo từng bộ lọc
            T DungTab<T>(int soThang,DateTime tu,DateTime den,int tab,Func<FrmThongKe,T> lay)
            {
                var kq=BaoCaoService.TaoTheoKy(ReportProgressFixture(),tu,den,null,soThang==0);
                using var f=new FrmThongKe();
                _=f.Handle;f.PerformLayout();typeof(FrmThongKe).GetField("khoaAnhSP",nb)!.SetValue(f,new Dictionary<int,string?>());
                typeof(FrmThongKe).GetField("soThangDaNap",nb)!.SetValue(f,soThang);
                typeof(FrmThongKe).GetMethod("HienThi",nb)!.Invoke(f,[kq]);
                ((ThanhTab)typeof(FrmThongKe).GetField("tabs",nb)!.GetValue(f)!).Chon=tab;
                foreach(var c in Controls(f).Where(c=>c is KhoiVe or BieuDoTopKy))
                { using var bmp=new Bitmap(Math.Max(1,c.Width),Math.Max(1,c.Height));c.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size)); }
                return lay(f);
            }
            // SP 6 tháng: cột nhóm theo tháng 7..12
            var sp6=DungTab(6,new DateTime(2025,7,1),new DateTime(2025,12,31),2,f=>Controls(f).OfType<BieuDoTopKy>().Single());
            True(sp6.Ky.SequenceEqual(new[]{"Tháng 7","Tháng 8","Tháng 9","Tháng 10","Tháng 11","Tháng 12"}));
            True(sp6.DuLieu[0].SequenceEqual(new[]{("Sản phẩm 1",120m)}) && sp6.DuLieu[5].SequenceEqual(new[]{("Sản phẩm 2",40m)}) && sp6.DuLieu[1].Length==0);
            // SP 9 tháng: cột theo tháng T1..T9, mỗi chuỗi là một sản phẩm của Top 5 cả kỳ (màu theo hạng), không còn Top 5 từng tháng
            var sp9=DungTab(9,new DateTime(2025,1,1),new DateTime(2025,9,30),2,f=>(Controls(f).OfType<BieuDoTopKy>().Count(),Doc(Ten(f,"Top 5 sản phẩm theo tháng")),Ten(f,"Top 5 sản phẩm theo tháng").ChuGiaiDuoi));
            Eq(0,sp9.Item1);True(sp9.Item3);True(sp9.Item2.Ky.SequenceEqual(Enumerable.Range(1,9).Select(m=>$"T{m}")));
            Eq(2,sp9.Item2.Chuoi.Length);Eq("Sản phẩm 1",sp9.Item2.Chuoi[0].Ten);Eq(MauThongKe.HangTop[0],sp9.Item2.Chuoi[0].Mau);
            True(sp9.Item2.Chuoi[0].So.SequenceEqual(new[]{51m,0,60m,0,0,0,120m,0,0}));True(sp9.Item2.Chuoi[1].So.SequenceEqual(new[]{50m,0,0,90m,0,0,0,0,0}));
            // SP một ngày: thanh ngang, không chia kỳ
            var spNgay=DungTab(-2,new DateTime(2025,1,1),new DateTime(2025,1,1),2,f=>(Controls(f).OfType<BieuDoTopKy>().Count()+Controls(f).OfType<BieuDoKy>().Count(),
                Controls(f).OfType<KhoiVe>().Count(c=>c.AccessibleName!=null && c.AccessibleName.StartsWith("Top 5 sản phẩm ngày 01/01/2025",StringComparison.Ordinal))));
            Eq(0,spNgay.Item1);Eq(1,spNgay.Item2);
            // SP nút Năm: vẫn theo quý
            True(DungTab(0,new DateTime(2025,1,1),new DateTime(2025,12,31),2,f=>Controls(f).OfType<BieuDoTopKy>().Single().Ky.SequenceEqual(new[]{"Quý 1","Quý 2","Quý 3","Quý 4"})));
            // NV 3 tháng: mỗi người một nhóm, mỗi tháng một cột; NV 6 tháng: mỗi tháng một nhóm, mỗi người (Top 5 cả kỳ) một cột
            var nv3=DungTab(3,new DateTime(2025,1,1),new DateTime(2025,3,31),4,f=>Doc(Ten(f,"Doanh thu theo nhân viên")));
            True(nv3.Ky.SequenceEqual(new[]{"Nhân viên 1"}));True(nv3.Chuoi.Select(c=>c.Ten).SequenceEqual(new[]{"Tháng 1","Tháng 2","Tháng 3"}));
            True(nv3.Chuoi.Select(c=>c.So[0]).SequenceEqual(new[]{101m,0,60m}));
            var nv6=DungTab(6,new DateTime(2025,7,1),new DateTime(2025,12,31),4,f=>Doc(Ten(f,"Doanh thu nhân viên theo tháng")));
            True(nv6.Ky.SequenceEqual(Enumerable.Range(7,6).Select(m=>$"Tháng {m}")));
            Eq(1,nv6.Chuoi.Length);Eq("Nhân viên 2",nv6.Chuoi[0].Ten);True(nv6.Chuoi[0].So.SequenceEqual(new[]{120m,0,0,0,0,40m}));
            Eq(1,DungTab(-2,new DateTime(2025,1,1),new DateTime(2025,1,1),4,f=>Controls(f).OfType<KhoiVe>().Count(c=>c.AccessibleName!=null && c.AccessibleName.StartsWith("Doanh thu nhân viên ngày 01/01/2025",StringComparison.Ordinal))));
        });
        Test("U11e bỏ bộ chia kỳ Ngày/Tháng/Quý/Năm; preset Ngày nằm giữa 12 tháng và Tùy chọn, chọn là kỳ hôm nay; đơn vị Theo thời gian tự chọn / thanh lọc không chồng nhau / tab Thu–chi chỉ còn biểu đồ và bảng",()=>
        {
            var nb=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var st=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public;
            True(typeof(FrmThongKe).GetField("chonKy",nb)==null && typeof(FrmThongKe).GetField("cheDoKy",nb)==null);
            var homNay=new DateTime(2026,12,6);
            var khoang=typeof(FrmThongKe).GetMethod("KhoangTheoKy",st)!;
            var (t0,d0)=((DateTime,DateTime))khoang.Invoke(null,[-2,2026,homNay,homNay,homNay])!;
            Eq(homNay,t0);Eq(homNay,d0);
            var (t12,d12)=((DateTime,DateTime))khoang.Invoke(null,[12,2026,homNay,homNay,homNay])!;
            Eq(new DateTime(2026,1,1),t12);Eq(new DateTime(2026,12,31),d12);
            var donVi=typeof(FrmThongKe).GetMethod("DonViTheoKy",st)!;
            int Dv(int so,DateTime t,DateTime d)=>(int)donVi.Invoke(null,[so,t,d])!;
            Eq(0,Dv(-2,homNay,homNay));Eq(2,Dv(0,new DateTime(2026,1,1),new DateTime(2026,12,31)));
            foreach(int so in new[]{3,6,9,12})Eq(1,Dv(so,new DateTime(2026,1,1),new DateTime(2026,12,31)));
            Eq(0,Dv(-1,new DateTime(2026,11,1),new DateTime(2026,12,31)));
            Eq(1,Dv(-1,new DateTime(2026,10,1),new DateTime(2026,12,31)));Eq(1,Dv(-1,new DateTime(2025,1,1),new DateTime(2026,12,31)));
            Eq(2,Dv(-1,new DateTime(2024,1,1),new DateTime(2026,12,31)));
            var motNgay=BaoCaoService.TaoTheoKy(ReportProgressFixture(),homNay,homNay,null,false);   // kỳ một ngày không bị làm tròn thành cả tháng
            Eq(homNay,motNgay.TuNgay);Eq(homNay,motNgay.DenNgay);Eq(2,motNgay.Bang[BaoCaoService.BangThuChi].Rows.Count);
            var k=BaoCaoService.TaoTheoKy(ReportProgressFixture(),new DateTime(2025,1,1),new DateTime(2026,12,31),null,true);
            foreach(float factor in new[]{1f,1.5f})
            using(var f=new FrmThongKe())
            {
                _=f.Handle;f.PerformLayout();typeof(FrmThongKe).GetField("khoaAnhSP",nb)!.SetValue(f,new Dictionary<int,string?>());
                var tabs=(ThanhTab)typeof(FrmThongKe).GetField("tabs",nb)!.GetValue(f)!;
                var theLoc=(Control)typeof(FrmThongKe).GetField("theLoc",nb)!.GetValue(f)!;
                var khungKy=(Control)typeof(FrmThongKe).GetField("khungKy",nb)!.GetValue(f)!;
                Eq("Theo quý|3 tháng|6 tháng|9 tháng|12 tháng|Ngày|Tùy chọn",string.Join("|",khungKy.Controls.Cast<Control>().Select(c=>c.Text)));
                True(!theLoc.Controls.Cast<Control>().Any(c=>c is ChonDoan));
                typeof(FrmThongKe).GetMethod("HienThi",nb)!.Invoke(f,[k]);
                if(factor!=1f)f.Scale(new SizeF(factor,factor));
                f.Width=factor==1f?820:1200;f.PerformLayout();
                tabs.Chon=0;
                Eq(2,Controls(f).OfType<KhoiVe>().Count(c=>c is BieuDoKy or BangVe));   // chỉ biểu đồ thu–chi và bảng chi tiết
                tabs.Chon=1;
                True(Controls(f).OfType<KhoiVe>().All(c=>c is not BieuDoKy kv || kv.AccessibleName!.StartsWith("Doanh thu theo",StringComparison.Ordinal)));
                var oKhoang=typeof(FrmThongKe).GetField("oKhoang",nb)!.GetValue(f);   // ô khoảng tháng chỉ xếp khi chọn Tùy chọn
                var xep=theLoc.Controls.Cast<Control>().Where(c=>c!=oKhoang).ToArray();
                for(int a=0;a<xep.Length;a++)
                {
                    True(xep[a].Right<=theLoc.Width && xep[a].Left>=0);
                    for(int b=a+1;b<xep.Length;b++)True(!xep[a].Bounds.IntersectsWith(xep[b].Bounds));
                }
                tabs.Chon=3;
                foreach(int tab in new[]{4,5})
                {
                    tabs.Chon=tab;
                    foreach(var c in Controls(f).Where(c=>c is KhoiVe))
                    { using var bmp=new Bitmap(Math.Max(1,c.Width),Math.Max(1,c.Height));c.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size)); }
                }
            }
        });
        Test("U11c DSK-08 chọn tab chi tiết KM theo dữ liệu / DSK-05 file Excel hỏng báo tiếng Việt",()=>
        {
            Eq(0,FrmKhuyenMai.ChonTabCoDuLieu([3,0,0]));Eq(1,FrmKhuyenMai.ChonTabCoDuLieu([0,2,0]));Eq(2,FrmKhuyenMai.ChonTabCoDuLieu([0,0,8]));
            Eq(1,FrmKhuyenMai.ChonTabCoDuLieu([0,1,5]));Eq(0,FrmKhuyenMai.ChonTabCoDuLieu([0,0,0]));
            string bad=Path.Combine(output,"khong-phai-excel.xlsx");File.WriteAllText(bad,"day khong phai file excel");
            try { NhapSanPhamExcel.KiemTraFileXlsx(bad);throw new Exception("Expected rejection"); }
            catch(ArgumentException ex) { True(ex.Message.Contains("không phải Excel") && !ex.Message.Contains("Central Directory")); }
        });
        Test("U12 PDF report / invoice / empty / multipage reopen",()=>
        {
            var k=Fixture();var path=Path.Combine(output,"report.pdf");XuatTaiLieu.BaoCaoPdf(path,k);using(var p=PdfReader.Open(path,PdfDocumentOpenMode.Import))Eq(k.Bang.Count,p.PageCount);
            var lines=new DataTable();lines.Columns.Add("Sản phẩm");lines.Columns.Add("ThanhTien",typeof(decimal));
            for(int i=0;i<180;i++)lines.Rows.Add("Vợt kiểm thử tiếng Việt "+i,100m);
            path=Path.Combine(output,"invoice.pdf");XuatTaiLieu.HoaDonPdf(path,new HoaDon { MaHD=123,NgayLap=new DateTime(2026,1,1),LoaiBan="Tại quầy",HinhThucTT="Tiền mặt",TrangThai="Hoàn thành",TongTien=18000,TienKhachDua=20000 },lines);
            using(var p=PdfReader.Open(path,PdfDocumentOpenMode.Import))True(p.PageCount>1);
            var empty=BaoCaoService.Tao(Source(),DateTime.Today,DateTime.Today,null);XuatTaiLieu.Excel(Path.Combine(output,"empty.xlsx"),empty);XuatTaiLieu.BaoCaoPdf(Path.Combine(output,"empty.pdf"),empty);
        });
        Test("U13 image decode / reencode / bad / missing / size limit",()=>
        {
            var old=Environment.GetEnvironmentVariable("BadmintonShop__MediaRoot");Environment.SetEnvironmentVariable("BadmintonShop__MediaRoot",Path.Combine(output,"media"));
            try
            {
                var original=Path.Combine(output,"image.png");using(var img=new Bitmap(80,60)) { using var g=Graphics.FromImage(img);g.Clear(Color.SeaGreen);img.Save(original,System.Drawing.Imaging.ImageFormat.Png); }
                using(var img=AnhSanPham.Doc(original)) { var key=AnhSanPham.Luu(img);True(key.StartsWith("products/"));using var reopen=AnhSanPham.Doc(KhoAnhSanPham.DuongDanDayDu(key)!);Eq(80,reopen.Width);Eq(60,reopen.Height); }
                var bad=Path.Combine(output,"not-image.jpg");File.WriteAllText(bad,"not an image");Reject(()=>AnhSanPham.Doc(bad));
                try { AnhSanPham.Doc(Path.Combine(output,"missing.jpg"));throw new Exception("Expected missing file"); }catch(FileNotFoundException) { }
                var large=Path.Combine(output,"large.jpg");using(var file=File.Create(large))file.SetLength(10*1024*1024+1);Reject(()=>AnhSanPham.Doc(large));
            }
            finally { Environment.SetEnvironmentVariable("BadmintonShop__MediaRoot",old); }
        });
    }
    private static IEnumerable<Form> Forms() => [new FrmDanhMuc(),new FrmSanPham(),new FrmSanPhamSua(),new FrmDonHang(),new FrmPOS(),new FrmThongKe()];
    // TV1: tạo CSDL kiểm thử riêng và kiểm tra cột đăng nhập trước và sau migration 17
    private static void TaoCsdlTest(string server)
    {
        string name="BadmintonShop_SV4_Test_"+DateTime.Now.ToString("yyyyMMddHHmmss")+"_"+Guid.NewGuid().ToString("N")[..8];
        var b=new SqlConnectionStringBuilder { DataSource=server,InitialCatalog="master",IntegratedSecurity=true,TrustServerCertificate=true,ConnectTimeout=30 };
        using(var c=new SqlConnection(b.ConnectionString)) { c.Open();using var cmd=new SqlCommand($"CREATE DATABASE [{name}]",c) { CommandTimeout=120 };cmd.ExecuteNonQuery(); }
        b.InitialCatalog=name;DbHelper.ConnectionString=b.ConnectionString;dbTamDaTao.Add((server,name));Ghi("Isolated test database: "+name);
        var schema=File.ReadAllText(Path.Combine(root,"database/01_CreateDatabase.sql"));schema=schema[schema.IndexOf("-- ====== DANH MUC",StringComparison.Ordinal)..];Batches(schema);
        foreach(var file in new[]{"02_Triggers.sql","04_SV4_Migration.sql","04_SV4_Migration.sql","06_SV4_POS_Request.sql","06_SV4_POS_Request.sql","07_SV2_DanhGiaSanPham.sql","07_SV2_DanhGiaSanPham.sql","12_SV3_KhuyenMaiNhieuLoai.sql","12_SV3_KhuyenMaiNhieuLoai.sql","13_VaiTroKho.sql","13_VaiTroKho.sql","14_HoanLuotVoucher.sql","14_HoanLuotVoucher.sql","15_RangBuocChiMuc.sql","15_RangBuocChiMuc.sql"})Batches(File.ReadAllText(Path.Combine(root,"database",file)).Replace("USE BadmintonShop;",$"USE [{name}];",StringComparison.Ordinal));
        var saoLuu = new SaoLuuRepository();
        Test("DB-MIG17-01 restore check detects missing login columns", () => True(!saoLuu.CoCotDangNhapMigration17()));
        var migration17 = File.ReadAllText(Path.Combine(root, "database", "17_KhoaDangNhap.sql"))
            .Replace("USE BadmintonShop;", $"USE [{name}];", StringComparison.Ordinal);
        Batches(migration17);
        Batches(migration17);
        Test("DB-MIG17-02 restore check accepts the upgraded schema", () => True(saoLuu.CoCotDangNhapMigration17()));
        var migration18 = File.ReadAllText(Path.Combine(root, "database", "18_DaThanhToan.sql"))
            .Replace("USE BadmintonShop;", $"USE [{name}];", StringComparison.Ordinal);
        Batches(migration18);
        Batches(migration18);   // chay lai lan 2 phai an toan
        Test("DB-MIG18-01 migration 18 idempotent: HoaDon co DaThanhToan (mac dinh 0) va NgayThanhToan", () =>
        {
            Eq(2, ScalarInt("SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID('dbo.HoaDon') AND name IN ('DaThanhToan','NgayThanhToan')"));
            Eq(1, ScalarInt("SELECT COUNT(*) FROM sys.default_constraints WHERE name='DF_HoaDon_DaThanhToan'"));
        });
        nv=ScalarInt("INSERT NhanVien(HoTen,ChucVu) VALUES(N'SV4 TEST',N'Nhân viên bán hàng');SELECT CAST(SCOPE_IDENTITY() AS int)");
        DbHelper.ExecuteNonQuery("INSERT TaiKhoan(TenDangNhap,MatKhau,VaiTro,MaNV) VALUES('sv4test',@hash,'ADMIN',@nv)",new SqlParameter("@hash",MatKhauHelper.BamMatKhau("TestOnly@123")),new SqlParameter("@nv",nv));
        ncc=ScalarInt("INSERT NhaCungCap(TenNCC) VALUES(N'SV4 TEST');SELECT CAST(SCOPE_IDENTITY() AS int)");
        PhienDangNhap.BatDau(1,nv,"sv4-test","SV4 TEST",VaiTro.Admin);   // SEC-04: ham ghi cua Core can phien nhan vien; seed + cac bo kiem tra tich hop chay voi phien Admin gia
        dm1=new DanhMucRepository().Luu(new DanhMuc { TenDanhMuc="SV4 TEST Vợt" });dm2=new DanhMucRepository().Luu(new DanhMuc { TenDanhMuc="SV4 TEST Cầu" });
        sp1=new SanPhamRepository().Luu(new SanPham { TenSP="Vợt thử",MaDM=dm1,DonGiaBan=100,DonViTinh="Cây",TrangThai="Đang bán",SoLuongTon=999 });
        sp2=new SanPhamRepository().Luu(new SanPham { TenSP="Cầu thử",MaDM=dm2,DonGiaBan=50,DonViTinh="Ống",TrangThai="Đang bán" });
    }
    // TV1: dọn các CSDL test và seed đã đăng ký, báo tên CSDL còn sót nếu dọn thất bại
    private static bool DonCsdlTest()
    {
        if(dbTamDaTao.Count==0)return true;
        SqlConnection.ClearAllPools();
        bool thanhCong=true;
        foreach(var (server,name) in dbTamDaTao)
        {
            bool tienToHopLe=name.StartsWith(TienToDbTest,StringComparison.Ordinal) || name.StartsWith(TienToDbSeed,StringComparison.Ordinal);
            if(!tienToHopLe || name.Contains(']') || name.Contains((char)39))
            {
                Console.Error.WriteLine("Refused to drop unexpected database name: "+name);
                thanhCong=false;
                continue;
            }
            try
            {
                var b=new SqlConnectionStringBuilder { DataSource=server,InitialCatalog="master",IntegratedSecurity=true,TrustServerCertificate=true,ConnectTimeout=30 };
                using var c=new SqlConnection(b.ConnectionString);c.Open();
                using var cmd=new SqlCommand($"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END",c) { CommandTimeout=120 };cmd.ExecuteNonQuery();
                Console.WriteLine("Dropped test database: "+name);
            }
            catch(Exception ex)
            {
                Console.Error.WriteLine($"Database left behind on {server}: {name}. DROP failed: {ex.Message}");
                thanhCong=false;
            }
        }
        dbTamDaTao.Clear();
        return thanhCong;
    }
    private static void Batches(string sql)
    { foreach(var batch in Regex.Split(sql,@"^\s*GO\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase))if(!string.IsNullOrWhiteSpace(batch))DbHelper.ExecuteNonQuery(batch); }
    private static int ScalarInt(string sql)=>Convert.ToInt32(DbHelper.ExecuteScalar(sql));
    private static int Stock(int sp)=>new SanPhamRepository().LayTheoMa(sp)!.SoLuongTon;
    private static List<ChiTietHoaDon> Cart(int qty=1)=>[new ChiTietHoaDon { MaSP=sp1,SoLuong=qty,DonGia=100 }];
    private static int Online(string state="Chờ xác nhận",int qty=1)=>DbHelper.ExecuteTransaction((c,t)=>
    {
        using var h=new SqlCommand("INSERT HoaDon(LoaiBan,HinhThucTT,TrangThai) VALUES(N'Online',N'COD',@tt); SELECT CAST(SCOPE_IDENTITY() AS int);",c,t);h.Parameters.AddWithValue("@tt",state);var ma=(int)h.ExecuteScalar()!;
        using var line=new SqlCommand("INSERT ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES(@ma,@sp,@sl,100)",c,t);line.Parameters.AddWithValue("@ma",ma);line.Parameters.AddWithValue("@sp",sp1);line.Parameters.AddWithValue("@sl",qty);line.ExecuteNonQuery();return ma;
    });
    private static void Integration()
    {
        var dm=new DanhMucRepository();var sp=new SanPhamRepository();var hd=new HoaDonRepository();
        Test("I01 migration repeat / new stock always zero",()=> { Eq(0,Stock(sp1));Eq(0,Stock(sp2)); });
        Test("I02 category CRUD / duplicate / used delete",()=>
        { var id=dm.Luu(new DanhMuc { TenDanhMuc="  Temporary  " });Eq("Temporary",dm.LayTheoMa(id)!.TenDanhMuc);
          Reject(()=>dm.Luu(new DanhMuc { TenDanhMuc="Temporary" }));dm.Luu(new DanhMuc { MaDM=id,TenDanhMuc="Changed" });dm.Xoa(id);True(dm.LayTheoMa(id)==null);Reject(()=>dm.Xoa(dm1)); });
        Test("I03 invalid products / imports / edits preserve stock",()=>
        { var spBus=new SanPhamBUS();Reject(()=>spBus.Luu(new SanPham { TenSP="",MaDM=dm1,DonViTinh="Cây",TrangThai="Đang bán" }));Reject(()=>spBus.Luu(new SanPham { TenSP="Bad",MaDM=dm1,DonViTinh="Cây",TrangThai="Đang bán",DonGiaBan=-1 }));
          new PhieuNhapRepository().Them(new PhieuNhap { MaNV=nv,MaNCC=ncc },[new ChiTietPhieuNhap { MaSP=sp1,SoLuong=100,DonGia=70 },new ChiTietPhieuNhap { MaSP=sp2,SoLuong=100,DonGia=30 }]);
          var p=sp.LayTheoMa(sp1)!;p.SoLuongTon=100000;p.ThuongHieu="SV4";sp.Luu(p);Eq(100,Stock(sp1)); });
        Test("I04 POS success / trigger / cash / walk-in / retry",()=>
        { int before=Stock(sp1);var token=Guid.NewGuid();var id=hd.ThanhToanPOS(nv,Cart(2),250,token);var h=hd.LayTheoMa(id)!;
          Eq("Tại quầy",h.LoaiBan);Eq("Hoàn thành",h.TrangThai);True(h.MaKH==null);Eq(nv,h.MaNV!.Value);Eq(200m,h.TongTien);Eq(250m,h.TienKhachDua!.Value);Eq(before-2,Stock(sp1));
          Eq(id,hd.ThanhToanPOS(nv,Cart(2),250,token));Eq(before-2,Stock(sp1));Reject(()=>hd.ThanhToanPOS(nv,Cart(3),250,token)); });
        Test("I05 POS invalid/price/inactive/insufficient leaves no partial rows",()=>
        { int count=ScalarInt("SELECT COUNT(*) FROM HoaDon"),stock=Stock(sp1);
          Reject(()=>hd.ThanhToanPOS(nv,Cart(100000),100000000,Guid.NewGuid()));Reject(()=>hd.ThanhToanPOS(nv,Cart(),99,Guid.NewGuid()));
          Reject(()=>hd.ThanhToanPOS(nv,[new ChiTietHoaDon { MaSP=sp1,SoLuong=1,DonGia=99 }],100,Guid.NewGuid()));
          Reject(()=>hd.ThanhToanPOS(nv,[..Cart(),..Cart()],200,Guid.NewGuid()));
          sp.NgungBan(sp1);Reject(()=>hd.ThanhToanPOS(nv,Cart(),100,Guid.NewGuid()));var p=sp.LayTheoMa(sp1)!;p.TrangThai="Đang bán";sp.Luu(p);
          Eq(count,ScalarInt("SELECT COUNT(*) FROM HoaDon"));Eq(stock,Stock(sp1)); });
        Test("I06 trigger rollback after header and first valid line",()=>
        { int count=ScalarInt("SELECT COUNT(*) FROM HoaDon"),s1=Stock(sp1),s2=Stock(sp2);
          Reject(()=>DbHelper.ExecuteTransaction((c,t)=>
          { using var cmd=new SqlCommand("INSERT HoaDon DEFAULT VALUES;DECLARE @id int=SCOPE_IDENTITY();INSERT ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES(@id,@sp1,1,100);INSERT ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES(@id,@sp2,1000000,50);",c,t);
            cmd.Parameters.AddWithValue("@sp1",sp1);cmd.Parameters.AddWithValue("@sp2",sp2);cmd.ExecuteNonQuery();return 0; }));
          Eq(count,ScalarInt("SELECT COUNT(*) FROM HoaDon"));Eq(s1,Stock(sp1));Eq(s2,Stock(sp2)); });
        Test("I07 cancel reason / once / stale / no reopen",()=>
        { int id=Online(),before=Stock(sp1);Reject(()=>hd.ChuyenTrangThai(id,"Chờ xác nhận","Đã hủy","  "));
          hd.ChuyenTrangThai(id,"Chờ xác nhận","Đã hủy","Khách yêu cầu");Eq(before+1,Stock(sp1));Eq("Khách yêu cầu",hd.LayTheoMa(id)!.LyDoHuy);
          Reject(()=>hd.ChuyenTrangThai(id,"Chờ xác nhận","Đã hủy","Lặp"));Eq(before+1,Stock(sp1));Reject(()=>hd.ChuyenTrangThai(id,"Đã hủy","Đã xác nhận"));
          Reject(()=>DbHelper.ExecuteNonQuery("UPDATE HoaDon SET TrangThai=N'Chờ xác nhận' WHERE MaHD=@ma",new SqlParameter("@ma",id)));Eq(before+1,Stock(sp1)); });
        Test("I08 online sequence / stale update / no cancel after shipping",()=>
        { int id=Online();hd.ChuyenTrangThai(id,"Chờ xác nhận","Đã xác nhận");Reject(()=>hd.ChuyenTrangThai(id,"Chờ xác nhận","Đã hủy","Stale"));
          hd.ChuyenTrangThai(id,"Đã xác nhận","Đang giao");Reject(()=>hd.ChuyenTrangThai(id,"Đang giao","Đã hủy","Too late"));hd.ChuyenTrangThai(id,"Đang giao","Hoàn thành");Eq("Hoàn thành",hd.LayTheoMa(id)!.TrangThai); });
        Test("I09 concurrent identical POS only once",()=>
        { int stock=Stock(sp1);var token=Guid.NewGuid();var tasks=Enumerable.Range(0,2).Select(_=>Task.Run(()=>hd.ThanhToanPOS(nv,Cart(),100,token))).ToArray();Task.WaitAll(tasks);Eq(tasks[0].Result,tasks[1].Result);Eq(stock-1,Stock(sp1)); });
        Test("I10 competing orders for final stock",()=>
        { var product=sp.Luu(new SanPham { TenSP="Last stock",MaDM=dm1,DonGiaBan=10,DonViTinh="Cái",TrangThai="Đang bán" });
          new PhieuNhapRepository().Them(new PhieuNhap { MaNV=nv,MaNCC=ncc },[new ChiTietPhieuNhap { MaSP=product,SoLuong=1,DonGia=1 }]);
          var tasks=Enumerable.Range(0,2).Select(_=>Task.Run(()=> { try { hd.ThanhToanPOS(nv,[new ChiTietHoaDon { MaSP=product,SoLuong=1,DonGia=10 }],10,Guid.NewGuid());return true; }catch(InvalidOperationException) { return false; } })).ToArray();
          Task.WaitAll(tasks);Eq(1,tasks.Count(x=>x.Result));Eq(0,Stock(product)); });
        Test("I11 order date/state/type/search filters",()=>
        { var all=hd.LayDanhSachHienThi(DateTime.Today,DateTime.Today);True(all.Rows.Count>0);
          var id=(int)all.Rows[0]["MaHD"];Eq(1,hd.LayDanhSachHienThi(DateTime.Today,DateTime.Today,tuKhoa:id.ToString()).Rows.Count);
          True(hd.LayDanhSachHienThi(DateTime.Today,DateTime.Today,"Đã hủy","Online").AsEnumerable().All(r=>r.Field<string>("TrangThai")=="Đã hủy"));
          Reject(()=>hd.LayDanhSachHienThi(DateTime.Today,DateTime.Today.AddDays(-1))); });
        Test("I12 independent SV4 demo / rerun / monthly data / filters",()=>
        { var cs=new SqlConnectionStringBuilder(DbHelper.ConnectionString);var sql=File.ReadAllText(Path.Combine(root,"database/05_SV4_Demo.sql")).Replace("USE BadmintonShop;",$"USE [{cs.InitialCatalog}];");
          Batches(sql);int count=ScalarInt("SELECT COUNT(*) FROM HoaDon");Batches(sql);Eq(count,ScalarInt("SELECT COUNT(*) FROM HoaDon"));
          var tu=DateTime.Today.AddMonths(-13);var den=DateTime.Today;var src=new BaoCaoRepository().LayDuLieu(tu,den,null);var k=BaoCaoService.Tao(src,tu,den,null);
          var actual=Convert.ToDecimal(DbHelper.ExecuteScalar("SELECT SUM(TongTien) FROM HoaDon WHERE TrangThai=N'Hoàn thành'"));Eq(actual,k.TongDoanhThu);True(k.Bang["Theo tháng"].Rows.Count>=12);
          foreach(var ten in new[]{"Theo ngày","Theo tháng","Theo năm","Theo danh mục"})Eq(actual,k.Bang[ten].AsEnumerable().Sum(r=>r.Field<decimal>("Doanh thu")));
          var online=BaoCaoService.Tao(new BaoCaoRepository().LayDuLieu(tu,den,"Online"),tu,den,"Online");var pos=BaoCaoService.Tao(new BaoCaoRepository().LayDuLieu(tu,den,"Tại quầy"),tu,den,"Tại quầy");Eq(actual,online.TongDoanhThu+pos.TongDoanhThu);
          XuatTaiLieu.Excel(Path.Combine(output,"database-report.xlsx"),k);XuatTaiLieu.BaoCaoPdf(Path.Combine(output,"database-report.pdf"),k);
          using var wb=new XLWorkbook(Path.Combine(output,"database-report.xlsx"));Eq(actual,wb.Worksheet("Theo danh mục").Cell(3,2).GetValue<decimal>());
          Eq(actual,wb.Worksheet("Theo danh mục").Range(7,3,6+k.Bang["Theo danh mục"].Rows.Count,3).Cells().Sum(x=>x.GetValue<decimal>())); });
        Test("I13 simultaneous cancel returns stock once",()=>
        {
            int id=Online(),before=Stock(sp1);
            var tasks=Enumerable.Range(0,2).Select(_=>Task.Run(()=> { try { hd.ChuyenTrangThai(id,"Chờ xác nhận","Đã hủy","Concurrent test");return true; }catch(SqlException) { return false; } })).ToArray();
            Task.WaitAll(tasks);Eq(1,tasks.Count(x=>x.Result));Eq(before+1,Stock(sp1));
        });
        Test("I14 date inclusive end / empty date / product read compatibility",()=>
        {
            int id=Online();DbHelper.ExecuteNonQuery("UPDATE HoaDon SET NgayLap='20260131 23:59:59.997' WHERE MaHD=@ma",new SqlParameter("@ma",id));
            Eq(1,hd.LayDanhSachHienThi(new DateTime(2026,1,31),new DateTime(2026,1,31),tuKhoa:id.ToString()).Rows.Count);
            Eq(0,hd.LayDanhSachHienThi(new DateTime(2026,2,1),new DateTime(2026,2,1),tuKhoa:id.ToString()).Rows.Count);
            Eq(1,sp.LayTatCa("Vợt thử",dm1).Count);True(sp.LayDanhSachHienThi().Columns.Contains("TenDanhMuc"));
        });
        Test("I15 customer name/phone/email filters and saved receipt",()=>
        {
            int kh=Convert.ToInt32(DbHelper.ExecuteScalar("INSERT KhachHang(HoTen,SDT,Email,MatKhau) VALUES(N'Khách kiểm thử SV4','0900000000','sv4-test@example.invalid',@hash);SELECT CAST(SCOPE_IDENTITY() AS int)",new SqlParameter("@hash",MatKhauHelper.BamMatKhau("TestOnly@123"))));
            int id=Online();DbHelper.ExecuteNonQuery("UPDATE HoaDon SET MaKH=@kh WHERE MaHD=@hd",new SqlParameter("@kh",kh),new SqlParameter("@hd",id));
            foreach(var keyword in new[]{"Khách kiểm thử","0900000000","sv4-test@example.invalid"})Eq(id,hd.LayDanhSachHienThi(DateTime.Today,DateTime.Today,tuKhoa:keyword).Rows[0].Field<int>("MaHD"));
            var ma=hd.ThanhToanPOS(nv,Cart(),120,Guid.NewGuid());var header=hd.LayTheoMa(ma)!;var details=hd.LayChiTietHienThi(ma);
            XuatTaiLieu.HoaDonPdf(Path.Combine(output,"database-invoice.pdf"),header,details);
            Eq(header.TongTien,details.AsEnumerable().Sum(r=>r.Field<decimal>("ThanhTien"))-header.TienGiamGia);
        });
        Test("I16 product and invoice discounts applied once in SQL/report",()=>
        {
            int id=DbHelper.ExecuteTransaction((c,t)=>
            {
                using var cmd=new SqlCommand(@"INSERT HoaDon(LoaiBan,TrangThai,TienGiamGia) VALUES(N'Online',N'Hoàn thành',30);
                    DECLARE @hd int=SCOPE_IDENTITY();
                    INSERT ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia,GiamGia) VALUES(@hd,@sp1,2,100,7.5),(@hd,@sp2,1,50,0);
                    SELECT @hd;",c,t);cmd.Parameters.AddWithValue("@sp1",sp1);cmd.Parameters.AddWithValue("@sp2",sp2);return (int)cmd.ExecuteScalar()!;
            });
            Eq(205m,hd.LayTheoMa(id)!.TongTien);Eq(235m,hd.LayChiTietHienThi(id).AsEnumerable().Sum(r=>r.Field<decimal>("ThanhTien")));
            XuatTaiLieu.HoaDonPdf(Path.Combine(output,"discount-invoice.pdf"),hd.LayTheoMa(id)!,hd.LayChiTietHienThi(id));
            var raw=new BaoCaoRepository().LayDuLieu(DateTime.Today,DateTime.Today,null);var filtered=raw.Clone();
            foreach(var r in raw.AsEnumerable().Where(x=>x.Field<int>("MaHD")==id))filtered.ImportRow(r);
            var k=BaoCaoService.Tao(filtered,DateTime.Today,DateTime.Today,null);Eq(205m,k.TongDoanhThu);Eq(205m,k.Bang["Theo danh mục"].AsEnumerable().Sum(r=>r.Field<decimal>("Doanh thu")));
            var start=DateTime.Today.AddMonths(-13);var final=BaoCaoService.Tao(new BaoCaoRepository().LayDuLieu(start,DateTime.Today,null),start,DateTime.Today,null);
            Eq(Convert.ToDecimal(DbHelper.ExecuteScalar("SELECT SUM(TongTien) FROM HoaDon WHERE TrangThai=N'Hoàn thành'")),final.TongDoanhThu);
            XuatTaiLieu.Excel(Path.Combine(output,"database-report.xlsx"),final);XuatTaiLieu.BaoCaoPdf(Path.Combine(output,"database-report.pdf"),final);
        });
    }
    private static void Render()
    {
        PhienDangNhap.BatDau(1,nv,"sv4-test","SV4 TEST",VaiTro.Admin);
        foreach(var form in Forms())Test("GUI render "+form.GetType().Name,()=>
        {
            using(form)
            {
                form.Show();Pump(form);
                if(form is FrmDanhMuc)
                {
                    var controls=Controls(form).ToList();var grid=controls.OfType<DataGridView>().Single();grid.Rows[0].Selected=true;Application.DoEvents();
                    controls.OfType<Button>().Single(x=>x.Text=="Hủy").PerformClick();Pump(form);
                    True(controls.OfType<TextBox>().All(x=>x.Text.Length==0));True(controls.OfType<Label>().Any(x=>x.Text=="Danh mục mới"));
                }
                if(form is FrmPOS)
                {
                    // Màn POS mới: bấm thẻ sản phẩm còn hàng (ThePOS) để thêm vào giỏ, bỏ dòng qua hàm Bo của form
                    var card=Controls(form).First(c=>c.GetType().Name=="ThePOS" && ((BadmintonShop.Core.Models.SanPham)c.GetType().GetProperty("SanPham")!.GetValue(c)!).SoLuongTon>0);
                    typeof(Control).GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(card,[EventArgs.Empty]);Pump(form);
                    var cart=Controls(form).OfType<DataGridView>().Single(x=>x.DataSource is System.ComponentModel.BindingList<DongPOS>);
                    var list=(System.ComponentModel.BindingList<DongPOS>)cart.DataSource!;Eq(1,list.Count);
                    typeof(FrmPOS).GetMethod("Bo",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,null);Pump(form);Eq(0,list.Count);
                }
                using var bmp=new Bitmap(form.Width,form.Height);form.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(output,form.GetType().Name+".png"));form.Close();
            }
        });
        KetThucPhienTest();
    }
    private static IEnumerable<Control> Controls(Control parent)
    { foreach(Control child in parent.Controls) { yield return child;foreach(var descendant in Controls(child))yield return descendant; } }
}
