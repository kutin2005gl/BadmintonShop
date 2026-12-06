using BadmintonShop.Core.Models;
using BadmintonShop.Web.Controllers;

// Tim kiem / loc san pham nhieu lua chon: cung nhom = HOAC, khac nhom = VA, tu khoa = VA voi tat ca
internal static partial class Program
{
    // TV1: kiem tra logic loc nhieu danh muc/thuong hieu (OR trong nhom, AND giua nhom va voi tu khoa), khong can CSDL
    private static void LocNhieuLuaChonUnit()
    {
        SanPham P(int ma,int dm,string ten,string th)=>new SanPham{MaSP=ma,MaDM=dm,TenSP=ten,ThuongHieu=th,TrangThai="Đang bán"};
        var ds=new List<SanPham>{P(1,1,"Vợt Astrox","Yonex"),P(2,1,"Vợt Thruster","Victor"),P(3,2,"Áo thi đấu","Yonex"),P(4,2,"Áo Polo","Li-Ning"),P(5,3,"Cầu lông","Victor"),P(6,4,"Balo","Kumpoo")};
        string Ma(IEnumerable<SanPham> x)=>string.Join(",",x.Select(s=>s.MaSP).OrderBy(i=>i));
        Test("L01 loc nhieu: nhom danh muc la HOAC (maDM=1&maDM=3 -> SP cua DM 1 hoac 3)",()=>
        {
            Eq("1,2,5",Ma(SanPhamController.LocNhieuLuaChon(ds,null,[1,3],null)));
            Eq("1,2",Ma(SanPhamController.LocNhieuLuaChon(ds,null,[1],null)));
        });
        Test("L02 loc nhieu: nhom thuong hieu la HOAC, khong phan biet hoa thuong / khoang trang",()=>
            Eq("1,2,3,5",Ma(SanPhamController.LocNhieuLuaChon(ds,null,null,["yonex"," VICTOR "]))));
        Test("L03 loc nhieu: giua hai nhom la VA, ket hop tu khoa cung la VA",()=>
        {
            Eq("1,3",Ma(SanPhamController.LocNhieuLuaChon(ds,null,[1,2],["Yonex"])));
            Eq("3",Ma(SanPhamController.LocNhieuLuaChon(ds,"ao",[1,2],["Yonex","Victor"])));      // khong dau + VA
            Eq("",Ma(SanPhamController.LocNhieuLuaChon(ds,"balo",[1,2],["Kumpoo"])));
            Eq("1",Ma(SanPhamController.LocNhieuLuaChon(ds,"vot astrox",[1,3],["Yonex","Victor"])));
        });
        Test("L04 loc nhieu: nhom rong = khong gioi han; dieu kien phu (gia) van la VA",()=>
        {
            Eq("1,2,3,4,5,6",Ma(SanPhamController.LocNhieuLuaChon(ds,null,null,null)));
            Eq("1,2,3,4,5,6",Ma(SanPhamController.LocNhieuLuaChon(ds,"  ",[],["",""," "])));
            Eq("1,3",Ma(SanPhamController.LocNhieuLuaChon(ds,null,null,["Yonex"],sp=>sp.MaSP<5)));
            Eq("2",Ma(SanPhamController.LocNhieuLuaChon(ds,null,[1,2],["Victor"],sp=>sp.MaSP<5)));
        });
        Test("L05 loc nhieu: tham so don cu (?maDM=3, ?thuongHieu=Yonex) van chay nhu danh sach 1 phan tu",()=>
        {
            Eq("5",Ma(SanPhamController.LocNhieuLuaChon(ds,null,[3],null)));
            Eq("1,3",Ma(SanPhamController.LocNhieuLuaChon(ds,null,null,["Yonex"])));
            Eq("1",Ma(SanPhamController.LocNhieuLuaChon(ds,null,[1,1,-5,0],["Yonex","yonex"],sp=>sp.MaSP<4)));
        });
        Test("L06 mo ta bo loc: (A hoac B) va (C hoac D) · tu khoa, 1 muc khong ngoac, rong thi rong",()=>
        {
            Eq("Đang lọc: (Phụ kiện hoặc Quần áo) và (Yonex hoặc Victor) · từ khóa: “áo”",SanPhamController.MoTaLoc(["Phụ kiện","Quần áo"],["Yonex","Victor"]," áo ",null));
            Eq("Đang lọc: Vợt và Yonex · giá: Dưới 1 triệu",SanPhamController.MoTaLoc(["Vợt"],["Yonex"],null,"Dưới 1 triệu"));
            Eq("Đang lọc: từ khóa: “x”",SanPhamController.MoTaLoc([],[],"x",null));
            Eq("",SanPhamController.MoTaLoc([],[],null,null));
        });
        Test("L07 duong dan loc dung tham so lap lai, bo tham so rong, ma hoa ky tu dac biet",()=>
        {
            Eq("/SanPham?tuKhoa=%C3%A1o&maDM=1&maDM=3&thuongHieu=Yonex&thuongHieu=Li-Ning&mucGia=a&sapXep=gia-tang&trang=2",
                SanPhamController.TaoDuongDanLoc("/SanPham",[1,3],["Yonex","Li-Ning"],"áo","a","gia-tang",2));
            Eq("/SanPham",SanPhamController.TaoDuongDanLoc("/SanPham",[],[],null,null,null,1));
        });
    }
}
