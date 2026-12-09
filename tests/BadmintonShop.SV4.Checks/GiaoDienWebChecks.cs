using System.Net;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using BadmintonShop.Web.Controllers;
using BadmintonShop.Web.Infrastructure;
using BadmintonShop.Web.Models;
using BadmintonShop.Web.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Sua loi giao dien Web (nhom p4): WEB-02/03/05/07, LOG-07/11, SE-04/LOG-05/SE-10
internal static partial class Program
{
    private static void GiaoDienWebUnit()
    {
        Test("U36 gioi han nut tang so luong = min(ton kho, 99); het hang co tieu de rieng",()=>
        {
            Eq(5,new DongGioHang{TonKho=5,SoLuong=1}.GioiHanSoLuong);Eq(99,new DongGioHang{TonKho=500,SoLuong=1}.GioiHanSoLuong);Eq(0,new DongGioHang{TonKho=0,SoLuong=1}.GioiHanSoLuong);
            True(new DongGioHang{TonKho=5,SoLuong=5}.DatGioiHan);True(!new DongGioHang{TonKho=5,SoLuong=4}.DatGioiHan);True(new DongGioHang{TonKho=500,SoLuong=99}.DatGioiHan);
            Eq("Tối đa 5 sản phẩm",new DongGioHang{TonKho=5,SoLuong=5}.TieuDeNutTang);Eq("Đã hết hàng",new DongGioHang{TonKho=0,SoLuong=1}.TieuDeNutTang);True(new DongGioHang{TonKho=0}.HetHang);
        });
        Test("U30 SE-04 SDT di dong VN: chuan hoa +84/84/khoang trang/cham, chi nhan 03/05/07/08/09",()=>
        {
            foreach(var (vao,ra) in new (string?,string?)[]{("0912345678","0912345678"),("+84 912-345-678","0912345678"),("84912345678","0912345678"),("0912.345.678","0912345678"),
                (" 0912 345 678 ","0912345678"),("(091) 234 5678","0912345678"),("0392345678","0392345678"),("0502345678","0502345678"),("0702345678","0702345678"),("0802345678","0802345678"),
                ("12345",null),("123",null),("",null),("   ",null),(null,null),("0212345678",null),("0112345678",null),("09123456789",null),("091234567",null),
                ("+1 (555) 000-0000",null),("abc0912345678",null),("0912abc678",null),("+0912345678",null),("0281234567",null)})
                Eq(ra,KiemTraDuLieu.ChuanHoaSdtDiDong(vao));
            Eq(KiemTraDuLieu.ChuanHoaSdtDiDong("+84912345678"),KhachHangRepository.ChuanHoaSDT("0912 345 678"));
        });
        Test("U35 SE-04 tra cuu don cu: SDT khong chuan van tra theo day chu so, qua ngan thi null",()=>
        {
            Eq("0912345678",KhachHangRepository.ChuanHoaSdtTraCuu("+84 912 345 678"));Eq("0212345678",KhachHangRepository.ChuanHoaSdtTraCuu("(021) 234-5678"));
            Eq("01234567890",KhachHangRepository.ChuanHoaSdtTraCuu("0123 456 7890"));True(KhachHangRepository.ChuanHoaSdtTraCuu("123")==null);True(KhachHangRepository.ChuanHoaSdtTraCuu("")==null);
        });
        Test("U31 SE-04 attribute [SoDienThoaiVN]: de trong hop le, sai dinh dang bao tieng Viet",()=>
        {
            var a=new SoDienThoaiVNAttribute();
            True(a.IsValid(null));True(a.IsValid(""));True(a.IsValid("+84 912 345 678"));True(!a.IsValid("12345"));True(!a.IsValid("0212345678"));
            True(a.FormatErrorMessage("SDT").StartsWith("Số điện thoại không hợp lệ"));
        });
        Test("U32 WEB-07 dinh dang tien thong nhat bang ₫ (khoang gia + banner)",()=>
        {
            True(new MucGia(0,3_000_000m).Nhan.Contains("₫") && !new MucGia(0,3_000_000m).Nhan.Contains("đ"));
            Eq("Dưới "+3_000_000m.Dong(),new MucGia(0,3_000_000m).Nhan);
            True(new MucGia(1_000_000m,null).Nhan.EndsWith("trở lên") && new MucGia(1_000_000m,null).Nhan.Contains("₫"));
            True(File.ReadAllText(Path.Combine(root,"BadmintonShop.Web/Views/Shared/_Layout.cshtml")).Contains("Miễn phí vận chuyển cho mọi đơn hàng"));
        });
        Test("U33 WEB-03/SE-10 sap xep theo gia SAU khuyen mai (gia-tang/gia-giam, cung gia theo MaSP)",()=>
        {
            var a=new SanPham{MaSP=1,DonGiaBan=1_000_000m};var b=new SanPham{MaSP=2,DonGiaBan=600_000m};var c=new SanPham{MaSP=3,DonGiaBan=500_000m};
            decimal Gia(SanPham s)=>s.MaSP==1?500_000m:s.DonGiaBan;      // A giam 50%: khach thay 500.000
            Eq("1,3,2",string.Join(",",SanPhamController.SapXepTheoGia([b,c,a],Gia,false).Select(x=>x.MaSP)));
            Eq("2,1,3",string.Join(",",SanPhamController.SapXepTheoGia([a,b,c],Gia,true).Select(x=>x.MaSP)));
        });
        Test("U34 LOG-11 thong bao kiem tra du lieu tieng Viet (StringLength + model binding)",()=>
        {
            string Loi(object model,string prop)
            {
                var ctx=new System.ComponentModel.DataAnnotations.ValidationContext(model);var kq=new List<System.ComponentModel.DataAnnotations.ValidationResult>();
                System.ComponentModel.DataAnnotations.Validator.TryValidateObject(model,ctx,kq,true);return string.Join("|",kq.Where(r=>r.MemberNames.Contains(prop)).Select(r=>r.ErrorMessage));
            }
            var hs=new HoSoViewModel{HoTen="A",DiaChi=new string('a',256),SDT=new string('1',21)};
            True(!Loi(hs,"DiaChi").Contains("The field") && Loi(hs,"DiaChi").Contains("255"));
            True(!Loi(hs,"SDT").Contains("The field"));
            var dk=new DangKyViewModel{HoTen="A",Email="a@b.vn",MatKhau="Abcdef12",XacNhanMatKhau="Abcdef12",SDT="+1 (555) 000-0000",DiaChi=new string('a',256)};
            True(!Loi(dk,"SDT").Contains("The field") && Loi(dk,"SDT").Length>0);True(!Loi(dk,"DiaChi").Contains("The field"));
            var o=new MvcOptions();ThongBaoMvcTiengViet.Ap(o.ModelBindingMessageProvider);
            Eq("Giá trị '' không hợp lệ cho Số lượng.",o.ModelBindingMessageProvider.AttemptedValueIsInvalidAccessor("","Số lượng"));
            Eq("Vui lòng nhập giá trị.",o.ModelBindingMessageProvider.ValueMustNotBeNullAccessor("x"));
            True(!o.ModelBindingMessageProvider.ValueMustBeANumberAccessor("Giá").Contains("must"));
        });
    }

    private static void GiaoDienWebChecks()=>Test("H30 giao dien Web: 404 co layout, dang xuat xoa gio, voucher sai van nhap lai, ho so SDT chuan hoa/trung/tieng Viet",()=>Task.Run(GiaoDienWebAsync).GetAwaiter().GetResult());
    private static async Task GiaoDienWebAsync()
    {
        var kh=new KhachHangRepository();
        int a=kh.DangKy(new KhachHang{HoTen="GD A",Email="gd-a@example.invalid",SDT="0399000111"},"Abcdef@123");
        int b=kh.DangKy(new KhachHang{HoTen="GD B",Email="gd-b@example.invalid",SDT="0399000222"},"Abcdef@123");
        ResetOffers();int product=Product();
        var assembly=typeof(DatHangController).Assembly;
        var builder=WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName=assembly.GetName().Name,ContentRootPath=Path.Combine(root,"BadmintonShop.Web"),EnvironmentName="Development" });
        builder.Logging.ClearProviders();builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(o=>ThongBaoMvcTiengViet.Ap(o.ModelBindingMessageProvider)).AddApplicationPart(assembly);
        builder.Services.AddSingleton<DanhMucCongKhai>();builder.Services.AddSingleton<OtpService>();
        builder.Services.AddXacThucKhachHang();builder.Services.AddDistributedMemoryCache();builder.Services.AddSession();
        await using var app=builder.Build();
        app.UseStatusCodePagesWithReExecute("/Home/TrangLoi","?ma={0}");
        app.UseRouting();app.UseSession();app.UseAuthentication();app.UseAuthorization();
        app.MapGet("/__test/login",async (HttpContext http)=>await http.DangNhapKhachHangAsync(new KhachHangRepository().LayTheoMa(a)!));
        app.MapGet("/__test/cart",(HttpContext http)=> { http.Session.LuuGio([new DongGioLuu(product,2)]);http.Session.LuuVoucher(http.Request.Query["v"].FirstOrDefault());http.Session.SetInt32("TraCuu.SoLanSai",3);return "ready"; });
        app.MapGet("/__test/state",(HttpContext http)=>$"{http.Session.DemSoLuong()}|{http.Session.LayVoucher()}|{http.Session.GetInt32("TraCuu.SoLanSai")}");
        app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync();
        try
        {
            using var handler=new HttpClientHandler { CookieContainer=new CookieContainer(),AllowAutoRedirect=false };
            using var http=new HttpClient(handler) { BaseAddress=new Uri(app.Urls.Single()) };
            // WEB-02: 404 co layout + thong bao tieng Viet + van tra ma 404
            foreach(var url in new[]{"/khong-ton-tai-abc","/SanPham/ChiTiet/999999"})
            {
                var r=await http.GetAsync(url);var html=WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
                Eq(HttpStatusCode.NotFound,r.StatusCode);True(html.Contains("Không tìm thấy")&&html.Contains("<footer")&&html.Contains("Về trang chủ"));
            }
            True(File.ReadAllText(Path.Combine(root,"BadmintonShop.Web/Program.cs")).Contains("UseStatusCodePagesWithReExecute(\"/Home/TrangLoi\""));
            Eq(HttpStatusCode.NotFound,(await http.GetAsync("/Home/TrangLoi")).StatusCode);      // vao thang khong co ma -> 404 that
            // WEB-05: voucher sai thi o nhap van con, dien san ma vua nhap
            await http.GetAsync("/__test/cart?v=SAIMA123");
            var gio=await GetHtml(http,"/GioHang");
            gio=WebUtility.HtmlDecode(gio);True(Regex.IsMatch(gio,"name=\"maVoucher\"[^>]*value=\"SAIMA123\""));True(gio.Contains("alert-err"));
            // WEB-01 (mobile menu co Dang xuat) + LOG-07 (dang xuat xoa gio + voucher)
            await http.GetAsync("/__test/login");await http.GetAsync("/__test/cart?v=HTTP20");
            Eq("2|HTTP20|3",await http.GetStringAsync("/__test/state"));
            var trang=await GetHtml(http,"/SanPham");
            trang=WebUtility.HtmlDecode(trang);var mobile=trang[trang.IndexOf("id=\"menu-mobile\"",StringComparison.Ordinal)..];mobile=mobile[..mobile.IndexOf("</nav>",StringComparison.Ordinal)];
            True(mobile.Contains("/TaiKhoan/DangXuat")&&mobile.Contains("Đổi mật khẩu"));Eq(1,Regex.Matches(mobile,"Đơn hàng của tôi").Count);
            var dx=await http.PostAsync("/TaiKhoan/DangXuat",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Token(trang)}));
            Eq(HttpStatusCode.Redirect,dx.StatusCode);Eq("0||3",await http.GetStringAsync("/__test/state"));   // gio + voucher mat, bo dem khoa tra cuu OTP con
            // SE-04/LOG-05/LOG-11: ho so
            await http.GetAsync("/__test/login");
            async Task<string> LuuHoSo(string sdt,string diaChi="Dia chi",string tinh="Thành phố Hà Nội",string phuong="Phường Ba Đình")
            {
                var form=await GetHtml(http,"/TaiKhoan/HoSo");
                var r=await http.PostAsync("/TaiKhoan/HoSo",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Token(form),["HoTen"]="GD A",["SDT"]=sdt,["DiaChi"]=diaChi,["TinhThanh"]=tinh,["PhuongXa"]=phuong}));
                return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
            }
            string Sdt(int ma)=>Convert.ToString(DbHelper.ExecuteScalar("SELECT SDT FROM KhachHang WHERE MaKH=@m",new Microsoft.Data.SqlClient.SqlParameter("@m",ma)))??"";
            string? DiaChi(int ma)=>DbHelper.ExecuteScalar("SELECT DiaChi FROM KhachHang WHERE MaKH=@m",new Microsoft.Data.SqlClient.SqlParameter("@m",ma)) as string;
            // dia chi ho so: phai chon tinh/phuong tu danh sach, luu dang "chi tiet, phuong, tinh"; bo trong ca 3 o thi xoa dia chi
            var hd=await LuuHoSo("0399000111","12 Kim Mã");Eq("12 Kim Mã, Phường Ba Đình, Thành phố Hà Nội",DiaChi(a));
            True((await GetHtml(http,"/TaiKhoan/HoSo")).Contains("data-dia-chi"));
            hd=await LuuHoSo("0399000111","le thanh ton","","");True(hd.Contains("Vui lòng chọn Tỉnh/Thành phố"));Eq("12 Kim Mã, Phường Ba Đình, Thành phố Hà Nội",DiaChi(a));
            hd=await LuuHoSo("0399000111","le thanh ton",phuong:"");True(hd.Contains("Vui lòng chọn Phường/Xã"));
            hd=await LuuHoSo("0399000111","");True(hd.Contains("Vui lòng nhập số nhà, tên đường"));
            hd=await LuuHoSo("0399000111","","","");True(DiaChi(a)==null);
            var h=await LuuHoSo("+84 399-000-333");Eq("0399000333",Sdt(a));
            h=await LuuHoSo("123");True(h.Contains("Số điện thoại không hợp lệ"));Eq("0399000333",Sdt(a));
            DbHelper.ExecuteNonQuery("UPDATE KhachHang SET SDT=N'(0399) 000-222' WHERE MaKH=@m",new Microsoft.Data.SqlClient.SqlParameter("@m",b));   // SDT cu luu co ngoac
            h=await LuuHoSo("0399.000.222");True(h.Contains("đã được tài khoản khác"));Eq("0399000333",Sdt(a));Eq("(0399) 000-222",Sdt(b));
            h=await LuuHoSo("0399000333",new string('x',256));True(h.Contains("Địa chỉ tối đa 255")&&!h.Contains("The field"));
            h=await LuuHoSo("");Eq("",Sdt(a));
        }
        finally { await app.StopAsync(); }
    }
}
