using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using BadmintonShop.Web.Infrastructure;
using BadmintonShop.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using BadmintonShop.Web.Services;

namespace BadmintonShop.Web.Controllers;

/// <summary>Lich su mua hang, theo doi trang thai, huy don (SV3). Khach chi thay don cua chinh minh.</summary>
[Authorize]
public class DonHangController : Controller
{
    private readonly DonHangOnlineRepository _donHang = new();
    private readonly KhachHangRepository _khachHang = new();
    private readonly OtpService _otpService;

    public DonHangController(OtpService otpService) => _otpService = otpService;

    private const int GiayChoGuiLai = 60;
    private static string OtpKhoa(string sdt) => "tracuu:" + sdt;

    // TV1: sinh OTP moi cho SDT tra cuu, luu ma demo + thoi diem gui trong session
    private void PhatOtp(string so)
    {
        var s = HttpContext.Session;
        s.SetString(PhienXemDon.OtpDemoKey, _otpService.TaoOtp(OtpKhoa(so)));
        s.SetString(PhienXemDon.GuiLucKey, DateTime.UtcNow.Ticks.ToString());
    }

    // TV1: so giay con phai cho truoc khi duoc gui lai OTP (0 = duoc gui)
    private int GiayConChoGuiLai()
    {
        if (!long.TryParse(HttpContext.Session.GetString(PhienXemDon.GuiLucKey), out var ticks)) return 0;
        var da = DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc);
        return Math.Max(0, (int)Math.Ceiling(GiayChoGuiLai - da.TotalSeconds));
    }

    private void NapDuLieuOtp()
    {
        ViewData["OtpDemo"] = HttpContext.Session.GetString(PhienXemDon.OtpDemoKey);
        ViewData["GiayCho"] = GiayConChoGuiLai();
    }

    private int MaKH => User.LayMaKH() ?? 0;

    // Tra cuu don cho khach chua dang nhap (CO-01): chi xem DUNG don da tra cuu, khong lo lich su cua SDT
    private const int SoLanSaiToiDa = 5;
    private static readonly TimeSpan ThoiGianKhoa = TimeSpan.FromMinutes(15);
    private const string LoiChung = "Không tìm thấy đơn hàng với thông tin đã nhập.";

    // TV1: trang tra cuu don bang ma don + SDT, hoac chi SDT + OTP (khong can dang nhap)
    [HttpGet, AllowAnonymous]
    public IActionResult TraCuu() => View(new TraCuuDonViewModel());

    // TV1: chi co SDT -> chuyen sang nhap OTP; co ca ma don + SDT -> kiem khop thi luu quyen xem DUNG don do trong session; sai qua 5 lan khoa 15 phut
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public IActionResult TraCuu(string? maDon, string? sdt)
    {
        var vm = new TraCuuDonViewModel { MaDon = maDon ?? "", SDT = sdt ?? "" };
        var s = HttpContext.Session;

        var conKhoa = PhutConKhoa();
        if (conKhoa > 0)
        {
            vm.Loi = $"Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau {conKhoa} phút.";
            return View(vm);
        }
        if (string.IsNullOrWhiteSpace(sdt))
        {
            vm.Loi = "Vui lòng nhập số điện thoại đặt hàng.";
            return View(vm);
        }

        var so = KhachHangRepository.ChuanHoaSdtTraCuu(sdt);   // SE-04: SDT cũ không chuẩn vẫn tra được theo dãy chữ số

        // Chi nhap SDT -> xac thuc OTP roi xem danh sach don cua SDT do
        if (string.IsNullOrWhiteSpace(maDon))
        {
            if (so == null)
            {
                vm.Loi = "Số điện thoại không hợp lệ.";
                return View(vm);
            }
            s.SetString(PhienXemDon.SdtChoOtpKey, so);
            PhatOtp(so);
            return RedirectToAction(nameof(NhapOtp));
        }

        int? maKH = null;
        if (int.TryParse(maDon.Trim().TrimStart('#'), out var maHD) && maHD > 0 && so != null)
            maKH = _donHang.TraCuuMaKHTheoSDT(maHD, so);

        if (maKH == null)
        {
            var sai = (s.GetInt32(PhienXemDon.SoLanSaiKey) ?? 0) + 1;
            if (sai >= SoLanSaiToiDa)
            {
                s.Remove(PhienXemDon.SoLanSaiKey);
                s.SetString(PhienXemDon.KhoaDenKey, DateTime.UtcNow.Add(ThoiGianKhoa).Ticks.ToString());
                vm.Loi = $"Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau {(int)ThoiGianKhoa.TotalMinutes} phút.";
            }
            else
            {
                s.SetInt32(PhienXemDon.SoLanSaiKey, sai);
                vm.Loi = LoiChung + " Nếu đơn đặt bằng tài khoản, hãy đăng nhập để xem.";
            }
            return View(vm);
        }

        s.SetInt32(PhienXemDon.TraCuuHDKey, maHD);
        s.SetInt32(PhienXemDon.TraCuuKHKey, maKH.Value);
        return RedirectToAction(nameof(XemDon), new { id = maHD });
    }

    // TV1: trang nhap OTP gui toi SDT (DEMO: chua gui SMS that)
    [HttpGet, AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult NhapOtp()
    {
        var so = HttpContext.Session.GetString(PhienXemDon.SdtChoOtpKey);
        if (so == null) return RedirectToAction(nameof(TraCuu));
        if (HttpContext.Session.GetString(PhienXemDon.OtpDemoKey) == null) PhatOtp(so);
        NapDuLieuOtp();
        return View(new TraCuuDonViewModel { SDT = DinhDang.CheSDT(so) });
    }

    // TV1: xac nhan OTP that (5 phut, toi da 5 lan sai) -> dung thi cho xem danh sach don cua SDT trong phien nay
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult NhapOtp(string? otp)
    {
        var s = HttpContext.Session;
        var so = s.GetString(PhienXemDon.SdtChoOtpKey);
        if (so == null) return RedirectToAction(nameof(TraCuu));

        otp = otp?.Trim() ?? "";
        NapDuLieuOtp();
        if (otp.Length != 6 || !otp.All(char.IsDigit))
            return View(new TraCuuDonViewModel { SDT = DinhDang.CheSDT(so), Loi = "Mã OTP gồm 6 chữ số." });

        if (!_otpService.XacThucOtp(OtpKhoa(so), otp))
            return View(new TraCuuDonViewModel { SDT = DinhDang.CheSDT(so), Loi = "Mã OTP không chính xác, đã hết hạn hoặc vượt quá số lần thử. Hãy kiểm tra lại hoặc gửi lại mã mới." });

        s.Remove(PhienXemDon.SdtChoOtpKey);
        s.Remove(PhienXemDon.OtpDemoKey);
        s.Remove(PhienXemDon.GuiLucKey);
        s.SetString(PhienXemDon.SdtDaXacThucKey, so);
        return RedirectToAction(nameof(DanhSachTraCuu));
    }

    // TV1: gui lai OTP, chi sau 60 giay ke tu lan gui truoc (kiem o server)
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public IActionResult GuiLaiOtp()
    {
        var so = HttpContext.Session.GetString(PhienXemDon.SdtChoOtpKey);
        if (so == null) return RedirectToAction(nameof(TraCuu));

        var cho = GiayConChoGuiLai();
        if (cho > 0) TempData["OtpLoi"] = $"Vui lòng đợi {cho} giây nữa để gửi lại mã.";
        else
        {
            PhatOtp(so);
            TempData["OtpThongBao"] = "Đã gửi mã OTP mới. Mã cũ không còn hiệu lực.";
        }
        return RedirectToAction(nameof(NhapOtp));
    }

    // TV1: danh sach don cua SDT da xac thuc OTP trong phien nay
    [HttpGet, AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult DanhSachTraCuu()
    {
        var so = HttpContext.Session.GetString(PhienXemDon.SdtDaXacThucKey);
        if (so == null) return RedirectToAction(nameof(TraCuu));
        ViewData["SDTChe"] = DinhDang.CheSDT(so);
        return View(_donHang.LayDonTheoSDT(so));
    }

    // TV1: Hiển thị đơn tra cứu hoặc đơn vãng lai và kiểm tra quyền thanh toán
    [HttpGet, AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult XemDon(int id)
    {
        var s = HttpContext.Session;
        int maKH;
        var sdtXacThuc = s.GetString(PhienXemDon.SdtDaXacThucKey);
        if (s.GetInt32(PhienXemDon.TraCuuHDKey) == id) maKH = s.GetInt32(PhienXemDon.TraCuuKHKey) ?? 0;
        // đơn vãng lai vừa đặt trong phiên vẫn xem được dù sau đó khách tra cứu đơn khác (2 ô quyền riêng)
        else if (s.GetInt32(PhienXemDon.GuestHDKey) == id) maKH = s.GetInt32(PhienXemDon.GuestKHKey) ?? 0;
        else if (sdtXacThuc != null && _donHang.TraCuuMaKHTheoSDT(id, sdtXacThuc) is int kh)
        {
            maKH = kh;
            ViewData["TuDanhSach"] = true;
        }
        else return RedirectToAction(nameof(TraCuu));

        var hd = _donHang.LayDonCuaKhach(id, maKH);
        if (hd == null) return RedirectToAction(nameof(TraCuu));
        ViewData["TraCuu"] = true;
        ViewData["SDTChe"] = DinhDang.CheSDT(_khachHang.LayTheoMa(maKH)?.SDT);
        return View("ChiTiet", new ChiTietDonViewModel
        {
            Don = hd,
            Dong = _donHang.LayChiTietHienThi(id, maKH),
            CoTheThanhToan = DatHangController.DonThanhToanDuoc(hd, HttpContext)
        });
    }

    // TV1: so phut con bi khoa tra cuu trong phien nay (0 = khong khoa)
    private int PhutConKhoa()
    {
        if (!long.TryParse(HttpContext.Session.GetString(PhienXemDon.KhoaDenKey), out var ticks)) return 0;
        var con = new DateTime(ticks, DateTimeKind.Utc) - DateTime.UtcNow;
        if (con <= TimeSpan.Zero) { HttpContext.Session.Remove(PhienXemDon.KhoaDenKey); return 0; }
        return (int)Math.Ceiling(con.TotalMinutes);
    }

    // TV3: danh sach don cua toi
    public IActionResult Index() => View(_donHang.LayLichSu(MaKH));

    // TV3: chi tiet + trang thai 1 don
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ChiTiet(int id)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKH);
        if (hd == null) return NotFound();
        return View(new ChiTietDonViewModel
        {
            Don = hd,
            Dong = _donHang.LayChiTietHienThi(id, MaKH),
            CoTheThanhToan = DatHangController.DonThanhToanDuoc(hd, HttpContext)
        });
    }

    // TV1: Hiển thị chi tiết đơn trong danh sách và kiểm tra quyền thanh toán
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ChiTietDong(int id)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKH);
        if (hd == null) return NotFound();
        ViewData["Nhung"] = true;
        return PartialView("ChiTiet", new ChiTietDonViewModel
        {
            Don = hd,
            Dong = _donHang.LayChiTietHienThi(id, MaKH),
            CoTheThanhToan = DatHangController.DonThanhToanDuoc(hd, HttpContext)
        });
    }

    // TV3: khach huy don khi con "Cho xac nhan"
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Huy(int id, bool veDanhSach = false)
    {
        try
        {
            if (_donHang.HuyDon(id, MaKH)) TempData["ThongBao"] = "Đã hủy đơn hàng. Hàng được hoàn lại kho.";
            else TempData["Loi"] = "Không thể hủy: đơn đã được xác nhận hoặc không tồn tại.";
        }
        catch (SqlException ex)
        {
            TempData["Loi"] = LoiCsdl.ThongBao(ex);
        }
        // Huy tu panel main-sub o man hinh danh sach thi quay lai danh sach, khong nhay sang trang chi tiet
        return veDanhSach ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(ChiTiet), new { id });
    }
}
