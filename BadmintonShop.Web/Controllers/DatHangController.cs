using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using BadmintonShop.Web.Infrastructure;
using BadmintonShop.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace BadmintonShop.Web.Controllers;

/// <summary>
/// Dat hang online: nhap dia chi, chon COD / thanh toan online gia lap (SV3).
/// Khach CHUA dang nhap van dat duoc: nhap ho ten + SDT, he thong dung ho so vang lai theo SDT (SEC-05).
/// Khach vang lai chi xem lai duoc DON VUA DAT trong phien nay, khong xem duoc lich su cua SDT do.
/// </summary>
public class DatHangController : Controller
{
    private readonly GioHangService _gioHang = new();
    private readonly DonHangOnlineRepository _donHang = new();
    private readonly KhachHangRepository _khachHang = new();

    private const string QuoteKey = "Checkout.ConfirmedQuote";

    private bool DaDangNhap => User.Identity?.IsAuthenticated == true && User.LayMaKH() != null;
    private int MaKHDangNhap => User.LayMaKH() ?? 0;

    // TV1: Xác định mã khách được xem đơn theo tài khoản hoặc phiên đặt hàng vãng lai
    private static int MaKHXemDon(HttpContext context, int maHD)
    {
        if (context.User.Identity?.IsAuthenticated == true && context.User.LayMaKH() is int maKH) return maKH;
        var s = context.Session;
        return s.GetInt32(PhienXemDon.GuestHDKey) == maHD ? s.GetInt32(PhienXemDon.GuestKHKey) ?? 0 : 0;
    }

    // TV3: trang xac nhan don, dien san dia chi trong ho so
    [HttpGet]
    public IActionResult Index()
    {
        var gio = _gioHang.TinhTuSession(HttpContext.Session);
        if (gio.Dong.Count == 0) return RedirectToAction("Index", "GioHang");
        HttpContext.Session.SetString(QuoteKey, XacNhanGia.DauVanTay(gio));
        var vm = new DatHangViewModel { Gio = gio, DaDangNhap = DaDangNhap };
        NapHoSoDatHang(vm, dienDiaChi: true);
        return TrangDatHang(vm);
    }

    // TV1: Điền thông tin người nhận và kiểm tra số điện thoại trong hồ sơ
    private void NapHoSoDatHang(DatHangViewModel vm, bool dienDiaChi = false)
    {
        if (!vm.DaDangNhap) return;

        var kh = _khachHang.LayTheoMa(MaKHDangNhap);
        vm.HoTen = kh?.HoTen ?? "";
        vm.SDT = kh?.SDT ?? "";
        if (dienDiaChi) vm.DiaChi = kh?.DiaChi ?? "";
        if (KhachHangRepository.ChuanHoaSDT(vm.SDT) == null)
            vm.Loi = "Hồ sơ chưa có số điện thoại hợp lệ. Vui lòng chọn Sửa trong hồ sơ để bổ sung số điện thoại trước khi đặt hàng.";
    }

    // TV1: Bổ sung thương hiệu và danh mục rồi hiển thị trang đặt hàng
    private IActionResult TrangDatHang(DatHangViewModel vm)
    {
        var danhMuc = new DanhMucRepository().LayTatCa().ToDictionary(d => d.MaDM, d => d.TenDanhMuc);
        var sanPham = new SanPhamRepository();
        foreach (var d in vm.Gio.Dong)
            if (sanPham.LayTheoMa(d.MaSP) is { } sp)
                vm.ThongTinSP[d.MaSP] = (sp.ThuongHieu, danhMuc.GetValueOrDefault(sp.MaDM, ""));
        return View("Index", vm);
    }

    // TV1: gop dia chi chi tiet, phuong/xa, tinh/thanh thanh mot chuoi dia chi giao
    private static string GopDiaChi(string? chiTiet, string? phuongXa, string? tinhThanh)
        => string.IsNullOrWhiteSpace(chiTiet)
            ? ""
            : string.Join(", ", new[] { chiTiet, phuongXa, tinhThanh }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));

    // TV3: bam "Dat hang" -> tao don trong 1 transaction
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult XacNhan(string? diaChi, string? hinhThucTT, string? hoTen, string? sdt, string? ghiChu,
        string? tinhThanh = null, string? phuongXa = null)
    {
        var gio = _gioHang.TinhTuSession(HttpContext.Session);
        if (gio.Dong.Count == 0) return RedirectToAction("Index", "GioHang");

        var tt = DonHangOnlineRepository.HinhThucHopLe.Contains(hinhThucTT ?? "") ? hinhThucTT! : "COD";
        var vm = new DatHangViewModel
        {
            Gio = gio,
            DaDangNhap = DaDangNhap,
            HoTen = DaDangNhap ? User.LayHoTen() ?? "" : hoTen ?? "",
            SDT = DaDangNhap ? "" : sdt ?? "",
            DiaChi = diaChi ?? "",
            TinhThanh = tinhThanh ?? "",
            PhuongXa = phuongXa ?? "",
            GhiChu = ghiChu ?? "",
            HinhThucTT = tt,
        };
        var diaChiGiao = GopDiaChi(diaChi, phuongXa, tinhThanh);

        try
        {
            NapHoSoDatHang(vm);
            if (vm.Loi != null) return TrangDatHang(vm);

            // kiem tra phia may chu, khop cac truong required cua form (khong am tham quay ve COD)
            if (!DonHangOnlineRepository.HinhThucHopLe.Contains(hinhThucTT ?? ""))
                vm.Loi = "Vui lòng chọn hình thức thanh toán hợp lệ.";
            else if (string.IsNullOrWhiteSpace(tinhThanh))
                vm.Loi = "Vui lòng chọn Tỉnh/Thành phố.";
            else if (string.IsNullOrWhiteSpace(phuongXa))
                vm.Loi = "Vui lòng chọn Phường/Xã.";
            if (vm.Loi != null) return TrangDatHang(vm);

            if (HttpContext.Session.GetString(QuoteKey) != XacNhanGia.DauVanTay(gio))
            {
                HttpContext.Session.SetString(QuoteKey, XacNhanGia.DauVanTay(gio));
                vm.Loi = "Giỏ hàng hoặc khuyến mãi đã thay đổi. Kiểm tra tổng mới và bấm Đặt hàng để xác nhận lại.";
                return TrangDatHang(vm);
            }
            // kiem tra do dai truoc khi tao khach vang lai, tranh loi cot DiaChi
            if (diaChiGiao.Length > 255) throw new ArgumentException("Địa chỉ giao hàng quá dài, vui lòng rút gọn địa chỉ chi tiết.");
            var maKH = DaDangNhap ? MaKHDangNhap : _khachHang.LayHoacTaoKhachVangLai(vm.HoTen, vm.SDT, diaChiGiao);
            var maHD = _donHang.TaoDon(maKH, diaChiGiao, tt, gio, vm.GhiChu);
            HttpContext.Session.XoaGio(); HttpContext.Session.Remove(QuoteKey);
            if (!DaDangNhap)
            {
                HttpContext.Session.SetInt32(PhienXemDon.GuestHDKey, maHD);
                HttpContext.Session.SetInt32(PhienXemDon.GuestKHKey, maKH);
            }
            _ = EmailService.GuiXacNhanDonAsync(maHD, maKH);   // SV3: gui email xac nhan (khong cho, loi gui mail khong lam hong don)
            return tt == "Online"
                ? RedirectToAction(nameof(ThanhToanOnline), new { id = maHD })
                : RedirectToAction(nameof(ThanhCong), new { id = maHD });
        }
        catch (GiaThanhToanThayDoiException ex)
        {
            vm.Gio = ex.GioMoi; vm.Loi = ex.Message;
            HttpContext.Session.SetString(QuoteKey, XacNhanGia.DauVanTay(ex.GioMoi));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            vm.Loi = ex.Message;
        }
        catch (SqlException ex)
        {
            vm.Loi = LoiCsdl.ThongBao(ex);
        }
        return TrangDatHang(vm);
    }

    // TV1: Kiểm tra quyền thanh toán và trạng thái của đơn online
    internal static bool DonThanhToanDuoc(BadmintonShop.Core.Models.HoaDon hd, HttpContext context)
        => hd.HinhThucTT == "Online" && hd.TrangThai == "Chờ xác nhận" && !hd.DaThanhToan && hd.MaKH == MaKHXemDon(context, hd.MaHD);

    // TV3: man hinh thanh toan online GIA LAP (khong goi cong thanh toan that)
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ThanhToanOnline(int id)
    {
        var maKH = MaKHXemDon(HttpContext, id);
        var hd = _donHang.LayDonCuaKhach(id, maKH);
        if (hd == null) return NotFound();
        if (!DonThanhToanDuoc(hd, HttpContext))
        {
            if (hd.DaThanhToan) TempData["ThongBao"] = "Đơn này đã được thanh toán.";
            return RedirectToAction(nameof(ThanhCong), new { id });
        }
        var dong = _donHang.LayChiTietHienThi(id, maKH);
        var truoc = dong.Rows.Cast<System.Data.DataRow>().Sum(r => Convert.ToInt32(r["SoLuong"]) * Convert.ToDecimal(r["DonGia"]));
        var sauGiamSP = dong.Rows.Cast<System.Data.DataRow>().Sum(r => Convert.ToDecimal(r["ThanhTien"]));
        return View(new ThanhToanOnlineViewModel
        {
            Don = hd,
            TienHangTruocGiam = truoc,
            GiamSanPham = truoc - sauGiamSP,
            GiamHoaDon = hd.TienGiamGia,
            MaVoucher = new KhuyenMaiRepository().LayVoucherCuaHoaDon(id),
        });
    }

    // TV1: Xác nhận thanh toán giả lập hoặc báo đơn không đủ điều kiện
    [HttpPost, ValidateAntiForgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ThanhToanOnline(int id, bool xacNhan = true)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKHXemDon(HttpContext, id));
        if (hd == null) return NotFound();
        if (!DonThanhToanDuoc(hd, HttpContext))
        {
            TempData["Loi"] = hd.DaThanhToan
                ? "Đơn này đã được thanh toán."
                : hd.TrangThai == "Đã hủy"
                    ? "Đơn đã bị hủy hoặc đã được xác nhận, không thể thanh toán."
                    : "Đơn này không còn ở trạng thái chờ thanh toán online, không thể thanh toán.";
            return RedirectToAction(nameof(ThanhCong), new { id });
        }
        if (!_donHang.XacNhanThanhToanOnline(id, hd.MaKH ?? 0))
        {
            TempData["Loi"] = "Đơn này đã được thanh toán hoặc không còn ở trạng thái chờ thanh toán online.";
            return RedirectToAction(nameof(ThanhCong), new { id });
        }
        TempData["ThongBao"] = "Thanh toán online (giả lập) thành công.";
        return RedirectToAction(nameof(ThanhCong), new { id });
    }

    // TV1: Chuyển về trang chi tiết đơn phù hợp (tài khoản: ChiTiet, vãng lai: XemDon)
    private IActionResult VeChiTietDon(int id)
        => DaDangNhap
            ? RedirectToAction("ChiTiet", "DonHang", new { id })
            : RedirectToAction("XemDon", "DonHang", new { id });

    // TV1: Trang chọn đổi phương thức thanh toán (COD hoặc tiếp tục online) cho đơn chưa thanh toán
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult DoiPhuongThuc(int id)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKHXemDon(HttpContext, id));
        if (hd == null) return NotFound();
        if (!DonThanhToanDuoc(hd, HttpContext))
        {
            TempData["Loi"] = "Đơn này không thể đổi phương thức thanh toán (đã thanh toán hoặc đã được xử lý).";
            return VeChiTietDon(id);
        }
        return View(hd);
    }

    // TV1: Đổi đơn online chưa thanh toán sang thanh toán khi nhận hàng (COD), không tạo đơn mới
    [HttpPost, ValidateAntiForgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult DoiSangCOD(int id)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKHXemDon(HttpContext, id));
        if (hd == null) return NotFound();
        if (!DonThanhToanDuoc(hd, HttpContext) || !_donHang.DoiSangCOD(id, hd.MaKH ?? 0))
        {
            TempData["Loi"] = "Không thể đổi phương thức thanh toán: đơn đã thanh toán hoặc đã được xử lý.";
            return VeChiTietDon(id);
        }
        TempData["ThongBao"] = $"Đã chuyển đơn #{id} sang thanh toán khi nhận hàng.";
        return VeChiTietDon(id);
    }

    // TV1: Hiển thị đơn vừa đặt và xác định có thể tiếp tục thanh toán
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ThanhCong(int id)
    {
        var maKH = MaKHXemDon(HttpContext, id);
        var hd = _donHang.LayDonCuaKhach(id, maKH);
        if (hd == null) return NotFound();
        return View(new ChiTietDonViewModel
        {
            Don = hd,
            Dong = _donHang.LayChiTietHienThi(id, maKH),
            CoTheThanhToan = DonThanhToanDuoc(hd, HttpContext)
        });
    }
}
