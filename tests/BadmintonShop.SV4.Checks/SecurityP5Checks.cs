using System.Data;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using BadmintonShop.Web.Controllers;
using BadmintonShop.Web.Infrastructure;
using BadmintonShop.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Hoi quy dot P5 "bao mat dang nhap": SEC-01 (khoa sau 5 lan sai + gioi han IP), SEC-02 (header + cookie Secure), SEC-03 (khong lo email ton tai),
// SEC-06 (cookie cu bi tu choi sau doi mat khau), CDX-03 (Desktop doi chieu lai tai khoan), CDX-15 (khong lo loi CSDL).
internal static partial class Program
{
    private const string MatKhauMau = "Abcdef@123";

    // TV1: dung mot may chu Kestrel nho dung CHINH cac ham cau hinh that (AddXacThucKhachHang, AddGioiHanXacThuc, UseHeaderBaoMat) va controller that
    private static async Task<WebApplication> KhoiDongMayChuBaoMat(bool cookieChiHttps = false, int soLuot = 1000)
    {
        var assembly = typeof(TaiKhoanController).Assembly;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = assembly.GetName().Name, ContentRootPath = Path.Combine(root, "BadmintonShop.Web"), EnvironmentName = "Development" });
        builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews().AddApplicationPart(assembly);
        builder.Services.AddSingleton<DanhMucCongKhai>(); builder.Services.AddSingleton<OtpService>();
        builder.Services.AddXacThucKhachHang(cookieChiHttps); builder.Services.AddGioiHanXacThuc(soLuot);
        builder.Services.AddDistributedMemoryCache(); builder.Services.AddSession();
        var app = builder.Build();
        app.UseHeaderBaoMat(true);
        // giong Program.cs ngoai Development: trinh xu ly ngoai le chay SAU header bao mat va Response.Clear() truoc khi ghi trang loi
        app.UseExceptionHandler(o => o.Run(async ctx => { ctx.Response.StatusCode = 500; await ctx.Response.WriteAsync("loi chung"); }));
        app.UseRouting(); app.UseRateLimiter(); app.UseSession(); app.UseAuthentication(); app.UseAuthorization();
        app.MapGet("/__test/login-gia", async (HttpContext http) => await http.DangNhapKhachHangAsync(new KhachHang { MaKH = 1, HoTen = "Khach", Email = "k@example.invalid", DauBaoMat = Guid.NewGuid() }));   // khong dung CSDL: chi de xem cookie
        // cookie "gia" cho khach co that nhung SAI dau bao mat / THIEU dau bao mat (giong cookie phat hanh truoc ban va nay)
        app.MapGet("/__test/login-sai-dau", async (HttpContext http) => { var k = new KhachHangRepository().LayTheoMa(int.Parse(http.Request.Query["ma"]!))!; k.DauBaoMat = Guid.NewGuid(); await http.DangNhapKhachHangAsync(k); });
        app.MapGet("/__test/login-khong-dau", async (HttpContext http) =>
        {
            var k = new KhachHangRepository().LayTheoMa(int.Parse(http.Request.Query["ma"]!))!;
            var claims = new[] { new System.Security.Claims.Claim(XacThucKhachHang.ClaimMaKH, k.MaKH.ToString()), new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, k.HoTen) };
            await http.SignInAsync(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme, new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(claims, "Cookies")));
        });
        app.MapGet("/__test/boom", (HttpContext _) => { throw new InvalidOperationException("loi gia lap"); });
        app.MapGet("/__test/ok", () => "ok");
        app.MapPost("/__test/post", () => "ok").RequireRateLimiting(BaoMatWeb.ChinhSachXacThuc);
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync(); return app;
    }

    // TV1: HttpClient co cookie rieng, khong tu theo redirect (de kiem 302 sang trang dang nhap)
    private static HttpClient KhachHttp(Uri goc, out HttpClientHandler handler)
    {
        handler = new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false };
        return new HttpClient(handler) { BaseAddress = goc };
    }

    // TV1: khach moi (email duy nhat) cho cac kiem tra dang nhap; tra ve MaKH
    private static int KhachBaoMat(out string email)
    {
        email = "s5-" + Guid.NewGuid().ToString("N")[..10] + "@example.invalid";
        return new KhachHangRepository().DangKy(new KhachHang { HoTen = "S5 khach", Email = email }, MatKhauMau);
    }

    // TV1: tai khoan nhan vien moi (ten duy nhat) voi vai tro cho truoc; tra ve MaTK
    private static int TaiKhoanBaoMat(string vaiTro, out string ten)
    {
        ten = "s5" + Guid.NewGuid().ToString("N")[..8];
        int maNv = ScalarInt("INSERT NhanVien(HoTen,ChucVu) VALUES(N'S5 nhan vien',N'Nhân viên bán hàng');SELECT CAST(SCOPE_IDENTITY() AS int)");
        return new TaiKhoanRepository().Them(new TaiKhoan { TenDangNhap = ten, VaiTro = vaiTro, MaNV = maNv, TrangThai = true }, MatKhauMau);
    }

    // TV1: dua dong ho khoa dang nhap ve gio gia lap trong luc chay a, luon khoi phuc dong ho that
    private static void VoiGio(DateTime gio, Action a)
    {
        var cu = ChinhSachKhoaDangNhap.BayGioUtc;
        ChinhSachKhoaDangNhap.BayGioUtc = () => gio;
        try { a(); } finally { ChinhSachKhoaDangNhap.BayGioUtc = cu; }
    }

    // TV1: cac kiem tra dot P5 KHONG can CSDL (header, cookie, gioi han toc do, thong bao, noi day cau hinh)
    private static void SecurityP5Unit()
    {
        Test("U50 SEC-02 header nosniff / Referrer-Policy / CSP co mat tren moi phan hoi, ke ca 404", () => Task.Run(async () =>
        {
            await using var app = await KhoiDongMayChuBaoMat();
            using var http = KhachHttp(new Uri(app.Urls.Single()), out _);
            foreach (var url in new[] { "/__test/ok", "/khong-co-trang-nay" })
            {
                var r = await http.GetAsync(url);
                Eq("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
                Eq("strict-origin-when-cross-origin", r.Headers.GetValues("Referrer-Policy").Single());
                var csp = r.Headers.GetValues("Content-Security-Policy").Single();
                foreach (var phan in new[] { "default-src 'self'", "object-src 'none'", "base-uri 'self'", "form-action 'self'", "frame-ancestors 'self'",
                                             "https://fonts.googleapis.com", "https://fonts.gstatic.com", "https://images.unsplash.com" })
                    True(csp.Contains(phan));
                True(!csp.Contains("default-src *") && !csp.Contains(" * "));
            }
        }).GetAwaiter().GetResult());

        Test("U56 SEC-02 phan hoi 500 qua UseExceptionHandler (Response.Clear) van co du header bao mat", () => Task.Run(async () =>
        {
            await using var app = await KhoiDongMayChuBaoMat();
            using var http = KhachHttp(new Uri(app.Urls.Single()), out _);
            var r = await http.GetAsync("/__test/boom");
            Eq(HttpStatusCode.InternalServerError, r.StatusCode);
            Eq("loi chung", await r.Content.ReadAsStringAsync());
            Eq("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
            Eq("strict-origin-when-cross-origin", r.Headers.GetValues("Referrer-Policy").Single());
            True(r.Headers.GetValues("Content-Security-Policy").Single().Contains("object-src 'none'"));
        }).GetAwaiter().GetResult());

        Test("U57 CDX-03 / CDX-15 Desktop: moi form ghi di qua QuyenForm.DuQuyen, khong hien ex.Message SQL tho (quet ma nguon)", () =>
        {
            string Doc(string f) => File.ReadAllText(Path.Combine(root, "BadmintonShop.Desktop", f));
            var dg = Doc("FrmQuanLyDanhGia.cs");
            True(dg.Contains("QuyenForm.DuQuyen(ChucNang.ThongKeBinhLuan)") && dg.Contains("QuyenForm.KiemTraKhiMo(this, ChucNang.ThongKeBinhLuan)"));
            // DuQuyen phai nam TRUOC lan goi repository ghi trong XuLy
            True(dg.IndexOf("QuyenForm.DuQuyen(", StringComparison.Ordinal) < dg.IndexOf("_repository.CapNhatTrangThai(", StringComparison.Ordinal));
            foreach (var f in new[] { "FrmQuanLyDanhGia.cs", "FrmSaoLuu.cs" }) True(!Doc(f).Contains("ex.Message"));
            True(Doc("FrmSaoLuu.cs").Contains("LoiCsdl.ThongBao(ex)"));
            // moi form Desktop goi truc tiep repository ghi (Them/Luu/Xoa/CapNhat/DoiVaiTro/DoiTrangThai/DatMatKhau/SaoLuu/PhucHoi) deu phai co QuyenForm trong file
            var ghi = new Regex(@"\.(Them|Luu|Xoa|CapNhatTrangThai|DoiVaiTro|DoiTrangThai|DatTrangThai|DatMatKhau|SaoLuu|PhucHoi|ChuyenTrangThai|ThanhToanPOS|ThemMoi)\(");
            var thieu = Directory.GetFiles(Path.Combine(root, "BadmintonShop.Desktop"), "Frm*.cs")
                .Where(f => !Path.GetFileName(f).Contains("Designer") && !Path.GetFileName(f).StartsWith("FrmDangNhap") && !Path.GetFileName(f).StartsWith("FrmDoiMatKhau"))
                .Where(f => { var t = File.ReadAllText(f); return ghi.IsMatch(t) && !t.Contains("QuyenForm."); }).Select(Path.GetFileName).ToList();
            if (thieu.Count > 0) throw new Exception("Form ghi chua qua QuyenForm: " + string.Join(", ", thieu));
        });

        Test("U51 SEC-01 gioi han IP: vuot quota POST xac thuc -> 429, Retry-After, thong bao tieng Viet, van co header bao mat", () => Task.Run(async () =>
        {
            await using var app = await KhoiDongMayChuBaoMat(soLuot: 3);
            using var http = KhachHttp(new Uri(app.Urls.Single()), out _);
            for (int i = 0; i < 3; i++) Eq(HttpStatusCode.OK, (await http.PostAsync("/__test/post", null)).StatusCode);
            var bi = await http.PostAsync("/__test/post", null);
            Eq(HttpStatusCode.TooManyRequests, bi.StatusCode);
            True(bi.Headers.Contains("Retry-After"));
            True(bi.Headers.Contains("X-Content-Type-Options"));
            var html = await bi.Content.ReadAsStringAsync();
            True(html.Contains("Bạn thao tác quá nhanh") && html.Contains("Vui lòng thử lại sau"));
            Eq(HttpStatusCode.OK, (await http.GetAsync("/__test/ok")).StatusCode);   // chi POST xac thuc bi gioi han
        }).GetAwaiter().GetResult());

        Test("U52 SEC-01 moi POST dang nhap / dang ky / OTP / quen / doi mat khau deu gan [EnableRateLimiting]", () =>
        {
            var ten = new[] { "DangNhap", "DangKy", "QuenMatKhau", "XacThucOtp", "DatLaiMatKhau", "DoiMatKhau" };
            foreach (var t in ten)
            {
                var posts = typeof(TaiKhoanController).GetMethods().Where(m => m.Name == t && m.GetCustomAttribute<HttpPostAttribute>() != null).ToList();
                Eq(1, posts.Count);
                Eq(BaoMatWeb.ChinhSachXacThuc, posts[0].GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
            }
        });

        Test("U53 SEC-01 thong bao khoa ghi dung so phut con lai (lam tron len, toi thieu 1)", () => VoiGio(new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc), () =>
        {
            var bg = ChinhSachKhoaDangNhap.BayGioUtc();
            Eq("Bạn đã nhập sai 5 lần liên tiếp nên tài khoản bị tạm khóa. Vui lòng thử lại sau 15 phút.",
                ChinhSachKhoaDangNhap.ThongBaoKhoa(null));
            True(ChinhSachKhoaDangNhap.ThongBaoKhoa(bg.AddMinutes(14).AddSeconds(30)).Contains("15 phút"));
            True(ChinhSachKhoaDangNhap.ThongBaoKhoa(bg.AddSeconds(5)).Contains("1 phút"));
            True(ChinhSachKhoaDangNhap.ThongBaoKhoa(bg.AddMinutes(7)).Contains("7 phút"));
            Eq(5, ChinhSachKhoaDangNhap.SoLanSaiToiDa); Eq(TimeSpan.FromMinutes(15), ChinhSachKhoaDangNhap.ThoiGianKhoa);
        }));

        Test("U54 SEC-02 cookie dang nhap: Secure khi cookieChiHttps, luon HttpOnly + SameSite=Lax", () => Task.Run(async () =>
        {
            foreach (var chiHttps in new[] { true, false })
            {
                await using var app = await KhoiDongMayChuBaoMat(cookieChiHttps: chiHttps);
                using var http = KhachHttp(new Uri(app.Urls.Single()), out _);
                var r = await http.GetAsync("/__test/login-gia");
                var cookie = r.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("BadmintonShop.Auth=", StringComparison.Ordinal)).ToLowerInvariant();
                True(cookie.Contains("httponly") && cookie.Contains("samesite=lax"));
                Eq(chiHttps, cookie.Contains("; secure"));
            }
        }).GetAwaiter().GetResult());

        Test("U55 Program.cs Web noi day du: header bao mat, rate limiter, cookie Secure ngoai Development, nhat ky loi CSDL", () =>
        {
            var p = File.ReadAllText(Path.Combine(root, "BadmintonShop.Web", "Program.cs"));
            foreach (var s in new[] { "AddXacThucKhachHang(cookieChiHttps)", "AddGioiHanXacThuc()", "app.UseRateLimiter()", "app.UseHeaderBaoMat(", "LoiCsdl.GhiNhatKy", "CookieSecurePolicy.Always" })
                True(p.Contains(s));
            True(p.IndexOf("UseHeaderBaoMat", StringComparison.Ordinal) < p.IndexOf("UseStaticFiles", StringComparison.Ordinal));   // header dat truoc file tinh
            True(p.IndexOf("UseRouting", StringComparison.Ordinal) < p.IndexOf("UseRateLimiter", StringComparison.Ordinal));
        });
    }

    // TV1: cac kiem tra dot P5 tren CSDL test (da chay migration 17)
    private static void SecurityP5Checks()
    {
        if (!new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog.StartsWith("BadmintonShop_SV4_Test_", StringComparison.Ordinal)) throw new InvalidOperationException("Test database required.");
        var kh = new KhachHangRepository(); var tk = new TaiKhoanRepository();
        var t0 = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        Test("S49 SEC-01/06 migration 17 idempotent: du 5 cot moi, chay lai lan 3 khong loi va khong lam mat du lieu khoa", () =>
        {
            int ma = KhachBaoMat(out var email);
            for (int i = 0; i < 3; i++) kh.DangNhap(email, "Sai@x", out _);
            var dau = kh.LayTheoMa(ma)!.DauBaoMat;
            var db = new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog;
            Batches(File.ReadAllText(Path.Combine(root, "database", "17_KhoaDangNhap.sql")).Replace("USE BadmintonShop;", $"USE [{db}];", StringComparison.Ordinal));
            Eq(5, Dem("SELECT COUNT(*) FROM sys.columns WHERE (object_id=OBJECT_ID('dbo.KhachHang') AND name IN ('SoLanSaiLienTiep','KhoaDen','DauBaoMat')) OR (object_id=OBJECT_ID('dbo.TaiKhoan') AND name IN ('SoLanSaiLienTiep','KhoaDen'))"));
            var sau = kh.LayTheoMa(ma)!; Eq(3, sau.SoLanSaiLienTiep); Eq(dau, sau.DauBaoMat);
            Eq(1, Dem("SELECT COUNT(*) FROM sys.check_constraints WHERE name='CK_KhachHang_SoLanSai'"));
            Reject(() => DbHelper.ExecuteNonQuery("UPDATE KhachHang SET SoLanSaiLienTiep=-1 WHERE MaKH=@m", new SqlParameter("@m", ma)));
        });

        Test("S50 SEC-01 Web: sai 5 lan -> khoa 15 phut; sai lan 6 va mat khau DUNG luc khoa van bi tu choi; het 15 phut moi vao duoc", () =>
        {
            int ma = KhachBaoMat(out var email);
            VoiGio(t0, () =>
            {
                for (int i = 1; i <= 4; i++) Eq(KetQuaDangNhap.SaiThongTin, kh.DangNhap(email, "Sai@" + i, out _, out _));
                var ketQua5 = kh.DangNhap(email, "Sai@5", out _, out var khoaDen);
                Eq(KetQuaDangNhap.TamKhoa, ketQua5); Eq(t0.AddMinutes(15), khoaDen!.Value);
                Eq(KetQuaDangNhap.TamKhoa, kh.DangNhap(email, "Sai@6", out _, out _));
                Eq(KetQuaDangNhap.TamKhoa, kh.DangNhap(email, MatKhauMau, out var khDung, out var den2));   // dung mat khau nhung dang khoa
                True(khDung == null && den2 != null);
            });
            VoiGio(t0.AddMinutes(14), () => Eq(KetQuaDangNhap.TamKhoa, kh.DangNhap(email, MatKhauMau, out _, out _)));
            VoiGio(t0.AddMinutes(16), () =>
            {
                Eq(KetQuaDangNhap.ThanhCong, kh.DangNhap(email, MatKhauMau, out var vao, out var den3));
                Eq(ma, vao!.MaKH); True(den3 == null);
            });
            var sau = kh.LayTheoMa(ma)!; Eq(0, sau.SoLanSaiLienTiep); True(sau.KhoaDen == null);   // dang nhap dung xoa dau vet khoa
        });

        Test("S51 SEC-01 dang nhap dung dat lai bo dem; het khoa roi sai tiep thi dem lai tu dau; email la thi khong khoa gi", () =>
        {
            KhachBaoMat(out var email);
            VoiGio(t0, () =>
            {
                for (int i = 0; i < 4; i++) Eq(KetQuaDangNhap.SaiThongTin, kh.DangNhap(email, "Sai@x", out _));
                Eq(KetQuaDangNhap.ThanhCong, kh.DangNhap(email, MatKhauMau, out _));
                for (int i = 0; i < 4; i++) Eq(KetQuaDangNhap.SaiThongTin, kh.DangNhap(email, "Sai@x", out _));   // 4 + (reset) + 4 = chua du 5 lien tiep
                Eq(KetQuaDangNhap.TamKhoa, kh.DangNhap(email, "Sai@x", out _));
            });
            VoiGio(t0.AddMinutes(20), () =>
            {
                Eq(KetQuaDangNhap.SaiThongTin, kh.DangNhap(email, "Sai@y", out _));   // moi het khoa: dem lai tu 1, khong khoa ngay
                for (int i = 0; i < 3; i++) Eq(KetQuaDangNhap.SaiThongTin, kh.DangNhap(email, "Sai@y", out _));
                Eq(KetQuaDangNhap.TamKhoa, kh.DangNhap(email, "Sai@y", out _));
                for (int i = 0; i < 8; i++) Eq(KetQuaDangNhap.SaiThongTin, kh.DangNhap("khong-co-" + i + "@example.invalid", "Sai@y", out _));   // email khong ton tai: khong co gi de khoa
            });
        });

        Test("S52 SEC-01 quan tri mo khoa / dat lai mat khau xoa khoa tam; khach bi khoa vinh vien van la BiKhoa", () =>
        {
            int ma = KhachBaoMat(out var email);
            VoiGio(t0, () =>
            {
                for (int i = 0; i < 5; i++) kh.DangNhap(email, "Sai@x", out _);
                Eq(KetQuaDangNhap.TamKhoa, kh.DangNhap(email, MatKhauMau, out _));
                True(kh.DatTrangThai(ma, true));
                Eq(KetQuaDangNhap.ThanhCong, kh.DangNhap(email, MatKhauMau, out _));
                for (int i = 0; i < 5; i++) kh.DangNhap(email, "Sai@x", out _);
                True(kh.DatMatKhau(ma, "Moi@12345"));
                Eq(KetQuaDangNhap.ThanhCong, kh.DangNhap(email, "Moi@12345", out _));
                kh.DatTrangThai(ma, false);
                Eq(KetQuaDangNhap.BiKhoa, kh.DangNhap(email, "Moi@12345", out _));
                Eq(KetQuaDangNhap.SaiThongTin, kh.DangNhap(email, "Sai@x", out _));
            });
        });

        Test("S53 SEC-01 Desktop: sai 5 lan -> TamKhoa, mat khau dung luc khoa khong mo phien, het 15 phut moi dang nhap duoc", () =>
        {
            var cu = (PhienDangNhap.MaTK, PhienDangNhap.MaNV, PhienDangNhap.TenDangNhap, PhienDangNhap.HoTen, PhienDangNhap.VaiTro);
            try
            {
                int ma = TaiKhoanBaoMat(VaiTro.NhanVien, out var ten);
                PhienDangNhap.DangXuat();
                VoiGio(t0, () =>
                {
                    for (int i = 0; i < 4; i++) Eq(KetQuaDangNhap.SaiThongTin, tk.DangNhap(ten, "Sai@x", out _));
                    Eq(KetQuaDangNhap.TamKhoa, tk.DangNhap(ten, "Sai@x", out var den)); Eq(t0.AddMinutes(15), den!.Value);
                    Eq(KetQuaDangNhap.TamKhoa, tk.DangNhap(ten, MatKhauMau, out _));
                    True(!PhienDangNhap.DaDangNhap);   // dang khoa: khong mo phien
                });
                VoiGio(t0.AddMinutes(16), () => Eq(KetQuaDangNhap.ThanhCong, tk.DangNhap(ten, MatKhauMau, out _)));
                True(PhienDangNhap.DaDangNhap && PhienDangNhap.MaTK == ma);
                VoiGio(t0.AddMinutes(16), () =>
                {
                    PhienDangNhap.DangXuat();
                    Eq(KetQuaDangNhap.SaiThongTin, tk.DangNhap(ten, "Sai@x", out _));   // dem da ve 0 sau dang nhap dung
                });
                VoiAdminTest(() => True(tk.DatMatKhau(ma, "Moi@12345")));   // SEC-04: dat mat khau la thao tac cua Admin
                var r = DbHelper.ExecuteQuery("SELECT SoLanSaiLienTiep, KhoaDen FROM TaiKhoan WHERE MaTK=@m", new SqlParameter("@m", ma)).Rows[0];
                Eq(0, r.Field<int>("SoLanSaiLienTiep")); True(r["KhoaDen"] == DBNull.Value);
            }
            finally { PhienDangNhap.BatDau(cu.MaTK, cu.MaNV, cu.TenDangNhap, cu.HoTen, cu.VaiTro); }
        });

        Test("S54 CDX-03 Desktop: tai khoan bi khoa luc dang mo app -> phien bi xoa; doi vai tro co hieu luc ngay; phien thu nghiem khong bi dong vao CSDL", () =>
        {
            var cu = (PhienDangNhap.MaTK, PhienDangNhap.MaNV, PhienDangNhap.TenDangNhap, PhienDangNhap.HoTen, PhienDangNhap.VaiTro);
            try
            {
                int ma = TaiKhoanBaoMat(VaiTro.QuanLy, out var ten);
                Eq(KetQuaDangNhap.ThanhCong, tk.DangNhap(ten, MatKhauMau));
                True(PhienDangNhap.CoTheXacThucLai && PhienDangNhap.XacThucLai()); True(PhienDangNhap.CoQuyen(ChucNang.SanPhamDanhMucKhuyenMai));
                VoiAdminTest(() => tk.DoiVaiTro(ma, VaiTro.Kho));   // admin ha quyen luc nhan vien dang mo app
                True(PhienDangNhap.XacThucLai()); Eq(VaiTro.Kho, PhienDangNhap.VaiTro);
                True(!PhienDangNhap.CoQuyen(ChucNang.SanPhamDanhMucKhuyenMai)); True(PhienDangNhap.CoQuyen(ChucNang.NhaCungCapPhieuNhap));
                VoiAdminTest(() => tk.DoiTrangThai(ma, false));     // admin khoa tai khoan
                True(!PhienDangNhap.XacThucLai()); True(!PhienDangNhap.DaDangNhap); True(!PhienDangNhap.CoQuyen(ChucNang.NhaCungCapPhieuNhap));
                PhienDangNhap.BatDau(1, nv, "sv4-test", "SV4 TEST", VaiTro.Admin);   // phien gia (khong gan tai khoan that) giu hanh vi cu
                True(!PhienDangNhap.CoTheXacThucLai && PhienDangNhap.XacThucLai() && PhienDangNhap.DaDangNhap);
            }
            finally { PhienDangNhap.BatDau(cu.MaTK, cu.MaNV, cu.TenDangNhap, cu.HoTen, cu.VaiTro); }
        });

        Test("S55 CDX-15 loi CSDL khong anh xa: nguoi dung chi thay thong bao chung + ma loi, chi tiet di vao nhat ky; loi da anh xa giu nguyen", () =>
        {
            var cuHook = LoiCsdl.GhiNhatKy; string? nhatKy = null;
            LoiCsdl.GhiNhatKy = (ex, ma) => nhatKy = ma + "|" + ex.Message;
            try
            {
                SqlException? loi = null;
                try { DbHelper.ExecuteScalar("RAISERROR(N'bang_bi_mat.cot_bi_mat khong ton tai', 16, 1)"); } catch (SqlException ex) { loi = ex; }
                True(loi != null);
                var thongBao = LoiCsdl.ThongBao(loi!);
                True(!thongBao.Contains("bang_bi_mat") && !thongBao.Contains("cot_bi_mat"));
                var m = Regex.Match(thongBao, @"mã lỗi ([0-9A-F]{8})"); True(m.Success);
                True(nhatKy != null && nhatKy.StartsWith(m.Groups[1].Value + "|") && nhatKy.Contains("bang_bi_mat"));
                KhachBaoMat(out var emailDa);   // loi da anh xa (trung khoa 2627) van giu thong bao cu, khong sinh ma loi
                SqlException? trung = null;
                try { DbHelper.ExecuteNonQuery("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(N'trung',@e,'x')", new SqlParameter("@e", emailDa)); } catch (SqlException ex) { trung = ex; }
                True(trung != null && LoiCsdl.ThongBao(trung!).Contains("bị trùng") && !LoiCsdl.ThongBao(trung!).Contains("mã lỗi"));
            }
            finally { LoiCsdl.GhiNhatKy = cuHook; }
        });

        Test("S55B THROW 50001 (cau bao nghiep vu) hien nguyen van, khong sinh ma loi; RAISERROR thuong (50000) van an chi tiet", () =>
        {
            var cuHook = LoiCsdl.GhiNhatKy; var soLanGhi = 0;
            LoiCsdl.GhiNhatKy = (_, _) => soLanGhi++;
            try
            {
                SqlException? nghiepVu = null;
                try { DbHelper.ExecuteNonQuery("THROW 50001, N'Danh mục đang có sản phẩm. Hãy chuyển sản phẩm sang danh mục khác trước.', 1;"); } catch (SqlException ex) { nghiepVu = ex; }
                True(nghiepVu != null && LoiCsdl.ThongBao(nghiepVu!) == "Danh mục đang có sản phẩm. Hãy chuyển sản phẩm sang danh mục khác trước.");
                True(soLanGhi == 0);
                SqlException? thuong = null;
                try { DbHelper.ExecuteNonQuery("RAISERROR(N'bang_bi_mat loi', 16, 1)"); } catch (SqlException ex) { thuong = ex; }
                True(thuong != null && !LoiCsdl.ThongBao(thuong!).Contains("bang_bi_mat") && LoiCsdl.ThongBao(thuong!).Contains("mã lỗi"));
            }
            finally { LoiCsdl.GhiNhatKy = cuHook; }
        });

        Test("S60SEC-01 dua nhau: 12 request sai + 1 dung dong thoi -> tai khoan van bi khoa, KhoaDen khong bi xoa; mat khau dung sau do van TamKhoa (Web)", () =>
        {
            int ma = KhachBaoMat(out var email);
            var kq = new KetQuaDangNhap[13];
            Task.WaitAll(Enumerable.Range(0, 13).Select(i => Task.Run(() =>
                kq[i] = new KhachHangRepository().DangNhap(email, i == 6 ? MatKhauMau : "Sai@" + i, out _, out _))).ToArray());
            var sau = kh.LayTheoMa(ma)!;
            True(sau.KhoaDen != null && sau.KhoaDen > DateTime.UtcNow.AddMinutes(10));
            Eq(KetQuaDangNhap.TamKhoa, kh.DangNhap(email, MatKhauMau, out var vao, out _)); True(vao == null);
            True(kq.Count(x => x == KetQuaDangNhap.ThanhCong) <= 1);   // dung mat khau chi duoc thanh cong neu den TRUOC khi bi khoa
        });

        Test("S61 SEC-01 ghi tre khong xoa / rut ngan khoa con hieu luc: GhiLanSai va DatLaiNeuKhongKhoa tren tai khoan dang khoa (Web + Desktop)", () =>
        {
            const BindingFlags f = BindingFlags.NonPublic | BindingFlags.Static;
            var chinhSach = typeof(ChinhSachKhoaDangNhap);
            foreach (var (bang, cot, ma) in new[] { ("KhachHang", "MaKH", KhachBaoMat(out _)), ("TaiKhoan", "MaTK", TaiKhoanBaoMat(VaiTro.NhanVien, out _)) })
            {
                var khoaDen = DateTime.UtcNow.AddMinutes(15);
                DbHelper.ExecuteNonQuery($"UPDATE {bang} SET SoLanSaiLienTiep=4, KhoaDen=@k WHERE {cot}=@m", new SqlParameter("@k", khoaDen), new SqlParameter("@m", ma));
                DateTime? Doc() => DbHelper.ExecuteQuery($"SELECT KhoaDen FROM {bang} WHERE {cot}=@m", new SqlParameter("@m", ma)).Rows[0].Field<DateTime?>("KhoaDen");
                var truoc = Doc();
                // "ghi tre": mot request da doc trang thai cu (chua khoa) nay moi ghi lan sai thu 5 / lan dung
                for (int i = 0; i < 3; i++)
                {
                    var tra = (DateTime?)chinhSach.GetMethod("GhiLanSai", f)!.Invoke(null, [bang, cot, ma]);
                    Eq(truoc, tra); Eq(truoc, Doc());   // khoa giu nguyen, khong rut ngan, khong xoa
                }
                var args = new object?[] { bang, cot, ma, null };
                Eq(false, (bool)chinhSach.GetMethod("DatLaiNeuKhongKhoa", f)!.Invoke(null, args)!);
                Eq(truoc, (DateTime?)args[3]); Eq(truoc, Doc());
                // het han thi cho phep dat lai
                DbHelper.ExecuteNonQuery($"UPDATE {bang} SET KhoaDen=@k WHERE {cot}=@m", new SqlParameter("@k", DateTime.UtcNow.AddMinutes(-1)), new SqlParameter("@m", ma));
                args = [bang, cot, ma, null];
                Eq(true, (bool)chinhSach.GetMethod("DatLaiNeuKhongKhoa", f)!.Invoke(null, args)!); True(Doc() == null);
            }
        });

        Test("S62 SEC-01 dua nhau Desktop: 12 request sai + 1 dung dong thoi -> van khoa, khong mo phien sau khi khoa", () =>
        {
            var cu = (PhienDangNhap.MaTK, PhienDangNhap.MaNV, PhienDangNhap.TenDangNhap, PhienDangNhap.HoTen, PhienDangNhap.VaiTro);
            try
            {
                int ma = TaiKhoanBaoMat(VaiTro.NhanVien, out var ten);
                Task.WaitAll(Enumerable.Range(0, 13).Select(i => Task.Run(() => new TaiKhoanRepository().DangNhap(ten, i == 6 ? MatKhauMau : "Sai@" + i, out _))).ToArray());
                var r = DbHelper.ExecuteQuery("SELECT KhoaDen FROM TaiKhoan WHERE MaTK=@m", new SqlParameter("@m", ma)).Rows[0];
                True(r.Field<DateTime?>("KhoaDen") > DateTime.UtcNow.AddMinutes(10));
                PhienDangNhap.DangXuat();
                Eq(KetQuaDangNhap.TamKhoa, tk.DangNhap(ten, MatKhauMau, out _)); True(!PhienDangNhap.DaDangNhap);
            }
            finally { PhienDangNhap.BatDau(cu.MaTK, cu.MaNV, cu.TenDangNhap, cu.HoTen, cu.VaiTro); }
        });

        Test("S63 SEC-06 DatMatKhau tra dung DauBaoMat do chinh lan ghi tao ra (khong doc lai), moi lan doi mot dau khac", () =>
        {
            int ma = KhachBaoMat(out _);
            True(kh.DatMatKhau(ma, "Moi@12345", out var d1)); Eq(d1, kh.LayTheoMa(ma)!.DauBaoMat);
            True(kh.DatMatKhau(ma, "Moi@67890", out var d2)); Eq(d2, kh.LayTheoMa(ma)!.DauBaoMat); True(d1 != d2);
            var dauCu = d2; True(kh.DatMatKhau(ma, "Moi@11111")); True(kh.LayTheoMa(ma)!.DauBaoMat != dauCu);
        });

        Test("S56 SEC-01 PoC HTTP that: sai 6 lan -> khoa, mat khau dung luc khoa van bi tu choi (khong co cookie), het 15 phut vao duoc; trang co header bao mat", () => Task.Run(async () =>
        {
            int ma = KhachBaoMat(out var email);
            await using var app = await KhoiDongMayChuBaoMat();
            var goc = new Uri(app.Urls.Single());
            using var http = KhachHttp(goc, out var handler);
            async Task<(HttpResponseMessage R, string Html)> DangNhapAsync(string mk)
            {
                var trang = await GetHtml(http, "/TaiKhoan/DangNhap");
                var r = await http.PostAsync("/TaiKhoan/DangNhap", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(trang), ["Email"] = email, ["MatKhau"] = mk }));
                return (r, WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
            }
            var p0 = await http.GetAsync("/TaiKhoan/DangNhap");
            Eq("nosniff", p0.Headers.GetValues("X-Content-Type-Options").Single()); True(p0.Headers.Contains("Content-Security-Policy"));
            DateTime t = t0; ChinhSachKhoaDangNhap.BayGioUtc = () => t;
            try
            {
                for (int i = 1; i <= 4; i++) { var (r, html) = await DangNhapAsync("Sai@" + i); Eq(HttpStatusCode.OK, r.StatusCode); True(html.Contains("Email hoặc mật khẩu không chính xác")); }
                for (int i = 5; i <= 6; i++) { var (r, html) = await DangNhapAsync("Sai@" + i); Eq(HttpStatusCode.OK, r.StatusCode); True(html.Contains("tạm khóa") && html.Contains("15 phút")); }
                var (dung, htmlDung) = await DangNhapAsync(MatKhauMau);
                Eq(HttpStatusCode.OK, dung.StatusCode); True(htmlDung.Contains("tạm khóa"));   // dung mat khau van bi tu choi
                True(handler.CookieContainer.GetCookies(goc)["BadmintonShop.Auth"] == null);
                Eq(HttpStatusCode.Redirect, (await http.GetAsync("/TaiKhoan/HoSo")).StatusCode);
                t = t0.AddMinutes(16);
                var (vao, _) = await DangNhapAsync(MatKhauMau);
                Eq(HttpStatusCode.Redirect, vao.StatusCode);
                True(handler.CookieContainer.GetCookies(goc)["BadmintonShop.Auth"] != null);
                Eq(HttpStatusCode.OK, (await http.GetAsync("/TaiKhoan/HoSo")).StatusCode);
            }
            finally { ChinhSachKhoaDangNhap.BayGioUtc = () => DateTime.UtcNow; }
        }).GetAwaiter().GetResult());

        Test("S57 SEC-06 doi mat khau qua Web: cookie cu cua thiet bi khac bi tu choi, phien dang doi van song; dat lai mat khau cung huy cookie cu", () => Task.Run(async () =>
        {
            int ma = KhachBaoMat(out var email);
            await using var app = await KhoiDongMayChuBaoMat();
            var goc = new Uri(app.Urls.Single());
            async Task<HttpClient> DangNhapMoiAsync(string mk)
            {
                var c = KhachHttp(goc, out _);
                var trang = await GetHtml(c, "/TaiKhoan/DangNhap");
                var r = await c.PostAsync("/TaiKhoan/DangNhap", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(trang), ["Email"] = email, ["MatKhau"] = mk }));
                Eq(HttpStatusCode.Redirect, r.StatusCode); return c;
            }
            using var a = await DangNhapMoiAsync(MatKhauMau);
            using var b = await DangNhapMoiAsync(MatKhauMau);
            Eq(HttpStatusCode.OK, (await a.GetAsync("/TaiKhoan/HoSo")).StatusCode); Eq(HttpStatusCode.OK, (await b.GetAsync("/TaiKhoan/HoSo")).StatusCode);
            var trangDoi = await GetHtml(a, "/TaiKhoan/DoiMatKhau");
            var doi = await a.PostAsync("/TaiKhoan/DoiMatKhau", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(trangDoi), ["MatKhauHienTai"] = MatKhauMau, ["MatKhauMoi"] = "Moi@12345", ["XacNhanMatKhau"] = "Moi@12345" }));
            Eq(HttpStatusCode.Redirect, doi.StatusCode);
            Eq(HttpStatusCode.Redirect, (await b.GetAsync("/TaiKhoan/HoSo")).StatusCode);   // cookie cu: bi tu choi, dua ve dang nhap
            Eq(HttpStatusCode.OK, (await a.GetAsync("/TaiKhoan/HoSo")).StatusCode);          // phien vua doi duoc cap cookie moi
            using var c = await DangNhapMoiAsync("Moi@12345");
            Eq(HttpStatusCode.OK, (await c.GetAsync("/TaiKhoan/HoSo")).StatusCode);
            kh.DatMatKhau(ma, "Lai@123456");   // dat lai qua luong quen mat khau / quan tri
            Eq(HttpStatusCode.Redirect, (await a.GetAsync("/TaiKhoan/HoSo")).StatusCode);
            Eq(HttpStatusCode.Redirect, (await c.GetAsync("/TaiKhoan/HoSo")).StatusCode);
            // cookie sai dau bao mat, hoac khong mang dau (phat hanh truoc ban va nay) cung bi tu choi
            foreach (var duong in new[] { "login-sai-dau", "login-khong-dau" })
            {
                using var x = KhachHttp(goc, out _);
                await x.GetAsync($"/__test/{duong}?ma={ma}");
                Eq(HttpStatusCode.Redirect, (await x.GetAsync("/TaiKhoan/HoSo")).StatusCode);
            }
        }).GetAwaiter().GetResult());

        Test("S58 SEC-03 thong bao chung: dang ky trung email / SDT va quen mat khau khong lo email co ton tai", () => Task.Run(async () =>
        {
            int ma = KhachBaoMat(out var email);
            string sdt = "0" + "39" + Random.Shared.Next(1000000, 9999999);
            DbHelper.ExecuteNonQuery("UPDATE KhachHang SET SDT=@s WHERE MaKH=@m", new SqlParameter("@s", sdt), new SqlParameter("@m", ma));
            await using var app = await KhoiDongMayChuBaoMat();
            var goc = new Uri(app.Urls.Single());
            using var http = KhachHttp(goc, out _);
            async Task<string> DangKyAsync(string mail, string? dt)
            {
                var trang = await GetHtml(http, "/TaiKhoan/DangKy");
                var r = await http.PostAsync("/TaiKhoan/DangKy", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(trang), ["HoTen"] = "Nguoi Thu", ["Email"] = mail, ["SDT"] = dt ?? "", ["MatKhau"] = MatKhauMau, ["XacNhanMatKhau"] = MatKhauMau }));
                Eq(HttpStatusCode.OK, r.StatusCode); return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
            }
            var trungEmail = await DangKyAsync(email, null);
            var trungSdt = await DangKyAsync("moi-" + Guid.NewGuid().ToString("N")[..8] + "@example.invalid", sdt);
            foreach (var html in new[] { trungEmail, trungSdt })
            {
                True(html.Contains("Không thể đăng ký bằng thông tin này"));
                True(!html.Contains("Email này đã được đăng ký") && !html.Contains("Số điện thoại này đã được đăng ký"));
            }
            // quen mat khau: email co that va email la phai di cung mot luong (302 -> XacThucOtp), khong ai bi bao "khong ton tai"
            async Task<(HttpStatusCode, string?)> QuenAsync(string mail)
            {
                var trang = await GetHtml(http, "/TaiKhoan/QuenMatKhau");
                var r = await http.PostAsync("/TaiKhoan/QuenMatKhau", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(trang), ["Email"] = mail }));
                return (r.StatusCode, r.Headers.Location?.ToString());
            }
            var co = await QuenAsync(email); var khong = await QuenAsync("khong-co-" + Guid.NewGuid().ToString("N")[..8] + "@example.invalid");
            Eq(HttpStatusCode.Redirect, co.Item1); Eq(co, khong);
            True(co.Item2!.Contains("XacThucOtp"));
            // OTP gia cua email la khong bao gio dung duoc
            var otp = await GetHtml(http, "/TaiKhoan/XacThucOtp"); True(!otp.Contains("không tồn tại"));
        }).GetAwaiter().GetResult());

        Test("S59 SEC-01 gioi han IP voi controller that: POST dang nhap thu 4 trong 1 phut -> 429 thong bao tieng Viet", () => Task.Run(async () =>
        {
            await using var app = await KhoiDongMayChuBaoMat(soLuot: 3);
            using var http = KhachHttp(new Uri(app.Urls.Single()), out _);
            var trang = await GetHtml(http, "/TaiKhoan/DangNhap");
            HttpResponseMessage r = null!;
            for (int i = 1; i <= 4; i++)
                r = await http.PostAsync("/TaiKhoan/DangNhap", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(trang), ["Email"] = "khong-co@example.invalid", ["MatKhau"] = "Sai@123456" }));
            Eq(HttpStatusCode.TooManyRequests, r.StatusCode);
            True((await r.Content.ReadAsStringAsync()).Contains("Bạn thao tác quá nhanh"));
            Eq(HttpStatusCode.OK, (await http.GetAsync("/TaiKhoan/DangNhap")).StatusCode);   // GET trang dang nhap khong bi gioi han
        }).GetAwaiter().GetResult());
    }
}
