using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Web.Controllers;
using BadmintonShop.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

internal static partial class Program
{
    // TV1: Kiểm tra yêu cầu đăng nhập, chống giả mạo và không lưu đệm các trang liên kết
    private static void LienKetDonUnit()
    {
        Test("LienKet U01 xác thực, CSRF và cache của các action liên kết", () =>
        {
            var controller = typeof(DonHangController);
            True(controller.IsDefined(typeof(AuthorizeAttribute)));
            var batDau = controller.GetMethod(nameof(DonHangController.BatDauLienKet))!;
            var nhapOtp = controller.GetMethod(nameof(DonHangController.NhapOtpLienKet), Type.EmptyTypes)!;
            var xacNhan = controller.GetMethod(nameof(DonHangController.NhapOtpLienKet), new[] { typeof(string) })!;
            foreach (var action in new[] { batDau, nhapOtp, xacNhan })
                True(!action.IsDefined(typeof(AllowAnonymousAttribute)));
            foreach (var action in new[] { batDau, xacNhan })
            {
                True(action.IsDefined(typeof(HttpPostAttribute)));
                True(action.IsDefined(typeof(ValidateAntiForgeryTokenAttribute)));
            }
            foreach (var action in new[] { nhapOtp, xacNhan })
                True(action.GetCustomAttribute<ResponseCacheAttribute>()
                    is { NoStore: true, Location: ResponseCacheLocation.None });
        });
    }

    // TV1: Đăng ký kịch bản kiểm thử liên kết đơn qua HTTP thật
    private static void LienKetDonIntegration()
        => Test("LienKet I01 chuyển đơn vãng lai sau OTP đúng và bảo vệ quyền sở hữu", () =>
            Task.Run(KiemTraLienKetDonAsync).GetAwaiter().GetResult());

    // TV1: Kiểm tra đặt đơn, đăng ký, xác thực OTP và quyền xem trước và sau liên kết
    private static async Task KiemTraLienKetDonAsync()
    {
        const string lichSuUrl = "/DonHang";
        const string batDauUrl = "/DonHang/BatDauLienKet";
        const string otpUrl = "/DonHang/NhapOtpLienKet";
        const string traCuuUrl = "/DonHang/TraCuu";
        const string hoSoUrl = "/TaiKhoan/HoSo";
        string sdtX = "039" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        string sdtY = "038" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        string sdtMoi = "035" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        string emailX = $"lienket-x-{Guid.NewGuid():N}@example.invalid";
        string emailY = $"lienket-y-{Guid.NewGuid():N}@example.invalid";
        var donHang = new DonHangOnlineRepository();
        var hoaDon = new HoaDonRepository();
        var khachHang = new KhachHangRepository();
        int sanPham = Product();
        await using var app = await KhoiDongMayChuBaoMat();
        var goc = new Uri(app.Urls.Single());
        using var vangLai = KhachHttp(goc, out _);
        using var taiKhoanX = KhachHttp(goc, out _);
        using var taiKhoanY = KhachHttp(goc, out _);

        // TV1: Gửi form với mã chống giả mạo của trang đã mở
        async Task<HttpResponseMessage> GuiForm(HttpClient http, string action, string html, Dictionary<string, string> duLieu)
        {
            duLieu["__RequestVerificationToken"] = Token(html);
            using var form = new FormUrlEncodedContent(duLieu);
            return await http.PostAsync(action, form);
        }

        // TV1: Đăng ký và tự đăng nhập bằng form của Web
        async Task DangKy(HttpClient http, string email, string sdt)
        {
            const string url = "/TaiKhoan/DangKy";
            using var ketQua = await GuiForm(http, url, await GetHtml(http, url), new()
            {
                ["HoTen"] = "Tài khoản kiểm tra liên kết", ["Email"] = email, ["SDT"] = sdt,
                ["MatKhau"] = MatKhauMau, ["XacNhanMatKhau"] = MatKhauMau
            });
            Eq(HttpStatusCode.Redirect, ketQua.StatusCode);
        }

        // TV1: Lưu số điện thoại khác qua trang hồ sơ của tài khoản
        async Task DoiSdt(HttpClient http, string sdt)
        {
            using var ketQua = await GuiForm(http, hoSoUrl, await GetHtml(http, hoSoUrl), new()
            {
                ["HoTen"] = "Tài khoản kiểm tra liên kết", ["SDT"] = sdt
            });
            Eq(HttpStatusCode.Redirect, ketQua.StatusCode);
        }

        // TV1: Lấy đúng mã OTP được hiển thị trong khối demo
        string LayOtpDemo(string html)
        {
            var ma = Regex.Match(html, @"tabular-nums"">([0-9]{6})</div>");
            True(ma.Success);
            return ma.Groups[1].Value;
        }

        using var them = await GuiForm(vangLai, "/GioHang/Them", await GetHtml(vangLai, traCuuUrl),
            new() { ["maSP"] = sanPham.ToString() });
        Eq(HttpStatusCode.Redirect, them.StatusCode);
        using var dat = await GuiForm(vangLai, "/DatHang/XacNhan", await GetHtml(vangLai, "/DatHang"), new()
        {
            ["hoTen"] = "Khách vãng lai kiểm tra liên kết", ["sdt"] = sdtX,
            ["diaChi"] = "Địa chỉ giao đơn kiểm tra liên kết", ["hinhThucTT"] = "COD", ["tinhThanh"] = "Hà Nội", ["phuongXa"] = "Phường Test"
        });
        Eq(HttpStatusCode.Redirect, dat.StatusCode);
        int maDon = RedirectId(dat);
        int maVangLai = hoaDon.LayTheoMa(maDon)!.MaKH!.Value;
        True(KhachHangRepository.LaEmailVangLai(khachHang.LayTheoMa(maVangLai)!.Email));
        Eq(1, donHang.DemDonVangLaiTheoSDT(sdtX));

        using var traTruoc = await GuiForm(vangLai, traCuuUrl, await GetHtml(vangLai, traCuuUrl),
            new() { ["maDon"] = maDon.ToString(), ["sdt"] = sdtX });
        Eq($"/DonHang/XemDon/{maDon}", traTruoc.Headers.Location?.ToString());

        var maDonTrongBang = $">#{maDon}</td>";
        await DangKy(taiKhoanX, emailX, "+84" + sdtX[1..]);
        int maX = khachHang.LayTheoEmail(emailX)!.MaKH;
        True(maX != maVangLai);
        var lichSuTruoc = await GetHtml(taiKhoanX, lichSuUrl);
        True(!lichSuTruoc.Contains(maDonTrongBang));
        True(WebUtility.HtmlDecode(lichSuTruoc).Contains("Liên kết đơn cũ"));

        await DangKy(taiKhoanY, emailY, "");
        var lichSuY = await GetHtml(taiKhoanY, lichSuUrl);
        True(WebUtility.HtmlDecode(lichSuY).Contains("Vui lòng bổ sung số điện thoại hợp lệ"));
        True(!lichSuY.Contains(batDauUrl));
        using var thieuSdt = await GuiForm(taiKhoanY, batDauUrl, lichSuY, new() { ["sdt"] = sdtX });
        Eq(lichSuUrl, thieuSdt.Headers.Location?.ToString());
        await DoiSdt(taiKhoanY, sdtY);
        int maY = khachHang.LayTheoEmail(emailY)!.MaKH;

        bool loiSdtKhongKhop = false;
        try { donHang.LienKetDonVangLai(maY, sdtX); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("không khớp với hồ sơ"))
        {
            loiSdtKhongKhop = true;
        }
        True(loiSdtKhongKhop);

        using var batDauY = await GuiForm(taiKhoanY, batDauUrl, await GetHtml(taiKhoanY, lichSuUrl),
            new() { ["sdt"] = sdtX, ["maKH"] = maX.ToString() });
        Eq(otpUrl, batDauY.Headers.Location?.ToString());
        var trangOtpY = await GetHtml(taiKhoanY, otpUrl);
        True(trangOtpY.Contains(DinhDang.CheSDT(sdtY)));
        using var xacNhanY = await GuiForm(taiKhoanY, otpUrl, trangOtpY,
            new() { ["otp"] = LayOtpDemo(trangOtpY), ["sdt"] = sdtX, ["maKH"] = maX.ToString() });
        Eq(lichSuUrl, xacNhanY.Headers.Location?.ToString());
        lichSuY = await GetHtml(taiKhoanY, lichSuUrl);
        True(WebUtility.HtmlDecode(lichSuY).Contains("Không tìm thấy đơn nào mua bằng số điện thoại này"));
        True(!lichSuY.Contains(maDonTrongBang));
        Eq<int?>(maVangLai, hoaDon.LayTheoMa(maDon)!.MaKH);

        using var khongCsrf = await taiKhoanX.PostAsync(batDauUrl, null);
        Eq(HttpStatusCode.BadRequest, khongCsrf.StatusCode);
        using var batDauX = await GuiForm(taiKhoanX, batDauUrl, lichSuTruoc, new());
        Eq(otpUrl, batDauX.Headers.Location?.ToString());
        using var xemOtp = await taiKhoanX.GetAsync(otpUrl);
        Eq(HttpStatusCode.OK, xemOtp.StatusCode);
        True(xemOtp.Headers.CacheControl?.NoStore == true);
        var trangOtpX = await xemOtp.Content.ReadAsStringAsync();
        var otpX = LayOtpDemo(trangOtpX);
        True(!WebUtility.HtmlDecode(trangOtpX).Contains("Đã liên kết"));
        using var guiLaiSom = await GuiForm(taiKhoanX, batDauUrl, trangOtpX, new());
        Eq(otpUrl, guiLaiSom.Headers.Location?.ToString());
        var trangGuiLaiSom = await GetHtml(taiKhoanX, otpUrl);
        Eq(otpX, LayOtpDemo(trangGuiLaiSom));
        True(WebUtility.HtmlDecode(trangGuiLaiSom).Contains("giây nữa để gửi lại mã"));
        using var sai = await GuiForm(taiKhoanX, otpUrl, trangOtpX,
            new() { ["otp"] = otpX == "000000" ? "000001" : "000000" });
        Eq(HttpStatusCode.OK, sai.StatusCode);
        True(WebUtility.HtmlDecode(await sai.Content.ReadAsStringAsync()).Contains("Mã OTP không chính xác"));
        True(!(await GetHtml(taiKhoanX, lichSuUrl)).Contains(maDonTrongBang));
        Eq<int?>(maVangLai, hoaDon.LayTheoMa(maDon)!.MaKH);

        await DoiSdt(taiKhoanX, sdtMoi);
        using var xacNhanSdtCu = await GuiForm(taiKhoanX, otpUrl, trangOtpX, new() { ["otp"] = otpX });
        Eq(lichSuUrl, xacNhanSdtCu.Headers.Location?.ToString());
        True(WebUtility.HtmlDecode(await GetHtml(taiKhoanX, lichSuUrl)).Contains("Thông tin hồ sơ đã thay đổi"));
        Eq<int?>(maVangLai, hoaDon.LayTheoMa(maDon)!.MaKH);
        await DoiSdt(taiKhoanX, sdtX);
        using var batDauLai = await GuiForm(taiKhoanX, batDauUrl, await GetHtml(taiKhoanX, lichSuUrl), new());
        Eq(otpUrl, batDauLai.Headers.Location?.ToString());
        trangOtpX = await GetHtml(taiKhoanX, otpUrl);
        using var xacNhanX = await GuiForm(taiKhoanX, otpUrl, trangOtpX, new() { ["otp"] = LayOtpDemo(trangOtpX) });
        Eq(lichSuUrl, xacNhanX.Headers.Location?.ToString());
        var lichSuSau = await GetHtml(taiKhoanX, lichSuUrl);
        True(WebUtility.HtmlDecode(lichSuSau).Contains("Đã liên kết 1 đơn vào tài khoản"));
        True(lichSuSau.Contains(maDonTrongBang));
        Eq<int?>(maX, hoaDon.LayTheoMa(maDon)!.MaKH);
        Eq(0, donHang.DemDonVangLaiTheoSDT(sdtX));
        True(KhachHangRepository.LaEmailVangLai(khachHang.LayTheoMa(maVangLai)!.Email));

        using var traSau = await GuiForm(vangLai, traCuuUrl, await GetHtml(vangLai, traCuuUrl),
            new() { ["maDon"] = maDon.ToString(), ["sdt"] = sdtX });
        Eq(HttpStatusCode.OK, traSau.StatusCode);
        True(WebUtility.HtmlDecode(await traSau.Content.ReadAsStringAsync()).Contains("Không tìm thấy đơn hàng"));
    }
}
