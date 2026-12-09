using BadmintonShop.Web.Services;
using Microsoft.AspNetCore.Http;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using BadmintonShop.Web.Infrastructure;
using BadmintonShop.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BadmintonShop.Web.Controllers;

public class TaiKhoanController : Controller
{
    private readonly KhachHangRepository _khachHangRepository = new();
    private readonly OtpService _otpService;
    private readonly IWebHostEnvironment _environment;

    public TaiKhoanController(
        OtpService otpService,
        IWebHostEnvironment environment)
    {
        _otpService = otpService;
        _environment = environment;
    }

    // GET: /TaiKhoan/DangNhap
    [HttpGet]
    [AllowAnonymous]
    public IActionResult DangNhap(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        ViewData["ReturnUrl"] = returnUrl;
        return View(new DangNhapViewModel());
    }

    // TV1: SEC-01 POST dang nhap: gioi han theo IP, sai 5 lan lien tiep thi tam khoa tai khoan 15 phut (thong bao tieng Viet)
    // POST: /TaiKhoan/DangNhap
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(BaoMatWeb.ChinhSachXacThuc)]
    public async Task<IActionResult> DangNhap(
        DangNhapViewModel model,
        string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
            return View(model);

        var ketQua = _khachHangRepository.DangNhap(
            model.Email,
            model.MatKhau,
            out var khachHang,
            out var khoaDenUtc
        );

        if (ketQua == KetQuaDangNhap.TamKhoa)
        {
            ModelState.AddModelError(
                string.Empty,
                ChinhSachKhoaDangNhap.ThongBaoKhoa(khoaDenUtc)
            );
            return View(model);
        }

        if (ketQua == KetQuaDangNhap.BiKhoa)
        {
            ModelState.AddModelError(
                string.Empty,
                "Tài khoản của bạn đã bị khóa."
            );
            return View(model);
        }

        if (ketQua != KetQuaDangNhap.ThanhCong ||
            khachHang == null)
        {
            ModelState.AddModelError(
                string.Empty,
                "Email hoặc mật khẩu không chính xác."
            );
            return View(model);
        }

        await HttpContext.DangNhapKhachHangAsync(
            khachHang,
            model.GhiNho
        );
        PhienXemDon.XoaQuyen(HttpContext.Session);   // het quyen xem don vang lai cua phien truoc

        if (!string.IsNullOrEmpty(returnUrl) &&
            Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    // TV1: đăng xuất khách hàng, xóa giỏ hàng + voucher + quyền xem đơn vãng lai trong Session (giữ bộ đếm khóa chống dò)
    // POST: /TaiKhoan/DangXuat
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DangXuat()
    {
        await HttpContext.DangXuatKhachHangAsync();
        // LOG-07: máy dùng chung — xóa giỏ, voucher và quyền xem đơn vãng lai; KHÔNG Clear cả phiên để giữ bộ đếm chống dò tra cứu.
        // Rủi ro chấp nhận: tab khác ghi phiên đúng lúc đăng xuất có thể ghi lại khóa cũ (race rất hẹp).
        HttpContext.Session.XoaGio();
        PhienXemDon.XoaQuyen(HttpContext.Session);
        return RedirectToAction("Index", "Home");
    }

    // GET: /TaiKhoan/DangKy
    [HttpGet]
    [AllowAnonymous]
    public IActionResult DangKy()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new DangKyViewModel());
    }

    // TV1: kiem tra do manh mat khau dung chung, them loi ModelState vao truong chi dinh neu yeu
    private bool KiemTraDoManhMatKhau(string matKhau, string tenTruong)
    {
        if (MatKhauHelper.LaMatKhauManh(matKhau))
            return true;

        ModelState.AddModelError(
            tenTruong,
            "Mật khẩu phải có ít nhất 8 ký tự, gồm chữ hoa, chữ thường và chữ số.");
        return false;
    }

    // SEC-03: thong bao CHUNG khi email / SDT da co tai khoan, khong cho biet cai nao (chong do tai khoan)
    private const string ThongBaoDangKyTrung =
        "Không thể đăng ký bằng thông tin này. Nếu bạn đã có tài khoản, hãy đăng nhập hoặc dùng \"Quên mật khẩu\"; nếu chưa, hãy kiểm tra lại email và số điện thoại.";

    // POST: /TaiKhoan/DangKy
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(BaoMatWeb.ChinhSachXacThuc)]
    // TV1: SEC-05 tao tai khoan rieng, chi kiem trung SDT giua cac tai khoan that
    public async Task<IActionResult> DangKy(DangKyViewModel model)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        var diaChi = DiaChiNhap.KiemTraHoSo(model.DiaChi, model.PhuongXa, model.TinhThanh, ModelState, nameof(model.DiaChi));
        if (!ModelState.IsValid)
            return View(model);

        if (!KiemTraDoManhMatKhau(model.MatKhau, nameof(model.MatKhau)))
            return View(model);

        if (KhachHangRepository.LaEmailVangLai(model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "Email không hợp lệ.");
            return View(model);
        }

        if (_khachHangRepository.EmailDaTonTai(model.Email))
        {
            ModelState.AddModelError(string.Empty, ThongBaoDangKyTrung);

            return View(model);
        }

        if (_khachHangRepository.SdtDaTonTai(model.SDT))
        {
            ModelState.AddModelError(string.Empty, ThongBaoDangKyTrung);
            return View(model);
        }

        var khachHangMoi = new KhachHang
        {
            HoTen = model.HoTen,
            Email = model.Email,
            // TV1: luu SDT dang chuan 0xxxxxxxxx de khop voi khach vang lai / tra cuu don
            // SDT đã qua [SoDienThoaiVN] nên chuẩn hóa không thể thất bại; để trống thì lưu null
            SDT = KhachHangRepository.ChuanHoaSDT(model.SDT),
            DiaChi = diaChi
        };

        try
        {
            int maKH = _khachHangRepository.DangKy(
                khachHangMoi,
                model.MatKhau
            );

            var khachHang = _khachHangRepository.LayTheoMa(maKH);

            if (khachHang == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lấy thông tin tài khoản vừa đăng ký."
                );

                return View(model);
            }

            await HttpContext.DangNhapKhachHangAsync(
                khachHang,
                false
            );
            PhienXemDon.XoaQuyen(HttpContext.Session);

            return RedirectToAction("Index", "Home");
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể hoàn tất đăng ký. Vui lòng kiểm tra thông tin hoặc thử lại."
            );

            return View(model);
        }
    }

    // GET: /TaiKhoan/HoSo
    [HttpGet]
    [Authorize]
    public IActionResult HoSo()
    {
        var maKH = User.LayMaKH();

        if (maKH == null)
            return Challenge();

        var khachHang = _khachHangRepository.LayTheoMa(maKH.Value);

        if (khachHang == null || !khachHang.TrangThai)
            return NotFound();

        var model = new HoSoViewModel
        {
            HoTen = khachHang.HoTen,
            Email = khachHang.Email,
            SDT = khachHang.SDT,
            DiaChi = khachHang.DiaChi
        };

        return View(model);
    }

    // POST: /TaiKhoan/HoSo
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    // TV1: SEC-05 cap nhat ho so va chi kiem trung SDT voi tai khoan that khac
    public IActionResult HoSo(HoSoViewModel model)
    {
        var maKH = User.LayMaKH();

        if (maKH == null)
            return Challenge();

        var khachHang = _khachHangRepository.LayTheoMa(maKH.Value);

        if (khachHang == null || !khachHang.TrangThai)
            return NotFound();

        // Email luôn lấy từ database, không tin dữ liệu gửi từ trình duyệt.
        model.Email = khachHang.Email;

        var diaChi = DiaChiNhap.KiemTraHoSo(model.DiaChi, model.PhuongXa, model.TinhThanh, ModelState, nameof(model.DiaChi));
        if (!ModelState.IsValid)
            return View(model);

        // SEC-05: lưu SĐT dạng chuẩn và chỉ kiểm trùng với tài khoản thật khác
        var sdtChuan = KhachHangRepository.ChuanHoaSDT(model.SDT);
        if (sdtChuan != null && _khachHangRepository.SdtThuocKhachKhac(sdtChuan, maKH.Value))
        {
            ModelState.AddModelError(nameof(model.SDT), "Số điện thoại này đã được tài khoản khác sử dụng.");
            return View(model);
        }
        model.SDT = sdtChuan;

        var thanhCong = _khachHangRepository.CapNhatHoSo(
            maKH.Value,
            model.HoTen,
            model.SDT,
            diaChi
        );

        if (!thanhCong)
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể cập nhật hồ sơ. Vui lòng thử lại."
            );

            return View(model);
        }

        TempData["ThongBao"] = "Cập nhật hồ sơ thành công!";

        return RedirectToAction(nameof(HoSo));
    }


    // GET: /TaiKhoan/DoiMatKhau
    [HttpGet]
    [Authorize]
    public IActionResult DoiMatKhau()
    {
        return View(new DoiMatKhauViewModel());
    }

    // TV1: SEC-06 doi mat khau: DauBaoMat doi nen moi cookie cu het hieu luc, rieng phien dang doi duoc cap lai cookie moi de khong bi dang xuat
    // POST: /TaiKhoan/DoiMatKhau
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(BaoMatWeb.ChinhSachXacThuc)]
    public async Task<IActionResult> DoiMatKhau(DoiMatKhauViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        if (!KiemTraDoManhMatKhau(model.MatKhauMoi, nameof(model.MatKhauMoi)))
            return View(model);

        var maKH = User.LayMaKH();

        if (maKH == null)
            return Challenge();

        var khachHang = _khachHangRepository.LayTheoMa(maKH.Value);

        if (khachHang == null || !khachHang.TrangThai)
            return NotFound();

        // Kiem tra mat khau hien tai bang BCrypt
        if (!MatKhauHelper.KiemTra(
                model.MatKhauHienTai,
                khachHang.MatKhau))
        {
            ModelState.AddModelError(
                nameof(model.MatKhauHienTai),
                "Mật khẩu hiện tại không chính xác."
            );

            return View(model);
        }

        // Khong cho dat mat khau moi trung mat khau cu
        if (MatKhauHelper.KiemTra(
                model.MatKhauMoi,
                khachHang.MatKhau))
        {
            ModelState.AddModelError(
                nameof(model.MatKhauMoi),
                "Mật khẩu mới phải khác mật khẩu hiện tại."
            );

            return View(model);
        }

        // DatMatKhau da bam BCrypt trong Repository
        var thanhCong = _khachHangRepository.DatMatKhau(
            maKH.Value,
            model.MatKhauMoi,
            out var dauBaoMatMoi
        );

        if (!thanhCong)
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể đổi mật khẩu. Vui lòng thử lại."
            );

            return View(model);
        }

        // cap lai cookie cho CHINH phien nay voi dau bao mat moi (giu nguyen "ghi nho dang nhap")
        var phienHienTai = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        // cookie mang DauBaoMat do chinh lan ghi o tren tao ra (khong doc lai CSDL)
        khachHang.DauBaoMat = dauBaoMatMoi;
        await HttpContext.DangNhapKhachHangAsync(khachHang, phienHienTai.Properties?.IsPersistent ?? false);

        TempData["ThongBao"] = "Đổi mật khẩu thành công! Các thiết bị khác đang đăng nhập đã bị đăng xuất.";

        return RedirectToAction(nameof(DoiMatKhau));
    }


    // GET: /TaiKhoan/QuenMatKhau
    [HttpGet]
    [AllowAnonymous]
    public IActionResult QuenMatKhau()
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        return View(new QuenMatKhauViewModel());
    }

    // POST: /TaiKhoan/QuenMatKhau
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(BaoMatWeb.ChinhSachXacThuc)]
    // TV1: phat OTP khoi phuc cho tai khoan that dang hoat dong, giu phan hoi chung theo SEC-03
    public IActionResult QuenMatKhau(QuenMatKhauViewModel model)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        if (!ModelState.IsValid)
            return View(model);

        var email = model.Email.Trim().ToLowerInvariant();
        var khachHang = _khachHangRepository.LayTheoEmail(email);

        // Chi luu OTP cua tai khoan that dang hoat dong; cac truong hop con lai hien ma gia.
        var otp = khachHang is { TrangThai: true } && !KhachHangRepository.LaEmailVangLai(khachHang.Email)
            ? _otpService.TaoOtp(email)
            : System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");

        // Luu email vao session de su dung o cac buoc sau
        HttpContext.Session.SetString("QuenMK_Email", email);
        HttpContext.Session.Remove("QuenMK_DaXacThuc");

        // Chi hien OTP tren website trong moi truong Development
        TempData["OtpDemo"] = otp;

        return RedirectToAction(nameof(XacThucOtp));
    }

    // GET: /TaiKhoan/XacThucOtp
    [HttpGet]
    [AllowAnonymous]
    public IActionResult XacThucOtp()
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        if (string.IsNullOrEmpty(
            HttpContext.Session.GetString("QuenMK_Email")))
        {
            return RedirectToAction(nameof(QuenMatKhau));
        }

        return View(new XacThucOtpViewModel());
    }

    // TV1: kiem tra OTP quen mat khau (gioi han theo IP, OtpService khoa sau 5 lan sai)
    // POST: /TaiKhoan/XacThucOtp
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(BaoMatWeb.ChinhSachXacThuc)]
    public IActionResult XacThucOtp(XacThucOtpViewModel model)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var email = HttpContext.Session.GetString("QuenMK_Email");

        if (string.IsNullOrEmpty(email))
            return RedirectToAction(nameof(QuenMatKhau));

        if (!ModelState.IsValid)
            return View(model);

        var hopLe = _otpService.XacThucOtp(
            email,
            model.MaOtp
        );

        if (!hopLe)
        {
            ModelState.AddModelError(
                nameof(model.MaOtp),
                "OTP không chính xác, đã hết hạn hoặc vượt quá số lần thử."
            );

            return View(model);
        }

        // Danh dau phien da xac minh OTP
        HttpContext.Session.SetString(
            "QuenMK_DaXacThuc",
            "true"
        );

        return RedirectToAction(nameof(DatLaiMatKhau));
    }

    // GET: /TaiKhoan/DatLaiMatKhau
    [HttpGet]
    [AllowAnonymous]
    public IActionResult DatLaiMatKhau()
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var email = HttpContext.Session.GetString("QuenMK_Email");
        var daXacThuc = HttpContext.Session.GetString(
            "QuenMK_DaXacThuc"
        );

        if (string.IsNullOrEmpty(email) || daXacThuc != "true")
            return RedirectToAction(nameof(QuenMatKhau));

        return View(new DatLaiMatKhauViewModel());
    }

    // POST: /TaiKhoan/DatLaiMatKhau
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(BaoMatWeb.ChinhSachXacThuc)]
    // TV1: dat lai mat khau tai khoan that sau khi xac thuc OTP, doi DauBaoMat de huy cookie cu
    public IActionResult DatLaiMatKhau(DatLaiMatKhauViewModel model)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var email = HttpContext.Session.GetString("QuenMK_Email");
        var daXacThuc = HttpContext.Session.GetString(
            "QuenMK_DaXacThuc"
        );

        if (string.IsNullOrEmpty(email) || daXacThuc != "true")
            return RedirectToAction(nameof(QuenMatKhau));

        if (!ModelState.IsValid)
            return View(model);

        if (!KiemTraDoManhMatKhau(model.MatKhauMoi, nameof(model.MatKhauMoi)))
            return View(model);

        var khachHang = _khachHangRepository.LayTheoEmail(email);

        if (khachHang == null || !khachHang.TrangThai || KhachHangRepository.LaEmailVangLai(khachHang.Email))
        {
            ModelState.AddModelError(
                string.Empty,
                "Tài khoản không tồn tại hoặc đã bị khóa."
            );

            return View(model);
        }

        // Cap nhat mat khau moi, Repository tu bam BCrypt
        var thanhCong = _khachHangRepository.DatMatKhau(
            khachHang.MaKH,
            model.MatKhauMoi
        );

        if (!thanhCong)
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể đặt lại mật khẩu. Vui lòng thử lại."
            );

            return View(model);
        }

        // Xoa trang thai khoi phuc mat khau sau khi thanh cong
        HttpContext.Session.Remove("QuenMK_Email");
        HttpContext.Session.Remove("QuenMK_DaXacThuc");

        TempData["ThongBao"] =
            "Đặt lại mật khẩu thành công! Hãy đăng nhập bằng mật khẩu mới.";

        return RedirectToAction(nameof(DangNhap));
    }


}
