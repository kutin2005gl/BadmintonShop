using System.Data;
using System.Net;
using System.Reflection;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Web.Controllers;
using BadmintonShop.Web.Infrastructure;
using BadmintonShop.Web.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Sua danh gia cua khach (1 khach 1 danh gia / SP): sua xong ve "Cho duyet", chi sua duoc danh gia cua chinh minh
internal static partial class Program
{
    // TV1: kiem tra khong can CSDL: action SuaDanhGia co Authorize + antiforgery, view co nut "Sua danh gia", repository khoa theo MaKH
    private static void DanhGiaUnit()
    {
        Test("U60 SuaDanhGia: POST + Authorize + ValidateAntiForgeryToken",()=>
        {
            var m=typeof(SanPhamController).GetMethod("SuaDanhGia")!;
            True(m.GetCustomAttribute<HttpPostAttribute>()!=null);
            True(m.GetCustomAttribute<AuthorizeAttribute>()!=null);
            True(m.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>()!=null);
        });
        Test("U61 view ChiTiet co 'Sửa đánh giá' + form SuaDanhGia; repository sua theo MaKH+MaSP va ve Chờ duyệt",()=>
        {
            var view=File.ReadAllText(Path.Combine(root,"BadmintonShop.Web","Views","SanPham","ChiTiet.cshtml"));
            True(view.Contains("Sửa đánh giá")&&view.Contains("SuaDanhGia")&&view.Contains("DanhGiaCuaToi"));
            var repo=File.ReadAllText(Path.Combine(root,"BadmintonShop.Core","DataAccess","DanhGiaRepository.cs"));
            True(repo.Contains("WHERE MaKH = @maKH AND MaSP = @maSP")&&repo.Contains("TrangThai = N'Chờ duyệt'"));
        });
        Test("U62 SuaDanhGia tu choi so sao/noi dung khong hop le truoc khi cham CSDL",()=>
        {
            var r=new DanhGiaRepository();
            Reject(()=>r.SuaDanhGia(1,1,0,"x"));Reject(()=>r.SuaDanhGia(1,1,6,"x"));Reject(()=>r.SuaDanhGia(1,1,3,new string('a',1001)));Reject(()=>r.SuaDanhGia(0,1,3,"x"));
        });
    }

    // TV1: integration (CSDL test rieng): host Kestrel that, khach sua danh gia cua minh / nguoi khac / thieu antiforgery / chua dang nhap
    private static void DanhGiaChecks()
    {
        Task.Run(DanhGiaAsync).GetAwaiter().GetResult();
    }

    private static async Task DanhGiaAsync()
    {
        int product=Product();
        // TV1: tao khach moi (email ngau nhien) va tra ve MaKH
        int NewCustomer(string name)=>Convert.ToInt32(DbHelper.ExecuteScalar("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(@n,@e,'test');SELECT CAST(SCOPE_IDENTITY() AS int)",new SqlParameter("@n",name),new SqlParameter("@e",Guid.NewGuid().ToString("N")+"@example.invalid")));
        // TV1: chen san danh gia da duyet cho khach
        void Seed(int kh,int sao,string text)=>DbHelper.ExecuteNonQuery("INSERT DanhGiaSanPham(MaSP,MaKH,SoSao,NoiDung,TrangThai) VALUES(@p,@k,@s,@t,N'Đã duyệt')",new SqlParameter("@p",product),new SqlParameter("@k",kh),new SqlParameter("@s",sao),new SqlParameter("@t",text));
        // TV1: doc (so sao, noi dung, trang thai) cua danh gia khach cho SP, null neu khong co
        string? Row(int kh)=>DbHelper.ExecuteQuery("SELECT CONCAT(SoSao,'|',NoiDung,'|',TrangThai) AS v FROM DanhGiaSanPham WHERE MaSP=@p AND MaKH=@k",new SqlParameter("@p",product),new SqlParameter("@k",kh)).AsEnumerable().Select(r=>r.Field<string>("v")).SingleOrDefault();
        int owner=NewCustomer("DG owner"),other=NewCustomer("DG other"),fresh=NewCustomer("DG fresh");
        Seed(owner,5,"noi dung cu");Seed(other,4,"danh gia cua nguoi khac");

        var assembly=typeof(DatHangController).Assembly;
        var builder=WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName=assembly.GetName().Name,ContentRootPath=Path.Combine(root,"BadmintonShop.Web"),EnvironmentName="Development" });
        builder.Logging.ClearProviders();builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews().AddApplicationPart(assembly);
        builder.Services.AddSingleton<DanhMucCongKhai>();builder.Services.AddSingleton<OtpService>();
        builder.Services.AddXacThucKhachHang();builder.Services.AddDistributedMemoryCache();builder.Services.AddSession();
        await using var app=builder.Build();app.UseRouting();app.UseSession();app.UseAuthentication();app.UseAuthorization();
        app.MapGet("/__test/login/{ma:int}",async (HttpContext http,int ma)=>await http.DangNhapKhachHangAsync(new KhachHangRepository().LayTheoMa(ma)!));
        app.MapGet("/__test/token",(HttpContext http,IAntiforgery csrf)=>csrf.GetAndStoreTokens(http).RequestToken!);
        app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync();
        try
        {
            var origin=new Uri(app.Urls.Single());
            // TV1: tao client co cookie rieng, dang nhap bang khach ma (ma=0: khach an danh)
            async Task<HttpClient> Login(int ma)
            {
                var h=new HttpClientHandler { CookieContainer=new CookieContainer(),AllowAutoRedirect=false };
                var c=new HttpClient(h,true) { BaseAddress=origin };
                if(ma>0)await c.GetAsync($"/__test/login/{ma}");
                return c;
            }
            // TV1: POST /SanPham/SuaDanhGia voi cac truong tuy chon (token rong = thieu antiforgery)
            async Task<HttpResponseMessage> Sua(HttpClient c,string token,int sao,string text,int? maKhGia=null)
            {
                var f=new Dictionary<string,string> { ["__RequestVerificationToken"]=token,["MaSP"]=product.ToString(),["SoSao"]=sao.ToString(),["NoiDung"]=text };
                if(maKhGia!=null)f["MaKH"]=maKhGia.Value.ToString();
                return await c.PostAsync("/SanPham/SuaDanhGia",new FormUrlEncodedContent(f));
            }

            using var ownerClient=await Login(owner);
            string page=await GetHtml(ownerClient,$"/SanPham/ChiTiet/{product}");
            string decoded=GiaiMaHtml(page);

            Test("R60 view hien 'Sửa đánh giá' + noi dung cu khi da danh gia; khach chua danh gia van thay 'Gửi đánh giá'",()=>
            {
                True(decoded.Contains("Sửa đánh giá")&&decoded.Contains("noi dung cu")&&decoded.Contains("/SanPham/SuaDanhGia"));
                using var c=Login(fresh).GetAwaiter().GetResult();
                var h=GiaiMaHtml(GetHtml(c,$"/SanPham/ChiTiet/{product}").GetAwaiter().GetResult());
                True(h.Contains("Gửi đánh giá")&&!h.Contains("Sửa đánh giá"));
            });

            Test("R61 sua danh gia cua minh -> noi dung moi + Chờ duyệt + thong bao",()=>
            {
                var res=Sua(ownerClient,Token(page),3,"  noi dung moi  ").GetAwaiter().GetResult();
                Eq(HttpStatusCode.Redirect,res.StatusCode);
                True(res.Headers.Location!.ToString().EndsWith($"/SanPham/ChiTiet/{product}#danh-gia"));
                Eq("3|noi dung moi|Chờ duyệt",Row(owner));
                Eq(1,Dem("SELECT COUNT(*) FROM DanhGiaSanPham WHERE MaSP=@p AND MaKH=@k",new SqlParameter("@p",product),new SqlParameter("@k",owner)));
                var after=GiaiMaHtml(GetHtml(ownerClient,$"/SanPham/ChiTiet/{product}").GetAwaiter().GetResult());
                True(after.Contains("Đánh giá đã cập nhật và đang chờ duyệt"));
            });

            Test("R62 khong sua duoc danh gia nguoi khac (MaKH gia trong form bi bo qua); khach chua danh gia khong tao moi",()=>
            {
                string before=Row(owner)!;
                using var o=Login(other).GetAwaiter().GetResult();
                string tok=Token(GetHtml(o,$"/SanPham/ChiTiet/{product}").GetAwaiter().GetResult());
                Sua(o,tok,1,"hack",owner).GetAwaiter().GetResult();
                Eq(before,Row(owner)!);
                Eq("1|hack|Chờ duyệt",Row(other));   // chi dong cua chinh khach dang dang nhap bi doi
                using var f=Login(fresh).GetAwaiter().GetResult();
                string tok2=Token(GetHtml(f,$"/SanPham/ChiTiet/{product}").GetAwaiter().GetResult());
                Sua(f,tok2,2,"khong co de sua").GetAwaiter().GetResult();
                True(Row(fresh)==null);
                Eq(before,Row(owner)!);
            });

            Test("R63 thieu antiforgery -> 400, du lieu khong doi",()=>
            {
                string before=Row(owner)!;
                Eq(HttpStatusCode.BadRequest,Sua(ownerClient,"",2,"khong token").GetAwaiter().GetResult().StatusCode);
                Eq(before,Row(owner)!);
            });

            Test("R64 chua dang nhap -> bi chan (chuyen huong dang nhap), du lieu khong doi; so sao ngoai 1-5 bi tu choi",()=>
            {
                string before=Row(owner)!;
                using var anon=Login(0).GetAwaiter().GetResult();
                string tok=anon.GetStringAsync("/__test/token").GetAwaiter().GetResult();
                var res=Sua(anon,tok,1,"an danh").GetAwaiter().GetResult();
                True(res.StatusCode==HttpStatusCode.Redirect&&res.Headers.Location!.ToString().Contains("DangNhap",StringComparison.OrdinalIgnoreCase));
                Eq(before,Row(owner)!);
                Sua(ownerClient,Token(page),9,"sao sai").GetAwaiter().GetResult();
                Eq(before,Row(owner)!);
            });
        }
        finally { await app.StopAsync(); }
    }

    // TV1: giai ma HTML entity de so khop chuoi tieng Viet trong trang
    private static string GiaiMaHtml(string html)=>WebUtility.HtmlDecode(html);
}
