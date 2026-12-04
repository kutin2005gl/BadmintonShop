using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using Microsoft.Data.SqlClient;

// Hoi quy dot P1 khuyen mai: LOG-01 (hoa chon KM hoa don), LOG-02 (chon bac giam nhieu nhat), LOG-03 (huy don hoan luot voucher).
internal static partial class Program
{
    // Khong can CSDL: chon uu dai cap hoa don chi dua tren bac nguong + voucher da hop le
    private static void PromotionFixUnit()
    {
        Test("U20 LOG-01 tie invoice vs voucher selects invoice, voucher not consumed; voucher wins only when strictly larger",()=>
        {
            var bac=new KMTheoHD { MaCTKM=1,TongTienToiThieu=1_000_000m,PhanTramGG=5m };
            var hoa=new KMTheoVoucher { MaCTKM=2,MaVoucher="hoa5",PhanTramGG=5m,SoLuong=3 };
            var tie=TinhKhuyenMaiService.ChonGiamHoaDon(2_000_000m,bac,hoa);
            Eq(1,tie.MaCTKM!.Value);Eq(100_000m,tie.TienGiam);True(tie.MaVoucher==null);True(!tie.VoucherThang);True(tie.ConUuDaiThua);
            var hon=new KMTheoVoucher { MaCTKM=2,MaVoucher="hon",PhanTramGG=5.01m,SoLuong=3 };      // 100.200 > 100.000: lon hon 1 muc nho van thang
            var win=TinhKhuyenMaiService.ChonGiamHoaDon(2_000_000m,bac,hon);
            Eq(2,win.MaCTKM!.Value);Eq(100_200m,win.TienGiam);Eq("HON",win.MaVoucher);True(win.VoucherThang);
            var mot=TinhKhuyenMaiService.ChonGiamHoaDon(20m,new KMTheoHD { MaCTKM=1,PhanTramGG=10m },new KMTheoVoucher { MaCTKM=2,MaVoucher="V",PhanTramGG=10.4m }); // sau lam tron dong deu = 2 -> hoa
            True(mot.MaVoucher==null);Eq(1,mot.MaCTKM!.Value);
            var chiVoucher=TinhKhuyenMaiService.ChonGiamHoaDon(100m,null,hoa);Eq("HOA5",chiVoucher.MaVoucher);
            var khong=TinhKhuyenMaiService.ChonGiamHoaDon(100m,null,null);True(khong.MaCTKM==null && khong.TienGiam==0m);
        });
    }

    private static void PromotionFixChecks()
    {
        if(!new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog.StartsWith("BadmintonShop_SV4_Test_",StringComparison.Ordinal))throw new InvalidOperationException("Test database required.");
        var pos=new HoaDonRepository();var web=new DonHangOnlineRepository();var km=new KhuyenMaiRepository();var qly=new KhuyenMaiQuanLyRepository();

        Test("L01 LOG-01 integration: tie keeps invoice discount, voucher not recorded nor charged; larger voucher is recorded",()=>
        {
            ResetOffers();int p=Product(1_000_000m,20);string tie=Ma("T"),big=Ma("B");
            var ct=new KhuyenMaiQuanLyRepository.ChiTietKhuyenMai();ct.HoaDon.Rows.Add(500_000m,10m);ct.Voucher.Rows.Add(tie,10m,5,0);ct.Voucher.Rows.Add(big,11m,5,0);
            qly.Luu(Chuong("Hoa KM hoa don"),ct);
            var q=Quote(p,1,tie);True(q.MaVoucher==null);Eq(100_000m,q.TienGiamHoaDon);True(q.VoucherHopLeNhungThua);
            int hd=web.TaoDon(customer,"Test address","COD",q);
            Eq(0,Used(tie));True(km.LayVoucherCuaHoaDon(hd)==null);True(!km.KhachDaDungVoucher(customer,tie));
            int posId=pos.ThanhToanPOS(nv,Quote(p,1,tie),900_000m,Guid.NewGuid());Eq(0,Used(tie));True(km.LayVoucherCuaHoaDon(posId)==null);   // POS dung chung ket qua
            var win=Quote(p,1,big);Eq(big,win.MaVoucher);Eq(110_000m,win.TienGiamHoaDon);
            int hdWin=web.TaoDon(customer,"Test address","COD",win);Eq(1,Used(big));Eq(big,km.LayVoucherCuaHoaDon(hdWin));
        });

        Test("L02 LOG-02 overlapping invoice programs: pick the tier giving the customer the largest discount",()=>
        {
            ResetOffers();int a=Product(2_600_000m,5);
            var f1=new KhuyenMaiQuanLyRepository.ChiTietKhuyenMai();f1.HoaDon.Rows.Add(1_000_000m,5m);f1.HoaDon.Rows.Add(3_000_000m,6m);int id1=qly.Luu(Chuong("F1"),f1);
            var f2=new KhuyenMaiQuanLyRepository.ChiTietKhuyenMai();f2.HoaDon.Rows.Add(2_000_000m,2m);int id2=qly.Luu(Chuong("F2"),f2);
            var q=Quote(a,1);Eq(2_600_000m,q.TongTienHang);Eq(130_000m,q.TienGiamHoaDon);Eq(id1,q.MaCTKM!.Value);Eq(5m,q.PhanTramGiamHoaDon);
            var bac=km.LayBacHoaDon(2_600_000m,DateTime.Now)!;Eq(id1,bac.MaCTKM);Eq(5m,bac.PhanTramGG);
            var b=Product(3_100_000m,5);var q2=Quote(b,1);Eq(6m,q2.PhanTramGiamHoaDon);Eq(186_000m,q2.TienGiamHoaDon);Eq(id1,q2.MaCTKM!.Value);   // dat bac 6% thi lay 6%
            var c=Product(1_500_000m,5);var q3=Quote(c,1);Eq(5m,q3.PhanTramGiamHoaDon);Eq(id1,q3.MaCTKM!.Value);                                    // chua dat 2tr: chi bac 5%
            SameSaved(web.TaoDon(customer,"Test address","COD",q),q);
            // cung % thi chon bac co nguong cao hon (quy tac phu, on dinh)
            ResetOffers();var g=new KhuyenMaiQuanLyRepository.ChiTietKhuyenMai();g.HoaDon.Rows.Add(100_000m,5m);g.HoaDon.Rows.Add(500_000m,5m);int idg=qly.Luu(Chuong("G"),g);
            Eq(500_000m,km.LayBacHoaDon(600_000m,DateTime.Now)!.TongTienToiThieu);Eq(idg,km.LayBacHoaDon(600_000m,DateTime.Now)!.MaCTKM);
        });

        Test("L03 LOG-03 cancelling an order returns the voucher use + stock exactly once (Web customer and staff, single UPDATE)",()=>
        {
            ResetOffers();int p=Product(100,50);string vc=Ma("RF");Offer("VOUCHER",20,code:vc,uses:5);
            int stock0=Stock(p);Eq(0,Used(vc));
            int hd1=web.TaoDon(customer,"Test address","COD",Quote(p,1,vc));Eq(1,Used(vc));Eq(stock0-1,Stock(p));True(km.KhachDaDungVoucher(customer,vc));
            True(web.HuyDon(hd1,customer));                                                                    // khach huy
            Eq(0,Used(vc));Eq(stock0,Stock(p));True(!km.KhachDaDungVoucher(customer,vc));Eq(vc,km.LayVoucherCuaHoaDon(hd1));   // luot ve, ton ve, lich su ma van ghi
            DbHelper.ExecuteNonQuery("UPDATE HoaDon SET TrangThai=N'Đã hủy' WHERE MaHD=@id",new SqlParameter("@id",hd1));       // cap nhat lai da huy: khong doi gi
            Eq(0,Used(vc));Eq(stock0,Stock(p));
            DbHelper.ExecuteNonQuery("UPDATE HoaDon SET LyDoHuy=N'sua ly do' WHERE MaHD=@id",new SqlParameter("@id",hd1));      // sua cot khac cung khong hoan lan 2
            Eq(0,Used(vc));Eq(stock0,Stock(p));
            int hd2=web.TaoDon(customer,"Test address","COD",Quote(p,2,vc));Eq(1,Used(vc));                    // dung lai ma sau khi huy
            pos.ChuyenTrangThai(hd2,"Chờ xác nhận","Đã hủy","Nhan vien huy");Eq(0,Used(vc));Eq(stock0,Stock(p));   // nhan vien huy
            Reject(()=>pos.ChuyenTrangThai(hd2,"Chờ xác nhận","Đã hủy","Lap"));Eq(0,Used(vc));
            int hd3=web.TaoDon(customer,"Test address","COD",Quote(p,1,vc));Eq(1,Used(vc));
            pos.ChuyenTrangThai(hd3,"Chờ xác nhận","Đã xác nhận");Eq(1,Used(vc));                              // doi trang thai khac khong dong den luot
            Eq(1,Used(vc));
        });

        Test("L04 LOG-03 multi-row cancel: one UPDATE cancels orders of two vouchers + a non-voucher order; surviving orders keep their uses; second pass changes nothing",()=>
        {
            ResetOffers();int p=Product(100,60);string v1=Ma("MA"),v2=Ma("MB");Offer("VOUCHER",10,code:v1,uses:5);Offer("VOUCHER",10,code:v2,uses:5);
            int stock0=Stock(p);
            int a1=pos.ThanhToanPOS(nv,Quote(p,1,v1),100,Guid.NewGuid()),a2=pos.ThanhToanPOS(nv,Quote(p,1,v1),100,Guid.NewGuid()),a3=pos.ThanhToanPOS(nv,Quote(p,1,v1),100,Guid.NewGuid());   // 3 don dung v1; a3 KHONG bi huy
            int b1=pos.ThanhToanPOS(nv,Quote(p,1,v2),100,Guid.NewGuid()),b2=pos.ThanhToanPOS(nv,Quote(p,1,v2),100,Guid.NewGuid());                                                          // 2 don dung v2; b2 KHONG bi huy
            ResetOffers();int none=pos.ThanhToanPOS(nv,Quote(p,1),100,Guid.NewGuid());                                                                                                      // don khong voucher
            Eq(3,Used(v1));Eq(2,Used(v2));Eq(stock0-6,Stock(p));
            string ids=$"{a1},{a2},{b1},{none}";
            DbHelper.ExecuteNonQuery($"UPDATE HoaDon SET TrangThai=N'Đã hủy',LyDoHuy=N'huy hang loat' WHERE MaHD IN ({ids})");
            Eq(1,Used(v1));Eq(1,Used(v2));Eq(stock0-2,Stock(p));                                                // chi hoan dung so don bi huy, don con lai van giu luot
            DbHelper.ExecuteNonQuery($"UPDATE HoaDon SET TrangThai=N'Đã hủy' WHERE MaHD IN ({ids})");           // lan 2 (cung nhom don): khong doi gi, khong hoan lan hai
            Eq(1,Used(v1));Eq(1,Used(v2));Eq(stock0-2,Stock(p));Eq(0,Count("SELECT COUNT(*) FROM KM_TheoVoucher WHERE DaDung<0"));
            Eq(a3,Count("SELECT MaHD FROM HoaDon_Voucher WHERE MaHD=@id",new SqlParameter("@id",a3)));Eq(b2,Count("SELECT MaHD FROM HoaDon_Voucher WHERE MaHD=@id",new SqlParameter("@id",b2)));
        });

        Test("L05 LOG-03 upgrade: old develop trigger (stock only) + migration 14 alone fixes an existing database; rerun is safe",()=>
        {
            ResetOffers();int p=Product(100,30);string vc=Ma("UP");Offer("VOUCHER",10,code:vc,uses:5);
            string db=new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog;
            void Migration14()=>Batches(File.ReadAllText(Path.Combine(root,"database","14_HoanLuotVoucher.sql")).Replace("USE BadmintonShop;",$"USE [{db}];",StringComparison.Ordinal));
            try
            {
                DbHelper.ExecuteNonQuery(OldTrigger);                                                           // CSDL cu: trigger chi hoan kho
                int stock0=Stock(p);
                int old1=pos.ThanhToanPOS(nv,Quote(p,1,vc),100,Guid.NewGuid());Eq(1,Used(vc));
                DbHelper.ExecuteNonQuery("UPDATE HoaDon SET TrangThai=N'Đã hủy',LyDoHuy=N'cu' WHERE MaHD=@id",new SqlParameter("@id",old1));
                Eq(stock0,Stock(p));Eq(1,Used(vc));                                                              // chung minh loi cu: kho ve nhung luot voucher mat
                Migration14();Migration14();                                                                      // chay migration 14 hai lan
                int next=pos.ThanhToanPOS(nv,Quote(p,1,vc),100,Guid.NewGuid());Eq(2,Used(vc));
                DbHelper.ExecuteNonQuery("UPDATE HoaDon SET TrangThai=N'Đã hủy',LyDoHuy=N'moi' WHERE MaHD=@id",new SqlParameter("@id",next));
                Eq(1,Used(vc));Eq(stock0,Stock(p));                                                              // don huy sau migration da hoan luot
                DbHelper.ExecuteNonQuery("UPDATE HoaDon SET TrangThai=N'Đã hủy' WHERE MaHD=@id",new SqlParameter("@id",next));Eq(1,Used(vc));
            }
            finally { Migration14(); }                                                                           // luon dua CSDL test ve trigger moi
            True(Count("SELECT COUNT(*) FROM sys.sql_modules WHERE object_id=OBJECT_ID(N'dbo.trg_HoaDon_CapNhat') AND definition LIKE N'%KM_TheoVoucher%'")==1);
        });
    }
    // Ban trigger trg_HoaDon_CapNhat CU (develop truoc LOG-03, chi hoan kho) - dung cho ca test nang cap migration 14.
    private const string OldTrigger = """
CREATE OR ALTER TRIGGER trg_HoaDon_CapNhat ON HoaDon
AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;

    IF UPDATE(TrangThai)
    BEGIN
        IF EXISTS (SELECT 1 FROM inserted i JOIN deleted d ON d.MaHD = i.MaHD
                   WHERE d.TrangThai = N'Đã hủy' AND i.TrangThai <> N'Đã hủy')
        BEGIN
            RAISERROR (N'Khong the mo lai don hang da huy.', 16, 1);
            ROLLBACK TRANSACTION;
            RETURN;
        END

        -- Don vua chuyen sang "Đã hủy": cong lai ton kho
        UPDATE sp SET sp.SoLuongTon = sp.SoLuongTon + x.SL
        FROM SanPham sp
        JOIN (SELECT ct.MaSP, SUM(ct.SoLuong) AS SL
              FROM ChiTietHoaDon ct
              JOIN inserted i ON i.MaHD = ct.MaHD
              JOIN deleted  d ON d.MaHD = i.MaHD
              WHERE i.TrangThai = N'Đã hủy' AND d.TrangThai <> N'Đã hủy'
              GROUP BY ct.MaSP) x ON x.MaSP = sp.MaSP;
    END

    IF UPDATE(TienGiamGia)
    BEGIN
        UPDATE hd SET hd.TongTien =
            CASE WHEN ISNULL(x.Tong, 0) - hd.TienGiamGia < 0 THEN 0
                 ELSE ISNULL(x.Tong, 0) - hd.TienGiamGia END
        FROM HoaDon hd
        LEFT JOIN (SELECT MaHD, SUM(ThanhTien) AS Tong FROM ChiTietHoaDon GROUP BY MaHD) x
               ON x.MaHD = hd.MaHD
        WHERE hd.MaHD IN (SELECT MaHD FROM inserted);
    END
END;
""";
}
