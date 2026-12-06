using System.Net;
using System.Reflection;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Web.Controllers;
using Microsoft.AspNetCore.Mvc;

internal static partial class Program
{
    // TV1: Kiểm tra action đổi sang COD chỉ nhận POST kèm chống giả mạo, không lưu đệm
    private static void DoiPhuongThucUnit()
    {
        Test("DoiPTTT U01 action đổi sang COD là POST + anti-forgery, trang chọn là GET", () =>
        {
            var doi = typeof(DatHangController).GetMethod(nameof(DatHangController.DoiSangCOD))!;
            True(doi.IsDefined(typeof(HttpPostAttribute)));
            True(doi.IsDefined(typeof(ValidateAntiForgeryTokenAttribute)));
            True(doi.GetCustomAttribute<ResponseCacheAttribute>() is { NoStore: true });
            var chon = typeof(DatHangController).GetMethod(nameof(DatHangController.DoiPhuongThuc))!;
            True(chon.IsDefined(typeof(HttpGetAttribute)));
            True(!chon.IsDefined(typeof(HttpPostAttribute)));
        });
    }

    // TV1: Đăng ký kịch bản kiểm thử đổi phương thức thanh toán qua HTTP thật và Core
    private static void DoiPhuongThucIntegration()
        => Test("DoiPTTT I01 đổi đơn online chưa thanh toán sang COD, các đơn không đủ điều kiện giữ nguyên", () =>
            Task.Run(KiemTraDoiPhuongThucAsync).GetAwaiter().GetResult());

    // TV1: Kiểm tra đổi sang COD cho tài khoản, khách vãng lai, đơn đã trả, đã hủy, đơn COD và đơn của người khác
    private static async Task KiemTraDoiPhuongThucAsync()
    {
        int sanPham = Product();
        string sdt = "036" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        string email = $"doipttt-{Guid.NewGuid():N}@example.invalid";
        var donHang = new DonHangOnlineRepository();
        var hoaDon = new HoaDonRepository();
        await using var app = await KhoiDongMayChuBaoMat();
        var goc = new Uri(app.Urls.Single());
        using var taiKhoan = KhachHttp(goc, out _);
        using var vangLai = KhachHttp(goc, out _);
        using var nguoiLa = KhachHttp(goc, out _);

        // TV1: Gửi form với mã chống giả mạo lấy từ một trang
        async Task<HttpResponseMessage> GuiForm(HttpClient http, string trang, string action, Dictionary<string, string> duLieu)
        {
            duLieu["__RequestVerificationToken"] = Token(await GetHtml(http, trang));
            using var form = new FormUrlEncodedContent(duLieu);
            return await http.PostAsync(action, form);
        }

        // TV1: Thêm sản phẩm, đặt đơn với hình thức cho trước và lấy mã đơn
        async Task<int> DatDon(HttpClient http, string trang, string tt)
        {
            using var them = await GuiForm(http, trang, "/GioHang/Them", new() { ["maSP"] = sanPham.ToString() });
            Eq(HttpStatusCode.Redirect, them.StatusCode);
            using var dat = await GuiForm(http, "/DatHang", "/DatHang/XacNhan", new()
            {
                ["diaChi"] = "Dia chi giao doi PTTT", ["hinhThucTT"] = tt, ["tinhThanh"] = "Hà Nội", ["phuongXa"] = "Phường Test",
                ["hoTen"] = "Khach doi PTTT", ["sdt"] = sdt
            });
            Eq(HttpStatusCode.Redirect, dat.StatusCode);
            return RedirectId(dat);
        }

        string Tt(int ma) => hoaDon.LayTheoMa(ma)!.HinhThucTT;

        using var dangKy = await GuiForm(taiKhoan, "/TaiKhoan/DangKy", "/TaiKhoan/DangKy", new()
        {
            ["HoTen"] = "Tai khoan doi PTTT", ["Email"] = email, ["SDT"] = sdt,
            ["MatKhau"] = MatKhauMau, ["XacNhanMatKhau"] = MatKhauMau
        });
        Eq(HttpStatusCode.Redirect, dangKy.StatusCode);

        // 1) tài khoản: đổi thành công, cùng đơn, hiện thông báo, mất nút tiếp tục thanh toán
        int don = await DatDon(taiKhoan, "/TaiKhoan/HoSo", "Online");
        int tongDonTruoc = Dem("SELECT COUNT(*) FROM HoaDon WHERE MaKH=" + hoaDon.LayTheoMa(don)!.MaKH);
        var link = $"href=\"/DatHang/ThanhToanOnline/{don}\"";
        True((await GetHtml(taiKhoan, $"/DatHang/DoiPhuongThuc/{don}")).Contains($"/DatHang/DoiSangCOD/{don}"));
        // người lạ (không phải chủ đơn) không đổi được
        using var laGet = await nguoiLa.GetAsync($"/DatHang/DoiPhuongThuc/{don}");
        Eq(HttpStatusCode.NotFound, laGet.StatusCode);
        using var laPost = await GuiForm(nguoiLa, "/TaiKhoan/DangKy", $"/DatHang/DoiSangCOD/{don}", new());
        Eq(HttpStatusCode.NotFound, laPost.StatusCode);
        Eq("Online", Tt(don));
        // thiếu mã chống giả mạo bị chặn
        using var khongCsrf = await taiKhoan.PostAsync($"/DatHang/DoiSangCOD/{don}", null);
        Eq(HttpStatusCode.BadRequest, khongCsrf.StatusCode);
        Eq("Online", Tt(don));
        // sai chủ ở tầng Core
        True(!donHang.DoiSangCOD(don, hoaDon.LayTheoMa(don)!.MaKH!.Value + 99999));
        Eq("Online", Tt(don));

        using var doi = await GuiForm(taiKhoan, "/DatHang/DoiPhuongThuc/" + don, $"/DatHang/DoiSangCOD/{don}", new());
        Eq(HttpStatusCode.Redirect, doi.StatusCode);
        Eq($"/DonHang/ChiTiet/{don}", doi.Headers.Location?.ToString());
        Eq("COD", Tt(don));
        Eq(tongDonTruoc, Dem("SELECT COUNT(*) FROM HoaDon WHERE MaKH=" + hoaDon.LayTheoMa(don)!.MaKH));
        var chiTiet = WebUtility.HtmlDecode(await GetHtml(taiKhoan, $"/DonHang/ChiTiet/{don}"));
        True(chiTiet.Contains($"Đã chuyển đơn #{don} sang thanh toán khi nhận hàng."));
        True(!chiTiet.Contains(link));
        True(!(await GetHtml(taiKhoan, $"/DatHang/ThanhCong/{don}")).Contains(link));
        // đơn đã là COD: đổi lần 2 không còn tác dụng, báo lỗi
        True(!donHang.DoiSangCOD(don, hoaDon.LayTheoMa(don)!.MaKH!.Value));
        using var doiLai = await GuiForm(taiKhoan, "/TaiKhoan/HoSo", $"/DatHang/DoiSangCOD/{don}", new());
        Eq(HttpStatusCode.Redirect, doiLai.StatusCode);
        True(WebUtility.HtmlDecode(await GetHtml(taiKhoan, doiLai.Headers.Location!.ToString())).Contains("Không thể đổi phương thức thanh toán"));
        Eq("COD", Tt(don));

        // 2) đơn đã thanh toán online: giữ nguyên
        int donDaTra = await DatDon(taiKhoan, "/TaiKhoan/HoSo", "Online");
        int khTk = hoaDon.LayTheoMa(donDaTra)!.MaKH!.Value;
        True(donHang.XacNhanThanhToanOnline(donDaTra, khTk));
        True(!donHang.DoiSangCOD(donDaTra, khTk));
        using var postDaTra = await GuiForm(taiKhoan, "/TaiKhoan/HoSo", $"/DatHang/DoiSangCOD/{donDaTra}", new());
        Eq(HttpStatusCode.Redirect, postDaTra.StatusCode);
        Eq("Online", Tt(donDaTra));

        // 3) đơn không còn chờ xác nhận (đã hủy): giữ nguyên
        int donHuy = await DatDon(taiKhoan, "/TaiKhoan/HoSo", "Online");
        True(donHang.HuyDon(donHuy, khTk));
        True(!donHang.DoiSangCOD(donHuy, khTk));
        using var postHuy = await GuiForm(taiKhoan, "/TaiKhoan/HoSo", $"/DatHang/DoiSangCOD/{donHuy}", new());
        Eq(HttpStatusCode.Redirect, postHuy.StatusCode);
        Eq("Online", Tt(donHuy));

        // 4) đơn COD ngay từ đầu: giữ nguyên
        int donCod = await DatDon(taiKhoan, "/TaiKhoan/HoSo", "COD");
        True(!donHang.DoiSangCOD(donCod, khTk));
        Eq("COD", Tt(donCod));

        // 5) khách vãng lai: chủ đơn trong phiên đổi được, về trang XemDon
        int donVl = await DatDon(vangLai, "/TaiKhoan/DangKy", "Online");
        using var doiVl = await GuiForm(vangLai, "/TaiKhoan/DangKy", $"/DatHang/DoiSangCOD/{donVl}", new());
        Eq(HttpStatusCode.Redirect, doiVl.StatusCode);
        Eq($"/DonHang/XemDon/{donVl}", doiVl.Headers.Location?.ToString());
        Eq("COD", Tt(donVl));
        True(WebUtility.HtmlDecode(await GetHtml(vangLai, doiVl.Headers.Location!.ToString())).Contains($"Đã chuyển đơn #{donVl} sang thanh toán khi nhận hàng."));
    }
}
