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

        Test("L04 LOG-03 multi-row cancel: one UPDATE cancelling orders of two vouchers and a non-voucher order, never below zero",()=>
        {
            ResetOffers();int p=Product(100,60);string v1=Ma("MA"),v2=Ma("MB");Offer("VOUCHER",10,code:v1,uses:5);Offer("VOUCHER",10,code:v2,uses:5);
            int stock0=Stock(p);
            int a1=pos.ThanhToanPOS(nv,Quote(p,1,v1),100,Guid.NewGuid()),a2=pos.ThanhToanPOS(nv,Quote(p,1,v1),100,Guid.NewGuid());   // 2 don dung v1 (POS khong theo khach)
            int b1=pos.ThanhToanPOS(nv,Quote(p,1,v2),100,Guid.NewGuid());
            ResetOffers();int none=pos.ThanhToanPOS(nv,Quote(p,1),100,Guid.NewGuid());                                                // don khong voucher
            Eq(2,Used(v1));Eq(1,Used(v2));Eq(stock0-4,Stock(p));
            DbHelper.ExecuteNonQuery($"UPDATE HoaDon SET TrangThai=N'Đã hủy',LyDoHuy=N'huy hang loat' WHERE MaHD IN ({a1},{a2},{b1},{none})");
            Eq(0,Used(v1));Eq(0,Used(v2));Eq(stock0,Stock(p));
            DbHelper.ExecuteNonQuery($"UPDATE HoaDon SET TrangThai=N'Đã hủy' WHERE MaHD IN ({a1},{a2},{b1},{none})");               // lan 2: khong hoan them
            Eq(0,Used(v1));Eq(0,Used(v2));Eq(stock0,Stock(p));Eq(0,Count("SELECT COUNT(*) FROM KM_TheoVoucher WHERE DaDung<0"));
        });
    }
}
