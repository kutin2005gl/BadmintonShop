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
        Test("SEC-05 I02 khach vang lai theo doi don, tra cuu khong lo don tai khoan, het quyen sau dang nhap/xuat, thanh toan online don da huy", () =>
            Task.Run(KiemTraDonVangLaiPhienAsync).GetAwaiter().GetResult());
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
                ["diaChi"] = "Dia chi giao SEC-05", ["hinhThucTT"] = "COD", ["tinhThanh"] = "Hà Nội", ["phuongXa"] = "Phường Test",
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

    // TV1: Kiểm tra quyền xem đơn và tiếp tục thanh toán qua các luồng đặt hàng, tra cứu và đăng nhập
    private static async Task KiemTraDonVangLaiPhienAsync()
    {
        int sanPham = Product();
        string sdt = "037" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        string email = $"sec05b-{Guid.NewGuid():N}@example.invalid";
        var khachHang = new KhachHangRepository();
        var hoaDon = new HoaDonRepository();
        await using var app = await KhoiDongMayChuBaoMat();
        var goc = new Uri(app.Urls.Single());
        using var vangLai = KhachHttp(goc, out _);
        using var taiKhoan = KhachHttp(goc, out _);

        // TV1: Gửi form với mã chống giả mạo của phiên
        async Task<HttpResponseMessage> GuiForm(HttpClient http, string trang, string action, Dictionary<string, string> duLieu)
        {
            duLieu["__RequestVerificationToken"] = Token(await GetHtml(http, trang));
            using var form = new FormUrlEncodedContent(duLieu);
            return await http.PostAsync(action, form);
        }

        // TV1: Thêm sản phẩm, đặt đơn và lấy mã đơn từ phản hồi
        async Task<int> DatDon(HttpClient http, string trang, string tt)
        {
            using var them = await GuiForm(http, trang, "/GioHang/Them", new() { ["maSP"] = sanPham.ToString() });
            Eq(HttpStatusCode.Redirect, them.StatusCode);
            using var dat = await GuiForm(http, "/DatHang", "/DatHang/XacNhan", new()
            {
                ["diaChi"] = "Dia chi giao SEC-05b", ["hinhThucTT"] = tt, ["tinhThanh"] = "Hà Nội", ["phuongXa"] = "Phường Test",
                ["hoTen"] = "Khach vang lai SEC-05b", ["sdt"] = sdt
            });
            Eq(HttpStatusCode.Redirect, dat.StatusCode);
            return RedirectId(dat);
        }

        // 1) khach vang lai: trang thanh cong co link XemDon, mo link khong bi day sang dang nhap
        int donVl = await DatDon(vangLai, "/TaiKhoan/DangKy", "COD");
        var trang = await GetHtml(vangLai, $"/DatHang/ThanhCong/{donVl}");
        True(trang.Contains($"href=\"/DonHang/XemDon/{donVl}\""));
        using var xem = await vangLai.GetAsync($"/DonHang/XemDon/{donVl}");
        Eq(HttpStatusCode.OK, xem.StatusCode);
        True((await xem.Content.ReadAsStringAsync()).Contains("#" + donVl));

        // 2) tai khoan that cung SDT co don rieng: tra cuu (ma don + SDT va SDT + OTP) khong thay don do
        using var dangKy = await GuiForm(taiKhoan, "/TaiKhoan/DangKy", "/TaiKhoan/DangKy", new()
        {
            ["HoTen"] = "Tai khoan SEC-05b", ["Email"] = email, ["SDT"] = sdt,
            ["MatKhau"] = MatKhauMau, ["XacNhanMatKhau"] = MatKhauMau
        });
        Eq(HttpStatusCode.Redirect, dangKy.StatusCode);
        int donTk = await DatDon(taiKhoan, "/TaiKhoan/HoSo", "Online");
        var linkThanhToanTk = $"href=\"/DatHang/ThanhToanOnline/{donTk}\"";
        True((await GetHtml(taiKhoan, $"/DonHang/ChiTiet/{donTk}")).Contains(linkThanhToanTk));
        True((await GetHtml(taiKhoan, $"/DatHang/ThanhCong/{donTk}")).Contains(linkThanhToanTk));
        True(hoaDon.LayTheoMa(donTk)!.MaKH == khachHang.LayTheoEmail(email)!.MaKH);
        using var traCuu = KhachHttp(goc, out _);
        using var tra = await GuiForm(traCuu, "/DonHang/TraCuu", "/DonHang/TraCuu", new() { ["maDon"] = donTk.ToString(), ["sdt"] = sdt });
        True(tra.StatusCode != HttpStatusCode.Redirect);
        True(System.Net.WebUtility.HtmlDecode(await tra.Content.ReadAsStringAsync()).Contains("hãy đăng nhập để xem"));
        using var guiOtp = await GuiForm(traCuu, "/DonHang/TraCuu", "/DonHang/TraCuu", new() { ["sdt"] = sdt });
        var maOtp = Regex.Match(await GetHtml(traCuu, "/DonHang/NhapOtp"), @"tabular-nums"">([0-9]{6})</div>");
        True(maOtp.Success);
        using var xacThuc = await GuiForm(traCuu, "/DonHang/NhapOtp", "/DonHang/NhapOtp", new() { ["otp"] = maOtp.Groups[1].Value });
        Eq("/DonHang/DanhSachTraCuu", xacThuc.Headers.Location?.ToString());
        var ds = await GetHtml(traCuu, "/DonHang/DanhSachTraCuu");
        True(ds.Contains($">#{donVl}</td>") && !ds.Contains($">#{donTk}</td>"));
        using var xemTk = await traCuu.GetAsync($"/DonHang/XemDon/{donTk}");
        Eq(HttpStatusCode.Redirect, xemTk.StatusCode);

        // 3) dang nhap roi dang xuat: link XemDon cu khong con xem duoc
        using var vlDangNhap = KhachHttp(goc, out _);
        int donVl2 = await DatDon(vlDangNhap, "/TaiKhoan/DangKy", "COD");
        using var x1 = await vlDangNhap.GetAsync($"/DonHang/XemDon/{donVl2}");
        Eq(HttpStatusCode.OK, x1.StatusCode);
        using var dn = await GuiForm(vlDangNhap, "/TaiKhoan/DangNhap", "/TaiKhoan/DangNhap", new() { ["Email"] = email, ["MatKhau"] = MatKhauMau });
        Eq(HttpStatusCode.Redirect, dn.StatusCode);
        using var dx = await GuiForm(vlDangNhap, "/DonHang", "/TaiKhoan/DangXuat", new());
        Eq(HttpStatusCode.Redirect, dx.StatusCode);
        using var x2 = await vlDangNhap.GetAsync($"/DonHang/XemDon/{donVl2}");
        Eq(HttpStatusCode.Redirect, x2.StatusCode);
        True(x2.Headers.Location?.ToString().Contains("/DonHang/TraCuu") == true);

        // Tra cứu A, đặt B và kiểm tra cả hai quyền xem còn hiệu lực.
        using var traDonVl = await GuiForm(vangLai, "/DonHang/TraCuu", "/DonHang/TraCuu", new() { ["maDon"] = donVl.ToString(), ["sdt"] = sdt });
        Eq($"/DonHang/XemDon/{donVl}", traDonVl.Headers.Location?.ToString());
        int donOn = await DatDon(vangLai, "/TaiKhoan/DangKy", "Online");
        var linkThanhToan = $"href=\"/DatHang/ThanhToanOnline/{donOn}\"";
        True((await GetHtml(vangLai, $"/DonHang/XemDon/{donVl}")).Contains("#" + donVl));
        True((await GetHtml(vangLai, $"/DonHang/XemDon/{donOn}")).Contains(linkThanhToan));
        var congThanhToan = await GetHtml(vangLai, $"/DatHang/ThanhToanOnline/{donOn}");
        True(congThanhToan.Contains($"formaction=\"/DatHang/DoiSangCOD/{donOn}\""));
        True((await GetHtml(vangLai, $"/DatHang/ThanhCong/{donOn}")).Contains(linkThanhToan));
        True(!(await GetHtml(traCuu, $"/DonHang/XemDon/{donOn}")).Contains(linkThanhToan));
        using var thanhToanQuaTraCuu = await traCuu.GetAsync($"/DatHang/ThanhToanOnline/{donOn}");
        Eq(HttpStatusCode.NotFound, thanhToanQuaTraCuu.StatusCode);

        // Đơn đã hủy không thể tiếp tục thanh toán.
        True(new DonHangOnlineRepository().HuyDon(donOn, hoaDon.LayTheoMa(donOn)!.MaKH!.Value));
        using var tt = await GuiForm(vangLai, "/TaiKhoan/DangKy", $"/DatHang/ThanhToanOnline/{donOn}", new());
        Eq(HttpStatusCode.Redirect, tt.StatusCode);
        var sau = await GetHtml(vangLai, tt.Headers.Location!.ToString());
        True(!sau.Contains(linkThanhToan));
        sau = System.Net.WebUtility.HtmlDecode(sau);
        True(!sau.Contains("Thanh toán online (giả lập) thành công"));
        True(sau.Contains("không thể thanh toán"));

        // Thanh toán online giả lập: trả 1 lần -> DaThanhToan=1, mất nút, trả lần 2 báo đã thanh toán, GET về ThanhCong, khách không tự hủy được.
        Eq(0, Dem("SELECT CAST(DaThanhToan AS int) FROM HoaDon WHERE MaHD=" + donTk));
        using var tra1 = await GuiForm(taiKhoan, "/TaiKhoan/HoSo", $"/DatHang/ThanhToanOnline/{donTk}", new());
        Eq(HttpStatusCode.Redirect, tra1.StatusCode);
        var daTra = System.Net.WebUtility.HtmlDecode(await GetHtml(taiKhoan, tra1.Headers.Location!.ToString()));
        True(daTra.Contains("Thanh toán online (giả lập) thành công") && daTra.Contains("Đã thanh toán (giả lập)"));
        True(!daTra.Contains(linkThanhToanTk));
        var hdDaTra = hoaDon.LayTheoMa(donTk)!;
        True(hdDaTra.DaThanhToan && hdDaTra.NgayThanhToan != null);
        True(!(await GetHtml(taiKhoan, $"/DonHang/ChiTiet/{donTk}")).Contains(linkThanhToanTk));
        using var tra2 = await GuiForm(taiKhoan, "/TaiKhoan/HoSo", $"/DatHang/ThanhToanOnline/{donTk}", new());
        Eq(HttpStatusCode.Redirect, tra2.StatusCode);
        True(System.Net.WebUtility.HtmlDecode(await GetHtml(taiKhoan, tra2.Headers.Location!.ToString())).Contains("Đơn này đã được thanh toán."));
        using var congLai = await taiKhoan.GetAsync($"/DatHang/ThanhToanOnline/{donTk}");
        Eq(HttpStatusCode.Redirect, congLai.StatusCode);
        True(congLai.Headers.Location!.ToString().Contains("/DatHang/ThanhCong/"));
        using var huyDaTra = await GuiForm(taiKhoan, $"/DonHang/ChiTiet/{donTk}", $"/DonHang/Huy/{donTk}", new());
        Eq(HttpStatusCode.Redirect, huyDaTra.StatusCode);
        True(System.Net.WebUtility.HtmlDecode(await GetHtml(taiKhoan, huyDaTra.Headers.Location!.ToString())).Contains("Đơn đã thanh toán online, vui lòng liên hệ cửa hàng"));
        Eq("Chờ xác nhận", hoaDon.LayTheoMa(donTk)!.TrangThai);
        True(!new DonHangOnlineRepository().HuyDon(donTk, hdDaTra.MaKH!.Value));
        True(!new DonHangOnlineRepository().XacNhanThanhToanOnline(donTk, hdDaTra.MaKH!.Value));
    }
}
