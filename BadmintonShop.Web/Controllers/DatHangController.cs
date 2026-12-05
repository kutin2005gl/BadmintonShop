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

    // MaKH duoc phep xem don 'maHD': khach dang nhap, hoac khach vang lai vua dat dung don do trong phien nay
    private int MaKHXemDon(int maHD)
    {
        if (DaDangNhap) return MaKHDangNhap;
        var s = HttpContext.Session;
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
        if (DaDangNhap) vm.DiaChi = _khachHang.LayTheoMa(MaKHDangNhap)?.DiaChi ?? "";
        return TrangDatHang(vm);
    }

    // TV1: bo sung ho ten/SDT tu ho so va thuong hieu, danh muc cua tung dong roi hien trang dat hang
    private IActionResult TrangDatHang(DatHangViewModel vm)
    {
        if (vm.DaDangNhap)
        {
            var kh = _khachHang.LayTheoMa(MaKHDangNhap);
            vm.HoTen = kh?.HoTen ?? "";
            vm.SDT = kh?.SDT ?? "";
        }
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
                // cap luon quyen xem dung don nay qua XemDon (giong tra cuu dung ma don + SDT)
                HttpContext.Session.SetInt32(PhienXemDon.TraCuuHDKey, maHD);
                HttpContext.Session.SetInt32(PhienXemDon.TraCuuKHKey, maKH);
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

    // TV1: don con thanh toan online duoc khong (cua khach, Online, Cho xac nhan); dung chung cho GET va POST
    private static bool DonThanhToanDuoc(BadmintonShop.Core.Models.HoaDon? hd)
        => hd != null && hd.HinhThucTT == "Online" && hd.TrangThai == "Chờ xác nhận";

    // TV3: man hinh thanh toan online GIA LAP (khong goi cong thanh toan that)
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ThanhToanOnline(int id)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKHXemDon(id));
        if (hd == null) return NotFound();
        if (!DonThanhToanDuoc(hd))
            return RedirectToAction(nameof(ThanhCong), new { id });
        var maKH = MaKHXemDon(id);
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

    // TV1: xac nhan thanh toan online gia lap; don khong con hop le thi bao ly do, khong bao thanh cong
    [HttpPost, ValidateAntiForgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ThanhToanOnline(int id, bool xacNhan = true)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKHXemDon(id));
        if (hd == null) return NotFound();
        if (!DonThanhToanDuoc(hd))
        {
            TempData["Loi"] = hd.TrangThai == "Đã hủy"
                ? "Đơn đã bị hủy hoặc đã được xác nhận, không thể thanh toán."
                : "Đơn này không còn ở trạng thái chờ thanh toán online, không thể thanh toán.";
            return RedirectToAction(nameof(ThanhCong), new { id });
        }
        TempData["ThongBao"] = "Thanh toán online (giả lập) thành công.";
        return RedirectToAction(nameof(ThanhCong), new { id });
    }

    // TV1: hien don vua dat theo quyen xem cua tai khoan hoac phien vang lai
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ThanhCong(int id)
    {
        var hd = _donHang.LayDonCuaKhach(id, MaKHXemDon(id));
        if (hd == null) return NotFound();
        return View(new ChiTietDonViewModel { Don = hd, Dong = _donHang.LayChiTietHienThi(id, MaKHXemDon(id)) });
    }
}
