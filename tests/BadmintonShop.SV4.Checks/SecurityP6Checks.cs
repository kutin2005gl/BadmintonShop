using System.Net;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Web.Controllers;

internal static partial class Program
{
    // TV1: kiem mien email noi bo va cac action nang cap da bi go, khong dung CSDL
    private static void SecurityP6Unit()
    {
        Test("SEC-05 U01 nhan dien email vang lai va go action nang cap", () =>
        {
            True(KhachHangRepository.LaEmailVangLai(" khach0390000000@KHACH.INVALID "));
            True(!KhachHangRepository.LaEmailVangLai("khach@example.invalid"));
            True(!KhachHangRepository.LaEmailVangLai("khach@khach.invalid.example"));
            True(!KhachHangRepository.LaEmailVangLai(null));
            True(typeof(DatHangController).GetMethod("TaoTaiKhoan") == null);
            True(typeof(TaiKhoanController).GetMethod("XacThucSdt") == null);
            True(typeof(TaiKhoanController).GetMethod("GuiLaiOtpSdt") == null);
        });
    }

    // TV1: kiem checkout, dang ky, sua ho so, lich su va tra cuu OTP tren may chu test
    private static void SecurityP6Checks()
    {
        Test("SEC-05 I01 tach don vang lai va tai khoan cung SDT theo ca hai thu tu", () =>
            Task.Run(KiemTraTachDonVangLaiAsync).GetAwaiter().GetResult());
    }

    // TV1: tao du lieu test rieng va doi chieu chu don qua HTTP va MaKH
    private static async Task KiemTraTachDonVangLaiAsync()
    {
        int sanPham = Product();
        string sdtCu = "039" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        string sdtMoi = "038" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        string email = $"sec05-{Guid.NewGuid():N}@example.invalid";
        var khachHang = new KhachHangRepository();
        var hoaDon = new HoaDonRepository();
        await using var app = await KhoiDongMayChuBaoMat();
        var goc = new Uri(app.Urls.Single());
        using var vangLai = KhachHttp(goc, out _);
        using var taiKhoan = KhachHttp(goc, out var cookieTaiKhoan);

        // TV1: gui form MVC voi token CSRF cua dung phien
        async Task<HttpResponseMessage> GuiForm(HttpClient http, string trang, string action, Dictionary<string, string> duLieu)
        {
            duLieu["__RequestVerificationToken"] = Token(await GetHtml(http, trang));
            using var form = new FormUrlEncodedContent(duLieu);
            return await http.PostAsync(action, form);
        }

        // TV1: them san pham, xac nhan COD va lay ma don vua dat
        async Task<int> DatDon(HttpClient http, string trang, string sdt)
        {
            using var them = await GuiForm(http, trang, "/GioHang/Them", new() { ["maSP"] = sanPham.ToString() });
            Eq(HttpStatusCode.Redirect, them.StatusCode);
            using var dat = await GuiForm(http, "/DatHang", "/DatHang/XacNhan", new()
            {
                ["diaChi"] = "Dia chi giao SEC-05", ["hinhThucTT"] = "COD",
                ["hoTen"] = "Khach vang lai SEC-05", ["sdt"] = sdt
            });
            Eq(HttpStatusCode.Redirect, dat.StatusCode);
            return RedirectId(dat);
        }

        // TV1: luu SDT moi qua form ho so cua tai khoan da dang nhap
        async Task DoiSdt(string sdt)
        {
            using var doi = await GuiForm(taiKhoan, "/TaiKhoan/HoSo", "/TaiKhoan/HoSo", new()
            {
                ["HoTen"] = "Tai khoan SEC-05", ["Email"] = email, ["SDT"] = sdt
            });
            Eq(HttpStatusCode.Redirect, doi.StatusCode);
            Eq(sdt, khachHang.LayTheoEmail(email)!.SDT);
        }

        int donCu = await DatDon(vangLai, "/TaiKhoan/DangKy", sdtCu);
        var maVangLaiCu = hoaDon.LayTheoMa(donCu)!.MaKH!.Value;
        True(KhachHangRepository.LaEmailVangLai(khachHang.LayTheoMa(maVangLaiCu)!.Email));
        True((await GetHtml(vangLai, $"/DatHang/ThanhCong/{donCu}")).Contains("href=\"/TaiKhoan/DangKy\""));

        using var dangKy = await GuiForm(taiKhoan, "/TaiKhoan/DangKy", "/TaiKhoan/DangKy", new()
        {
            ["HoTen"] = "Tai khoan SEC-05", ["Email"] = email, ["SDT"] = "+84" + sdtCu[1..],
            ["MatKhau"] = MatKhauMau, ["XacNhanMatKhau"] = MatKhauMau
        });
        Eq(HttpStatusCode.Redirect, dangKy.StatusCode);
        True(cookieTaiKhoan.CookieContainer.GetCookies(goc)["BadmintonShop.Auth"] != null);
        var taiKhoanMoi = khachHang.LayTheoEmail(email)!;
        Eq(sdtCu, taiKhoanMoi.SDT);
        True(taiKhoanMoi.MaKH != maVangLaiCu);
        True(!(await GetHtml(taiKhoan, "/DonHang")).Contains($">#{donCu}</td>"));

        using var traCuu = KhachHttp(goc, out _);
        using var guiOtp = await GuiForm(traCuu, "/DonHang/TraCuu", "/DonHang/TraCuu", new() { ["sdt"] = sdtCu });
        Eq("/DonHang/NhapOtp", guiOtp.Headers.Location?.ToString());
        var trangOtp = await GetHtml(traCuu, "/DonHang/NhapOtp");
        var maOtp = Regex.Match(trangOtp, @"tabular-nums"">([0-9]{6})</div>");
        True(maOtp.Success);
        using var xacThuc = await GuiForm(traCuu, "/DonHang/NhapOtp", "/DonHang/NhapOtp", new() { ["otp"] = maOtp.Groups[1].Value });
        Eq("/DonHang/DanhSachTraCuu", xacThuc.Headers.Location?.ToString());
        True((await GetHtml(traCuu, "/DonHang/DanhSachTraCuu")).Contains($">#{donCu}</td>"));

        await DoiSdt(sdtMoi);
        int donVangLaiMoi = await DatDon(vangLai, "/TaiKhoan/DangKy", sdtMoi);
        var maVangLaiMoi = hoaDon.LayTheoMa(donVangLaiMoi)!.MaKH!.Value;
        True(taiKhoanMoi.MaKH != maVangLaiMoi);
        True(KhachHangRepository.LaEmailVangLai(khachHang.LayTheoMa(maVangLaiMoi)!.Email));

        await DoiSdt(sdtCu);
        int donDangNhap = await DatDon(taiKhoan, "/TaiKhoan/HoSo", sdtCu);
        Eq<int?>(taiKhoanMoi.MaKH, hoaDon.LayTheoMa(donDangNhap)!.MaKH);
        var lichSu = await GetHtml(taiKhoan, "/DonHang");
        True(lichSu.Contains($">#{donDangNhap}</td>"));
        True(!lichSu.Contains($">#{donCu}</td>") && !lichSu.Contains($">#{donVangLaiMoi}</td>"));
    }
}
