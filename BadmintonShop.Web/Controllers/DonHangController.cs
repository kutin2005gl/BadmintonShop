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

    // TV1: Tính số giây còn lại trước khi được gửi lại OTP
    private int GiayConChoGuiLai(string guiLucKey = PhienXemDon.GuiLucKey)
    {
        if (!long.TryParse(HttpContext.Session.GetString(guiLucKey), out var ticks)) return 0;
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

    // TV1: Tính số phút còn bị khóa và xóa khóa khi hết hạn
    private int PhutConKhoa(string khoaDenKey = PhienXemDon.KhoaDenKey)
    {
        if (!long.TryParse(HttpContext.Session.GetString(khoaDenKey), out var ticks)) return 0;
        var con = new DateTime(ticks, DateTimeKind.Utc) - DateTime.UtcNow;
        if (con <= TimeSpan.Zero) { HttpContext.Session.Remove(khoaDenKey); return 0; }
        return (int)Math.Ceiling(con.TotalMinutes);
    }

    // TV3: danh sach don cua toi
    public IActionResult Index()
    {
        ViewData["CoSdtLienKet"] = SdtHoSoLienKet() != null;
        return View(_donHang.LayLichSu(MaKH));
    }

    // TV1: Lấy số điện thoại hợp lệ từ hồ sơ tài khoản đang hoạt động
    private string? SdtHoSoLienKet()
    {
        var kh = _khachHang.LayTheoMa(MaKH);
        return kh is { TrangThai: true } && !KhachHangRepository.LaEmailVangLai(kh.Email)
            ? KhachHangRepository.ChuanHoaSDT(kh.SDT)
            : null;
    }

    // TV1: Tạo khóa OTP liên kết theo phiên, tài khoản và số điện thoại
    private string KhoaOtpLienKet(string so) => $"lienket:{HttpContext.Session.Id}:{MaKH}:{so}";

    // TV1: Phát hoặc gửi lại OTP liên kết cho số điện thoại đang lưu trong hồ sơ
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult BatDauLienKet()
    {
        var so = SdtHoSoLienKet();
        if (so == null)
        {
            PhienXemDon.XoaOtpLienKet(HttpContext.Session);
            TempData["Loi"] = "Vui lòng bổ sung số điện thoại hợp lệ trong hồ sơ trước khi liên kết đơn.";
            return RedirectToAction(nameof(Index));
        }

        var conKhoa = PhutConKhoa(PhienXemDon.LienKetKhoaDenKey);
        if (conKhoa > 0)
        {
            TempData["Loi"] = $"Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau {conKhoa} phút.";
            return RedirectToAction(nameof(Index));
        }

        var s = HttpContext.Session;
        if (s.GetString(PhienXemDon.LienKetSdtKey) == so &&
            s.GetInt32(PhienXemDon.LienKetMaKHKey) == MaKH)
        {
            var cho = GiayConChoGuiLai(PhienXemDon.LienKetGuiLucKey);
            if (cho > 0)
            {
                TempData["LienKetOtpLoi"] = $"Vui lòng đợi {cho} giây nữa để gửi lại mã.";
                return RedirectToAction(nameof(NhapOtpLienKet));
            }
            TempData["LienKetOtpThongBao"] = "Đã gửi mã OTP mới. Mã cũ không còn hiệu lực.";
        }

        s.SetInt32(PhienXemDon.LienKetMaKHKey, MaKH);
        s.SetString(PhienXemDon.LienKetSdtKey, so);
        s.SetString(PhienXemDon.LienKetOtpDemoKey, _otpService.TaoOtp(KhoaOtpLienKet(so)));
        s.SetString(PhienXemDon.LienKetGuiLucKey, DateTime.UtcNow.Ticks.ToString());
        return RedirectToAction(nameof(NhapOtpLienKet));
    }

    // TV1: Kiểm tra tài khoản và số điện thoại còn khớp khi mở hoặc xác nhận OTP
    private string? SdtDangLienKet()
    {
        var s = HttpContext.Session;
        var so = s.GetString(PhienXemDon.LienKetSdtKey);
        if (so == null) return null;
        if (s.GetInt32(PhienXemDon.LienKetMaKHKey) == MaKH && SdtHoSoLienKet() == so) return so;

        PhienXemDon.XoaOtpLienKet(s);
        TempData["Loi"] = "Thông tin hồ sơ đã thay đổi. Vui lòng bắt đầu liên kết lại.";
        return null;
    }

    // TV1: Hiển thị mã OTP demo liên kết hoặc thời gian còn bị khóa
    private IActionResult HienThiOtpLienKet(string so, string? loi = null)
    {
        var conKhoa = PhutConKhoa(PhienXemDon.LienKetKhoaDenKey);
        ViewData["LienKet"] = true;
        ViewData["LienKetBiKhoa"] = conKhoa > 0;
        ViewData["GiayCho"] = GiayConChoGuiLai(PhienXemDon.LienKetGuiLucKey);
        ViewData["OtpDemo"] = conKhoa > 0 ? null : HttpContext.Session.GetString(PhienXemDon.LienKetOtpDemoKey);
        return View(nameof(NhapOtp), new TraCuuDonViewModel
        {
            SDT = DinhDang.CheSDT(so),
            Loi = conKhoa > 0 ? $"Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau {conKhoa} phút." : loi
        });
    }

    // TV1: Mở trang nhập OTP liên kết của phiên đang đăng nhập
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult NhapOtpLienKet()
    {
        var so = SdtDangLienKet();
        return so == null ? RedirectToAction(nameof(Index)) : HienThiOtpLienKet(so);
    }

    // TV1: Xác nhận OTP rồi chuyển đơn vãng lai vào tài khoản hiện tại
    [HttpPost, ValidateAntiForgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult NhapOtpLienKet(string? otp)
    {
        var so = SdtDangLienKet();
        if (so == null) return RedirectToAction(nameof(Index));
        if (PhutConKhoa(PhienXemDon.LienKetKhoaDenKey) > 0) return HienThiOtpLienKet(so);

        otp = otp?.Trim() ?? "";
        if (otp.Length != 6 || !otp.All(char.IsDigit))
            return HienThiOtpLienKet(so, "Mã OTP gồm 6 chữ số.");

        var s = HttpContext.Session;
        if (!_otpService.XacThucOtp(KhoaOtpLienKet(so), otp))
        {
            var sai = (s.GetInt32(PhienXemDon.LienKetSoLanSaiKey) ?? 0) + 1;
            if (sai >= SoLanSaiToiDa)
            {
                s.Remove(PhienXemDon.LienKetSoLanSaiKey);
                s.Remove(PhienXemDon.LienKetOtpDemoKey);
                s.SetString(PhienXemDon.LienKetKhoaDenKey, DateTime.UtcNow.Add(ThoiGianKhoa).Ticks.ToString());
            }
            else s.SetInt32(PhienXemDon.LienKetSoLanSaiKey, sai);
            return HienThiOtpLienKet(so, "Mã OTP không chính xác hoặc đã hết hạn. Hãy kiểm tra lại hoặc gửi lại mã mới.");
        }

        PhienXemDon.XoaOtpLienKet(s);
        s.Remove(PhienXemDon.LienKetSoLanSaiKey);
        try
        {
            var soDon = _donHang.LienKetDonVangLai(MaKH, so);
            TempData["ThongBao"] = soDon > 0
                ? $"Đã liên kết {soDon} đơn vào tài khoản"
                : "Không tìm thấy đơn nào mua bằng số điện thoại này";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Loi"] = ex.Message;
        }
        catch (SqlException ex)
        {
            TempData["Loi"] = LoiCsdl.ThongBao(ex);
        }
        return RedirectToAction(nameof(Index));
    }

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
            else if (_donHang.LayDonCuaKhach(id, MaKH) is { DaThanhToan: true, TrangThai: "Chờ xác nhận" })
                TempData["Loi"] = "Đơn đã thanh toán online, vui lòng liên hệ cửa hàng để được hỗ trợ hủy/hoàn tiền.";
            else TempData["Loi"] ="Không thể hủy: đơn đã được xác nhận hoặc không tồn tại.";
        }
        catch (SqlException ex)
        {
            TempData["Loi"] = LoiCsdl.ThongBao(ex);
        }
        // Huy tu panel main-sub o man hinh danh sach thi quay lai danh sach, khong nhay sang trang chi tiet
        return veDanhSach ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(ChiTiet), new { id });
    }
}
