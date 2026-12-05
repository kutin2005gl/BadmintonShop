using System.Data;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using BadmintonShop.Desktop;
using Microsoft.Data.SqlClient;

// Hoi quy dot P2 "CSDL + du lieu mau": DB-02 (bao ve so sach), DB-04 (HD tai quay mau), DB-05 (CHECK), DB-06 (chi muc),
// DB-07 (UNIQUE / email), DB-09 (du lieu mau nhat quan), DSK-09 (tong doi nhan vien).
internal static partial class Program
{
    // Danh sach cot khoa ngoai phai co chi muc (cot dau cua mot chi muc) - DB-06
    private static readonly (string Bang, string Cot)[] ChiMucKhoaNgoai =
    [
        ("ChiTietHoaDon","MaSP"),("ChiTietPhieuNhap","MaSP"),("HoaDon","MaNV"),("HoaDon","MaCTKM"),("HoaDon","TrangThai"),
        ("PhieuNhap","MaNCC"),("PhieuNhap","MaNV"),("KM_TheoSP","MaSP"),("KM_TheoVoucher","MaCTKM"),
        ("DanhGiaSanPham","MaKH"),("PhanHoi","MaKH"),("HoaDon_Voucher","MaVoucher"),
    ];

    // TV1: kiem tra DSK-09 khong can CSDL: tong doi / TB chi tinh don co nhan vien, don chua gan hien rieng
    private static void DatabaseP2Unit()
    {
        Test("U40 DSK-09 team total and average exclude orders without staff; unassigned shown separately",()=>
        {
            var t=Source();var d=new DateTime(2026,3,10);
            t.Rows.Add(1,d,"Tại quầy","Hoàn thành",100m,1,"A",1,"Vợt",1,100m,3,"NV ba",DBNull.Value,DBNull.Value);
            t.Rows.Add(2,d,"Tại quầy","Hoàn thành",300m,1,"A",1,"Vợt",3,300m,4,"NV bốn",DBNull.Value,DBNull.Value);
            t.Rows.Add(3,d,"Online","Hoàn thành",500m,1,"A",1,"Vợt",5,500m,DBNull.Value,DBNull.Value,DBNull.Value,DBNull.Value);
            t.Rows.Add(4,d,"Tại quầy","Đã hủy",999m,1,"A",1,"Vợt",9,999m,3,"NV ba",DBNull.Value,DBNull.Value);
            var k=BaoCaoService.Tao(t,d,d,null);
            var (tongDoi,chuaGan,soNguoi,tb)=FrmThongKe.TongDoiNhanVien(k);
            Eq(400m,tongDoi);Eq(500m,chuaGan);Eq(2,soNguoi);Eq(200m,tb);
            Eq(900m,k.Bang["Theo nhân viên"].AsEnumerable().Single(r=>r.Field<string>("Tên")=="Tất cả").Field<decimal>("Tổng"));   // tong ca ky van la 900, khong dung lam "tong doi"
            var rong=FrmThongKe.TongDoiNhanVien(BaoCaoService.Tao(Source(),d,d,null));Eq(0m,rong.TongDoi);Eq(0,rong.SoNguoi);Eq(0m,rong.TrungBinh);
        });
    }

    // TV1: chay mot lenh trong giao dich roi LUON rollback; nem SqlException neu CSDL tu choi (dung de thu rang buoc ma khong de lai dong)
    private static void Thu(string sql,params SqlParameter[] ps)
    {
        using var c=new SqlConnection(DbHelper.ConnectionString);c.Open();using var t=c.BeginTransaction();
        try { using var cmd=new SqlCommand(sql,c,t);cmd.Parameters.AddRange(ps);cmd.ExecuteNonQuery(); }
        finally { try { t.Rollback(); }catch(InvalidOperationException) { } }   // trigger chan co the da rollback san
    }
    // TV1: nhu Reject nhung bat buoc la SqlException va thong bao co chua doan mong doi
    private static void ChanBoiCsdl(Action a,string trongThongBao)
    {
        try { a(); }
        catch(SqlException ex) { True(ex.Message.Contains(trongThongBao,StringComparison.OrdinalIgnoreCase) || ex.Errors.Cast<SqlError>().Any(e=>e.Message.Contains(trongThongBao,StringComparison.OrdinalIgnoreCase)));return; }
        throw new Exception("Expected database to reject, but it was accepted");
    }
    // TV1: don thu nghiem cua 1 san pham (header + 1 dong), tra ve MaHD; dung trigger that
    private static int DonThu(int sp,int sl=1,string state="Chờ xác nhận")=>DbHelper.ExecuteTransaction((c,t)=>
    {
        using var h=new SqlCommand("INSERT HoaDon(LoaiBan,HinhThucTT,TrangThai) VALUES(N'Online',N'COD',@tt); SELECT CAST(SCOPE_IDENTITY() AS int);",c,t);h.Parameters.AddWithValue("@tt",state);var ma=(int)h.ExecuteScalar()!;
        using var line=new SqlCommand("INSERT ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES(@ma,@sp,@sl,100)",c,t);line.Parameters.AddWithValue("@ma",ma);line.Parameters.AddWithValue("@sp",sp);line.Parameters.AddWithValue("@sl",sl);line.ExecuteNonQuery();return ma;
    });
    private static decimal TongHd(int ma)=>Convert.ToDecimal(DbHelper.ExecuteScalar("SELECT TongTien FROM HoaDon WHERE MaHD=@m",new SqlParameter("@m",ma)));
    private static int Dem(string sql,params SqlParameter[] ps)=>Convert.ToInt32(DbHelper.ExecuteScalar(sql,ps));
    // TV1: so luong chi muc co cot dau la (bang, cot) tren CSDL hien tai
    private static int SoChiMuc(string bang,string cot)=>Dem(@"SELECT COUNT(*) FROM sys.index_columns ic
        JOIN sys.indexes i ON i.object_id=ic.object_id AND i.index_id=ic.index_id
        JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
        WHERE ic.object_id=OBJECT_ID(@b) AND ic.key_ordinal=1 AND c.name=@c AND i.is_hypothetical=0",new SqlParameter("@b","dbo."+bang),new SqlParameter("@c",cot));

    // TV1: kiem tra DB-02, DB-05, DB-06, DB-07 tren CSDL test (da chay 01 + 02 + migration + 15)
    private static void DatabaseP2Checks()
    {
        if(!new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog.StartsWith("BadmintonShop_SV4_Test_",StringComparison.Ordinal))throw new InvalidOperationException("Test database required.");
        var hd=new HoaDonRepository();

        Test("D01 DB-02 editing / deleting invoice lines is blocked; stock and total stay right",()=>
        {
            int p=Product(100,10);int a=DonThu(p,2),b=DonThu(p,1);Eq(7,Stock(p));Eq(200m,TongHd(a));
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("UPDATE ChiTietHoaDon SET SoLuong=5 WHERE MaHD=@m",new SqlParameter("@m",a)),"Không được sửa");
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("UPDATE ChiTietHoaDon SET DonGia=1 WHERE MaHD=@m",new SqlParameter("@m",a)),"Không được sửa");
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("UPDATE ChiTietHoaDon SET MaSP=@s WHERE MaHD=@m",new SqlParameter("@m",a),new SqlParameter("@s",sp2)),"Không được sửa");
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("UPDATE ChiTietHoaDon SET SoLuong=SoLuong+1 WHERE MaHD IN (@a,@b)",new SqlParameter("@a",a),new SqlParameter("@b",b)),"Không được sửa");   // nhieu dong: chan ca lenh
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("DELETE ChiTietHoaDon WHERE MaHD=@m",new SqlParameter("@m",a)),"Không được xóa chi tiết");
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("DELETE HoaDon WHERE MaHD=@m",new SqlParameter("@m",a)),"Không được xóa");              // xoa day chuyen qua CASCADE cung bi chan
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("DELETE HoaDon WHERE MaHD IN (@a,@b)",new SqlParameter("@a",a),new SqlParameter("@b",b)),"Không được xóa");
            Eq(7,Stock(p));Eq(200m,TongHd(a));Eq(100m,TongHd(b));Eq(2,Dem("SELECT COUNT(*) FROM ChiTietHoaDon WHERE MaHD IN (@a,@b)",new SqlParameter("@a",a),new SqlParameter("@b",b)));
            hd.ChuyenTrangThai(a,"Chờ xác nhận","Đã hủy","Khách đổi ý");Eq(9,Stock(p));   // luong huy don hop le van hoan kho dung
        });
        Test("D02 DB-02 cannot add a line to a cancelled invoice (stock would be taken forever)",()=>
        {
            int p=Product(100,10);int a=DonThu(p,1);hd.ChuyenTrangThai(a,"Chờ xác nhận","Đã hủy","Khách đổi ý");Eq(10,Stock(p));
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("INSERT ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES(@m,@s,1,100)",new SqlParameter("@m",a),new SqlParameter("@s",sp2)),"đã hủy");
            Eq(10,Stock(p));
        });
        Test("D03 DB-02 import lines / import slips cannot be edited or deleted; stock stays",()=>
        {
            int p=Product(100,0);new PhieuNhapRepository().Them(new PhieuNhap { MaNV=nv,MaNCC=ncc },[new ChiTietPhieuNhap { MaSP=p,SoLuong=10,DonGia=60 }]);
            int pn=Dem("SELECT MAX(MaPN) FROM PhieuNhap");Eq(10,Stock(p));
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("UPDATE ChiTietPhieuNhap SET SoLuong=1 WHERE MaPN=@m",new SqlParameter("@m",pn)),"Không được sửa");
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("UPDATE ChiTietPhieuNhap SET DonGia=1 WHERE MaPN=@m",new SqlParameter("@m",pn)),"Không được sửa");
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("DELETE ChiTietPhieuNhap WHERE MaPN=@m",new SqlParameter("@m",pn)),"Không được xóa chi tiết");
            ChanBoiCsdl(()=>DbHelper.ExecuteNonQuery("DELETE PhieuNhap WHERE MaPN=@m",new SqlParameter("@m",pn)),"Không được xóa");
            Eq(10,Stock(p));Eq(600m,Convert.ToDecimal(DbHelper.ExecuteScalar("SELECT TongTien FROM PhieuNhap WHERE MaPN=@m",new SqlParameter("@m",pn))));
            Eq(1,Dem("SELECT COUNT(*) FROM ChiTietPhieuNhap WHERE MaPN=@m",new SqlParameter("@m",pn)));
        });
        Test("D04 DB-05 CHECK rejects bad status / channel / payment / negative money; valid rows still accepted",()=>
        {
            Thu("INSERT SanPham(TenSP,MaDM,DonGiaBan,TrangThai) VALUES(N'ok',@d,1,N'Ngừng bán')",new SqlParameter("@d",dm1));
            Reject(()=>Thu("INSERT SanPham(TenSP,MaDM,DonGiaBan,TrangThai) VALUES(N'x',@d,1,N'abc xyz')",new SqlParameter("@d",dm1)));
            Reject(()=>Thu("UPDATE SanPham SET TrangThai=N'abc xyz' WHERE MaSP=@s",new SqlParameter("@s",sp1)));
            Thu("INSERT HoaDon(LoaiBan,HinhThucTT) VALUES(N'Tại quầy',N'Tiền mặt'),(N'Online',N'COD'),(N'Online',N'Online')");
            Reject(()=>Thu("INSERT HoaDon(LoaiBan,HinhThucTT) VALUES(N'abc',N'COD')"));
            Reject(()=>Thu("INSERT HoaDon(LoaiBan,HinhThucTT) VALUES(N'Online',N'xyz')"));
            Reject(()=>Thu("INSERT HoaDon(LoaiBan,HinhThucTT,TongTien) VALUES(N'Online',N'COD',-5)"));
            Reject(()=>Thu("INSERT HoaDon(LoaiBan,HinhThucTT,TienKhachDua) VALUES(N'Tại quầy',N'Tiền mặt',-100)"));
            Thu("INSERT HoaDon(LoaiBan,HinhThucTT,TienKhachDua) VALUES(N'Tại quầy',N'Tiền mặt',0)");
            int id=DonThu(Product(100,5),1);Reject(()=>Thu("UPDATE HoaDon SET TongTien=-5 WHERE MaHD=@m",new SqlParameter("@m",id)));
            Reject(()=>Thu("INSERT PhieuNhap(MaNCC,MaNV,TongTien) VALUES(@n,@v,-1)",new SqlParameter("@n",ncc),new SqlParameter("@v",nv)));
            Thu("INSERT PhieuNhap(MaNCC,MaNV,TongTien) VALUES(@n,@v,0)",new SqlParameter("@n",ncc),new SqlParameter("@v",nv));
        });
        Test("D05 DB-06 every listed foreign-key column has an index",()=>
        {
            var thieu=ChiMucKhoaNgoai.Where(x=>SoChiMuc(x.Bang,x.Cot)==0).Select(x=>x.Bang+"."+x.Cot).ToList();
            if(thieu.Count>0)throw new Exception("Missing index: "+string.Join(", ",thieu));
        });
        Test("D06 DB-07 staff email unique when set (NULLs allowed), customer email must be trimmed and shaped like an email",()=>
        {
            Thu("INSERT NhanVien(HoTen,ChucVu,Email) VALUES(N'A',N'Kho',NULL),(N'B',N'Kho',NULL),(N'C',N'Kho','p2-a@example.invalid')");
            Reject(()=>Thu("INSERT NhanVien(HoTen,ChucVu,Email) VALUES(N'A',N'Kho','p2-a@example.invalid'),(N'B',N'Kho','P2-A@EXAMPLE.INVALID')"));   // khac hoa/thuong van trung (collation CI)
            var repo=new NhanVienRepository();int n1=repo.Them(new NhanVien { HoTen="P2 trống 1",ChucVu="Kho",Email="  " }),n2=repo.Them(new NhanVien { HoTen="P2 trống 2",ChucVu="Kho",Email="" });
            True(repo.LayTheoMa(n1)!.Email==null && repo.LayTheoMa(n2)!.Email==null);   // email rong luu NULL de khong trung nhau
            repo.Them(new NhanVien { HoTen="P2 gốc",ChucVu="Kho",Email="sv4test-dup@example.invalid" });
            Reject(()=>repo.Them(new NhanVien { HoTen="P2 trùng",ChucVu="Kho",Email="SV4TEST-DUP@example.invalid" }));
            Thu("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(N'x','p2-ok@example.invalid','h'),(N'y','user@intranet','h')");
            foreach(var xau in new[]{" a@b.com","a@b.com ","  a@b.com  ","khong-phai-email","a@@b.com","@b.com","a@"})
                ChanBoiCsdl(()=>Thu("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(N'x',@e,'h')",new SqlParameter("@e",xau)),"CK_KhachHang_Email");
        });
        Test("D07 DB-07 one review per (customer, product); duplicate gives a friendly message",()=>
        {
            var dg=new DanhGiaRepository();int p=Product(100,1),p2=Product(100,1);
            int kh=Convert.ToInt32(DbHelper.ExecuteScalar("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(N'Khách đánh giá','p2-danhgia@example.invalid','h');SELECT CAST(SCOPE_IDENTITY() AS int)"));
            dg.ThemDanhGia(p,kh,5,"tốt");dg.ThemDanhGia(p2,kh,4,"ổn");   // san pham khac van duoc
            try { dg.ThemDanhGia(p,kh,1,"lần hai");throw new Exception("Expected duplicate review to be rejected"); }
            catch(ArgumentException ex) { Eq("Bạn đã đánh giá sản phẩm này.",ex.Message); }
            Eq(1,Dem("SELECT COUNT(*) FROM DanhGiaSanPham WHERE MaKH=@k AND MaSP=@p",new SqlParameter("@k",kh),new SqlParameter("@p",p)));
            Reject(()=>Thu("INSERT DanhGiaSanPham(MaSP,MaKH,SoSao,TrangThai) VALUES(@p,@k,3,N'Từ chối')",new SqlParameter("@p",p),new SqlParameter("@k",kh)));   // ke ca danh gia cu da bi tu choi
        });
        Test("D08 migration 15 replaces the legacy email CHECK and can be repeated",()=>
        {
            int ck=Dem("SELECT COUNT(*) FROM sys.check_constraints"),ix=Dem("SELECT COUNT(*) FROM sys.indexes"),tg=Dem("SELECT COUNT(*) FROM sys.triggers");
            DbHelper.ExecuteNonQuery(@"ALTER TABLE dbo.KhachHang DROP CONSTRAINT CK_KhachHang_Email;
                ALTER TABLE dbo.KhachHang WITH CHECK ADD CONSTRAINT CK_KhachHang_Email
                CHECK (DATALENGTH(Email) = DATALENGTH(LTRIM(RTRIM(Email))) AND Email LIKE '%_@_%._%');");
            ChayFile("15_RangBuocChiMuc.sql");
            Thu("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(N'x','user@intranet','h')");
            ChayFile("15_RangBuocChiMuc.sql");
            Eq(ck,Dem("SELECT COUNT(*) FROM sys.check_constraints"));Eq(ix,Dem("SELECT COUNT(*) FROM sys.indexes"));Eq(tg,Dem("SELECT COUNT(*) FROM sys.triggers"));
        });
    }

    // TV1: chay mot file trong database/ tren CSDL hien tai (doi USE BadmintonShop thanh CSDL dang dung; bo phan tao/xoa CSDL cua 01)
    private static void ChayFile(string file,string? tuDau=null)
    {
        var db=new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog;
        var sql=File.ReadAllText(Path.Combine(root,"database",file));
        if(tuDau!=null)sql=sql[sql.IndexOf(tuDau,StringComparison.Ordinal)..];
        Batches(sql.Replace("USE BadmintonShop;",$"USE [{db}];",StringComparison.Ordinal));
    }

    // TV1: dung CSDL "cai moi" thuc su (01 -> 02 -> 03 -> 04 -> 06 -> 07 -> 08 -> 11 -> 12 -> 13 -> 14) de kiem DB-04 / DB-06 / DB-09, roi xoa
    private static void CaiMoiChecks(string server)
    {
        var cu=DbHelper.ConnectionString;string name="BadmintonShop_SV4_Seed_"+DateTime.Now.ToString("yyyyMMddHHmmss")+"_"+Guid.NewGuid().ToString("N")[..8];
        var b=new SqlConnectionStringBuilder { DataSource=server,InitialCatalog="master",IntegratedSecurity=true,TrustServerCertificate=true,ConnectTimeout=30 };
        try
        {
            using(var c=new SqlConnection(b.ConnectionString)) { c.Open();using var cmd=new SqlCommand($"CREATE DATABASE [{name}]",c) { CommandTimeout=120 };cmd.ExecuteNonQuery(); }
            b.InitialCatalog=name;DbHelper.ConnectionString=b.ConnectionString;Ghi("Fresh-install test database: "+name);
            ChayFile("01_CreateDatabase.sql","-- ====== DANH MUC");
            foreach(var f in new[]{"02_Triggers.sql","03_SampleData.sql","04_SV4_Migration.sql","06_SV4_POS_Request.sql","07_SV2_DanhGiaSanPham.sql","08_SV1_KhachHangHaNoi.sql","11_SV3_GhiChuDon.sql","12_SV3_KhuyenMaiNhieuLoai.sql","13_VaiTroKho.sql","14_HoanLuotVoucher.sql"})ChayFile(f);

            Test("F01 DB-06 fresh install already has every foreign-key index (incl. IX_HDVC_Voucher)",()=>
            {
                var thieu=ChiMucKhoaNgoai.Where(x=>SoChiMuc(x.Bang,x.Cot)==0).Select(x=>x.Bang+"."+x.Cot).ToList();
                if(thieu.Count>0)throw new Exception("Missing index: "+string.Join(", ",thieu));
                Eq(1,Dem("SELECT COUNT(*) FROM sys.indexes WHERE name='IX_HDVC_Voucher' AND object_id=OBJECT_ID('dbo.HoaDon_Voucher')"));
            });
            Test("F02 DB-05/07 fresh install has every new constraint",()=>
            {
                foreach(var ten in new[]{"CK_SanPham_TrangThai","CK_HoaDon_LoaiBan","CK_HoaDon_HinhThucTT","CK_HoaDon_TongTien","CK_PhieuNhap_TongTien","CK_HoaDon_TienKhachDua","CK_KhachHang_Email"})
                    Eq(1,Dem("SELECT COUNT(*) FROM sys.check_constraints WHERE name=@n AND is_not_trusted=0",new SqlParameter("@n",ten)));
                Eq(1,Dem("SELECT COUNT(*) FROM sys.key_constraints WHERE name='UQ_DanhGia_KH_SP'"));Eq(1,Dem("SELECT COUNT(*) FROM sys.indexes WHERE name='UX_NhanVien_Email' AND is_unique=1 AND has_filter=1"));
                foreach(var ten in new[]{"trg_CTHD_ChanSuaXoa","trg_CTPN_ChanSuaXoa","trg_HoaDon_ChanXoa","trg_PhieuNhap_ChanXoa"})Eq(1,Dem("SELECT COUNT(*) FROM sys.triggers WHERE name=@n",new SqlParameter("@n",ten)));
            });
            Test("F03 DB-04 sample POS invoices have staff and cover all 4 quarters of 2026 with several staff",()=>
            {
                for(int q=1;q<=4;q++)True(Dem("SELECT COUNT(*) FROM HoaDon WHERE LoaiBan=N'Tại quầy' AND MaNV IS NOT NULL AND YEAR(NgayLap)=2026 AND DATEPART(QUARTER,NgayLap)=@q",new SqlParameter("@q",q))>=4);
                for(int m=1;m<=11;m++)True(Dem("SELECT COUNT(*) FROM HoaDon WHERE LoaiBan=N'Tại quầy' AND MaNV IS NOT NULL AND YEAR(NgayLap)=2026 AND MONTH(NgayLap)=@m",new SqlParameter("@m",m))>=2);
                True(Dem("SELECT COUNT(DISTINCT MaNV) FROM HoaDon WHERE LoaiBan=N'Tại quầy' AND MaNV IS NOT NULL")>=3);
                Eq(0,Dem("SELECT COUNT(*) FROM HoaDon WHERE LoaiBan=N'Tại quầy' AND (MaNV IS NULL OR TrangThai<>N'Hoàn thành')"));
            });
            Test("F04 DB-04 staff sales report and top products are not empty; team total excludes unassigned online orders",()=>
            {
                var tu=new DateTime(2026,1,1);var den=new DateTime(2026,12,31);var k=BaoCaoService.Tao(new BaoCaoRepository().LayDuLieu(tu,den,null),tu,den,null);
                var nvRows=k.Bang["Theo nhân viên"].AsEnumerable().Where(r=>!r.IsNull("Mã") && r.Field<decimal>("Tổng")>0).ToList();True(nvRows.Count>=3);
                var (tongDoi,chuaGan,soNguoi,tb)=FrmThongKe.TongDoiNhanVien(k);
                True(tongDoi>0 && chuaGan>0);Eq(nvRows.Sum(r=>r.Field<decimal>("Tổng")),tongDoi);Eq(nvRows.Count,soNguoi);Eq(Math.Round(tongDoi/soNguoi),tb);
                True(k.Bang["Bán chạy"].Rows.Count>=10);
                var theoQuy=k.Bang.First(x=>x.Key.StartsWith("Theo sản phẩm",StringComparison.Ordinal)).Value;
                foreach(var col in new[]{"Q1","Q2","Q3","Q4"})True(theoQuy.AsEnumerable().Sum(r=>r.Field<decimal>(col))>0);
            });
            Test("F05 DB-04 every sample POS invoice has the correct discount and total; stock never negative",()=>
            {
                var hoaDonMau = DbHelper.ExecuteQuery(@"SELECT h.MaHD,h.NgayLap,h.MaCTKM,h.TienGiamGia,h.TongTien,
                    (SELECT SUM(c.ThanhTien) FROM ChiTietHoaDon c WHERE c.MaHD=h.MaHD) AS TongTienHang
                    FROM HoaDon h WHERE h.GhiChu=N'[MAU_SV4]'");
                Eq(30, hoaDonMau.Rows.Count);
                var km = new KhuyenMaiRepository();
                foreach (DataRow row in hoaDonMau.Rows)
                {
                    var tongTienHang = row.Field<decimal>("TongTienHang");
                    var bac = km.LayBacHoaDon(tongTienHang, row.Field<DateTime>("NgayLap"));
                    var giam = TinhKhuyenMaiService.ChonGiamHoaDon(tongTienHang, bac, null);
                    Eq(giam.MaCTKM, row.Field<int?>("MaCTKM"));
                    Eq(giam.TienGiam, row.Field<decimal>("TienGiamGia"));
                    Eq(tongTienHang - giam.TienGiam, row.Field<decimal>("TongTien"));
                }
                Eq(0,Dem(@"SELECT COUNT(*) FROM HoaDon_Voucher v JOIN HoaDon h ON h.MaHD=v.MaHD
                    WHERE h.GhiChu=N'[MAU_SV4]'"));
                Eq(0,Dem("SELECT COUNT(*) FROM SanPham WHERE SoLuongTon<0"));
                // ton kho = tong nhap - tong ban (khong tinh don huy) cho moi san pham
                Eq(0,Dem(@"SELECT COUNT(*) FROM SanPham s WHERE s.SoLuongTon <>
                    ISNULL((SELECT SUM(SoLuong) FROM ChiTietPhieuNhap WHERE MaSP=s.MaSP),0)
                  - ISNULL((SELECT SUM(c.SoLuong) FROM ChiTietHoaDon c JOIN HoaDon h ON h.MaHD=c.MaHD WHERE c.MaSP=s.MaSP AND h.TrangThai<>N'Đã hủy'),0)"));
            });
            Test("F06 DB-09 no product is sold before its first import slip",()=>
            {
                Eq(0,Dem(@"SELECT COUNT(*) FROM (
                    SELECT c.MaSP, MIN(h.NgayLap) AS Ban FROM ChiTietHoaDon c JOIN HoaDon h ON h.MaHD=c.MaHD GROUP BY c.MaSP) b
                    LEFT JOIN (SELECT d.MaSP, MIN(p.NgayNhap) AS Nhap FROM ChiTietPhieuNhap d JOIN PhieuNhap p ON p.MaPN=d.MaPN GROUP BY d.MaSP) n ON n.MaSP=b.MaSP
                    WHERE n.Nhap IS NULL OR b.Ban < n.Nhap"));
            });
            Test("F07 DB-09 every voucher: DaDung = number of non-cancelled HoaDon_Voucher rows",()=>
            {
                var sai=DbHelper.ExecuteQuery(@"SELECT v.MaVoucher,v.DaDung,(SELECT COUNT(*) FROM HoaDon_Voucher x JOIN HoaDon h ON h.MaHD=x.MaHD WHERE x.MaVoucher=v.MaVoucher AND h.TrangThai<>N'Đã hủy') AS Dem
                    FROM KM_TheoVoucher v").AsEnumerable().Where(r=>r.Field<int>("DaDung")!=r.Field<int>("Dem")).Select(r=>r.Field<string>("MaVoucher")).ToList();
                if(sai.Count>0)throw new Exception("DaDung mismatch: "+string.Join(", ",sai));
                Eq(1,Dem("SELECT DaDung FROM KM_TheoVoucher WHERE MaVoucher='WELCOME10'"));Eq(3,Dem("SELECT DaDung FROM KM_TheoVoucher WHERE MaVoucher='HETLUOT'"));
            });
            Test("F08 DB-09 every sample password is a BCrypt hash (no marker strings)",()=>
            {
                var bad=DbHelper.ExecuteQuery("SELECT Email FROM KhachHang WHERE MatKhau NOT LIKE '$2_$11$%' OR LEN(MatKhau)<>60 UNION ALL SELECT TenDangNhap FROM TaiKhoan WHERE MatKhau NOT LIKE '$2_$11$%' OR LEN(MatKhau)<>60").AsEnumerable().Select(r=>r.Field<string>(0)).ToList();
                if(bad.Count>0)throw new Exception("Not a BCrypt hash: "+string.Join(", ",bad));
                True(!MatKhauHelper.KiemTra("KHONG_DANG_NHAP",DbHelper.ExecuteScalar("SELECT MatKhau FROM KhachHang WHERE Email='kh.hn01@example.com'")!.ToString()!));
            });
            Test("F09 migrations 15 and 16 run twice on a fresh install without changing data",()=>
            {
                // TV1: chụp tổng và dấu vết dữ liệu mẫu để đối chiếu sau khi chạy lại migration
                string snap()=>string.Join("|",Dem("SELECT COUNT(*) FROM HoaDon"),Dem("SELECT COUNT(*) FROM PhieuNhap"),Dem("SELECT COUNT(*) FROM HoaDon_Voucher"),Dem("SELECT COUNT(*) FROM sys.check_constraints"),Dem("SELECT COUNT(*) FROM sys.indexes"),
                    DbHelper.ExecuteScalar("SELECT CHECKSUM_AGG(CHECKSUM(MaHD,MaCTKM,TienGiamGia,TongTien)) FROM HoaDon"),
                    DbHelper.ExecuteScalar("SELECT CHECKSUM_AGG(CHECKSUM(MaSP,SoLuongTon)) FROM SanPham"),DbHelper.ExecuteScalar("SELECT SUM(TongTien) FROM HoaDon"),DbHelper.ExecuteScalar("SELECT SUM(DaDung) FROM KM_TheoVoucher"),
                    DbHelper.ExecuteScalar("SELECT CHECKSUM_AGG(CHECKSUM(MaKH,MatKhau)) FROM KhachHang"),DbHelper.ExecuteScalar("SELECT CHECKSUM_AGG(CHECKSUM(MaPN,NgayNhap)) FROM PhieuNhap"));
                var truoc=snap();
                foreach(var f in new[]{"15_RangBuocChiMuc.sql","16_DuLieuMauNhatQuan.sql","15_RangBuocChiMuc.sql","16_DuLieuMauNhatQuan.sql"})ChayFile(f);
                Eq(truoc,snap());

                // Giả lập dữ liệu POS mẫu cũ chỉ có giảm theo sản phẩm.
                DbHelper.ExecuteNonQuery("UPDATE HoaDon SET MaCTKM=NULL,TienGiamGia=0 WHERE GhiChu=N'[MAU_SV4]'");
                ChayFile("16_DuLieuMauNhatQuan.sql");
                Eq(truoc,snap());
            });
            Test("F10 BadmintonShop.sql single-file install contains migrations 12, 13 and 14 (DB-01)",()=>
            {
                var tong=File.ReadAllText(Path.Combine(root,"database/BadmintonShop.sql"));
                True(tong.Contains("HoaDon_Voucher") && tong.Contains("IX_HDVC_Voucher"));                        // 12
                True(tong.Contains("CK_TaiKhoan_VaiTro") && Regex.IsMatch(tong,@"VaiTro IN \('ADMIN','QUANLY','NHANVIEN','KHO'\)") && tong.Contains("UPDATE TaiKhoan SET VaiTro = 'KHO'"));   // 13
                True(tong.Contains("DB-03 / LOG-03"));                                                              // 14
                True(tong.Contains("trg_CTHD_ChanSuaXoa") && tong.Contains("[MAU_SV4]"));
            });
        }
        catch(Exception ex) { failed++;Ghi("FAIL FRESH-INSTALL SETUP: "+ex); }
        finally
        {
            DbHelper.ConnectionString=cu;
            try
            {
                b.InitialCatalog="master";using var c=new SqlConnection(b.ConnectionString);c.Open();
                using var cmd=new SqlCommand($"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END",c) { CommandTimeout=120 };cmd.ExecuteNonQuery();
                Ghi("Dropped fresh-install test database: "+name);
            }
            catch(Exception ex) { Ghi("Could not drop "+name+": "+ex.Message); }
        }
    }
}
