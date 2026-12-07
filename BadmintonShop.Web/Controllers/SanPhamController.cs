﻿using BadmintonShop.Web.Models;
using BadmintonShop.Web.Infrastructure;
using BadmintonShop.Web.Services;
using Microsoft.AspNetCore.Authorization;
using BadmintonShop.Core.DataAccess;
using Microsoft.AspNetCore.Mvc;

namespace BadmintonShop.Web.Controllers;

public class SanPhamController : Controller
{
    private readonly BadmintonShop.Web.Services.DanhMucCongKhai catalog;
    public SanPhamController(BadmintonShop.Web.Services.DanhMucCongKhai catalog) => this.catalog = catalog;
    private readonly SanPhamRepository _sanPhamRepository = new();

    // Repository lấy danh mục từ SQL Server
    private readonly DanhMucRepository _danhMucRepository = new();
    private readonly DanhGiaRepository _danhGiaRepository = new();
    // TV1: giá khách thực sự thấy trên thẻ sản phẩm (đã trừ khuyến mãi nếu có), dùng cho cả lọc lẫn sắp xếp theo giá
    private static decimal GiaHienThi(BadmintonShop.Core.Models.SanPham sp)
        => KhuyenMaiHienThi.GiaSauGiam(sp.DonGiaBan, KhuyenMaiHienThi.LayPhanTram(sp.MaSP));

    // TV1: bỏ dấu tiếng Việt (đ→d), về chữ thường để so khớp từ khóa không phân biệt dấu/hoa thường
    public static string BoDau(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var d = s.Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(d.Length);
        foreach (var c in d)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c == 'đ' || c == 'Đ' ? 'd' : char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    // TV1: sản phẩm khớp từ khóa khi MỌI từ (không dấu, không phân biệt hoa thường) đều nằm trong tên hoặc thương hiệu
    public static bool KhopTuKhoa(BadmintonShop.Core.Models.SanPham sp, string? tuKhoa)
    {
        var tu = BoDau(tuKhoa).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tu.Length == 0) return true;
        var kho = BoDau($"{sp.TenSP} {sp.ThuongHieu}");
        return tu.All(t => kho.Contains(t, StringComparison.Ordinal));
    }

    // TV1: sắp xếp theo giá khách thực trả (đã trừ KM sản phẩm), cùng giá thì theo mã SP (WEB-03/SE-10)
    public static List<BadmintonShop.Core.Models.SanPham> SapXepTheoGia(
        IEnumerable<BadmintonShop.Core.Models.SanPham> ds, Func<BadmintonShop.Core.Models.SanPham, decimal> gia, bool giamDan)
        => (giamDan ? ds.OrderByDescending(gia) : ds.OrderBy(gia)).ThenBy(sp => sp.MaSP).ToList();

    // TV1: chuẩn hóa danh sách mã danh mục từ query (bỏ trùng, bỏ giá trị không hợp lệ)
    public static List<int> ChuanHoaMaDM(IEnumerable<int>? maDM)
        => (maDM ?? Enumerable.Empty<int>()).Where(m => m > 0).Distinct().ToList();

    // TV1: chuẩn hóa danh sách thương hiệu từ query (cắt khoảng trắng, bỏ rỗng, bỏ trùng không phân biệt hoa thường)
    public static List<string> ChuanHoaThuongHieu(IEnumerable<string>? thuongHieu)
        => (thuongHieu ?? Enumerable.Empty<string>())
            .Select(t => (t ?? "").Trim()).Where(t => t.Length > 0)
            .Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();

    // TV1: lọc nhiều lựa chọn: từ khóa (AND các từ) VÀ (danh mục 1 HOẶC 2...) VÀ (thương hiệu 1 HOẶC 2...) VÀ điều kiện phụ (giá); nhóm rỗng = không giới hạn
    public static List<BadmintonShop.Core.Models.SanPham> LocNhieuLuaChon(
        IEnumerable<BadmintonShop.Core.Models.SanPham> ds, string? tuKhoa,
        IEnumerable<int>? maDM, IEnumerable<string>? thuongHieu,
        Func<BadmintonShop.Core.Models.SanPham, bool>? dieuKienKhac = null)
    {
        var dm = ChuanHoaMaDM(maDM);
        var th = ChuanHoaThuongHieu(thuongHieu);
        return ds.Where(sp =>
            KhopTuKhoa(sp, tuKhoa) &&
            (dm.Count == 0 || dm.Contains(sp.MaDM)) &&
            (th.Count == 0 || th.Any(t => string.Equals(sp.ThuongHieu?.Trim(), t, StringComparison.CurrentCultureIgnoreCase))) &&
            (dieuKienKhac == null || dieuKienKhac(sp))).ToList();
    }

    // TV1: câu giải thích bộ lọc bằng tiếng Việt, cùng nhóm nối "hoặc", giữa các nhóm nối "và" (dùng để trình bày OR/AND)
    public static string MoTaLoc(IEnumerable<string> tenDanhMuc, IEnumerable<string> thuongHieu, string? tuKhoa, string? nhanGia)
    {
        static string Nhom(List<string> ds) => ds.Count == 1 ? ds[0] : "(" + string.Join(" hoặc ", ds) + ")";
        var nhom = new List<string>();
        var dm = tenDanhMuc.ToList(); var th = thuongHieu.ToList();
        if (dm.Count > 0) nhom.Add(Nhom(dm));
        if (th.Count > 0) nhom.Add(Nhom(th));
        var phan = new List<string>();
        if (nhom.Count > 0) phan.Add(string.Join(" và ", nhom));
        if (!string.IsNullOrWhiteSpace(tuKhoa)) phan.Add($"từ khóa: “{tuKhoa.Trim()}”");
        if (!string.IsNullOrWhiteSpace(nhanGia)) phan.Add($"giá: {nhanGia}");
        return phan.Count == 0 ? "" : "Đang lọc: " + string.Join(" · ", phan);
    }

    // TV1: dựng đường dẫn /SanPham với tham số lặp lại (maDM=1&maDM=3&thuongHieu=A...), bỏ tham số rỗng
    public static string TaoDuongDanLoc(string goc, IEnumerable<int> maDM, IEnumerable<string> thuongHieu,
        string? tuKhoa, string? mucGia, string? sapXep, int? trang = null)
    {
        var q = new List<KeyValuePair<string, string>>();
        if (!string.IsNullOrWhiteSpace(tuKhoa)) q.Add(new("tuKhoa", tuKhoa.Trim()));
        q.AddRange(maDM.Select(m => new KeyValuePair<string, string>("maDM", m.ToString())));
        q.AddRange(thuongHieu.Select(t => new KeyValuePair<string, string>("thuongHieu", t)));
        if (!string.IsNullOrEmpty(mucGia)) q.Add(new("mucGia", mucGia));
        if (!string.IsNullOrEmpty(sapXep)) q.Add(new("sapXep", sapXep));
        if (trang is > 1) q.Add(new("trang", trang.Value.ToString()));
        return goc + new Microsoft.AspNetCore.Http.Extensions.QueryBuilder(q).ToQueryString().Value;
    }

    // GET: /SanPham
    [HttpGet]
    // TV1: trang danh sách sản phẩm, lọc nhiều danh mục/thương hiệu (cùng nhóm OR, khác nhóm AND), sắp xếp, phân trang
    public IActionResult Index(
        string? tuKhoa,
        List<int>? maDM,
        string? sapXep,
        List<string>? thuongHieu,
        string? mucGia,
        int trang = 1, bool lamMoi = false)
    {
        const int soSanPhamMoiTrang = 8;

        // 1. Lấy danh mục từ SQL Server
        var snapshot = catalog.Lay(lamMoi);
        var danhMuc = snapshot.Categories;

        // 2. Lấy sản phẩm theo từ khóa và danh mục
        // Khoảng giá sinh từ giá thực tế của sản phẩm đang bán (xem MucGia.Tao)
        var dsMucGia = MucGia.Tao(snapshot.Products
            .Where(sp => sp.TrangThai == "Đang bán").Select(GiaHienThi));
        var muc = MucGia.DocKhoa(mucGia);
        mucGia = muc?.Khoa;

        var keyword = tuKhoa?.Trim();
        var dsMaDM = ChuanHoaMaDM(maDM);
        var dsThuongHieu = ChuanHoaThuongHieu(thuongHieu);
        // Lọc theo giá khách thực sự thấy (đã trừ khuyến mãi), khoảng [Tu, Den)
        var danhSach = LocNhieuLuaChon(snapshot.Products, keyword, dsMaDM, dsThuongHieu,
            sp => muc == null || muc.ChuaGia(GiaHienThi(sp)));

        // 3. Chỉ hiển thị sản phẩm đang bán
        danhSach = danhSach
            .Where(sp => sp.TrangThai == "Đang bán")
            .ToList();

        // 4. Sắp xếp sản phẩm
        danhSach = sapXep switch
        {
            "gia-tang" => SapXepTheoGia(danhSach, GiaHienThi, false),

            "gia-giam" => SapXepTheoGia(danhSach, GiaHienThi, true),

            "ten-z-a" => danhSach
                .OrderByDescending(sp => sp.TenSP)
                .ThenBy(sp => sp.MaSP)
                .ToList(),

            // Mới nhất: mã sản phẩm lớn hơn = thêm vào sau
            "moi-nhat" => danhSach
                .OrderByDescending(sp => sp.MaSP)
                .ToList(),

            _ => danhSach
                .OrderBy(sp => sp.TenSP)
                .ThenBy(sp => sp.MaSP)
                .ToList()
        };

        // 5. Tính tổng số sản phẩm và tổng số trang
        int tongSanPham = danhSach.Count;

        int tongSoTrang = Math.Max(
            1,
            (int)Math.Ceiling(
                tongSanPham / (double)soSanPhamMoiTrang
            )
        );

        // 6. Đảm bảo trang hợp lệ
        trang = Math.Clamp(trang, 1, tongSoTrang);

        // 7. Phân trang: 8 sản phẩm mỗi trang
        var sanPhamPhanTrang = danhSach
            .Skip((trang - 1) * soSanPhamMoiTrang)
            .Take(soSanPhamMoiTrang)
            .ToList();

        // 8. Truyền dữ liệu sang giao diện
        ViewBag.DanhMuc = danhMuc;

        ViewBag.TuKhoa = tuKhoa;
        ViewBag.MaDM = dsMaDM;
        ViewBag.SapXep = sapXep;
        ViewBag.ThuongHieu = dsThuongHieu;
        ViewBag.MucGia = mucGia;
        ViewBag.DanhSachMucGia = dsMucGia;

        // Danh sách thương hiệu cho ô lọc (chỉ sản phẩm đang bán)
        ViewBag.DanhSachThuongHieu = snapshot.Products
            .Where(sp => sp.TrangThai == "Đang bán" && !string.IsNullOrWhiteSpace(sp.ThuongHieu))
            .Select(sp => sp.ThuongHieu!.Trim())
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(t => t)
            .ToList();

        ViewBag.TrangHienTai = trang;
        ViewBag.TongSoTrang = tongSoTrang;
        ViewBag.TongSanPham = tongSanPham;

        return View(sanPhamPhanTrang);
    }

    // GET: /SanPham/ChiTiet/5
    // TV1: trang chi tiết sản phẩm kèm đánh giá đã duyệt và đánh giá của chính khách (nếu có)
    [HttpGet]
    public IActionResult ChiTiet(int id)
    {
        var sanPham = _sanPhamRepository.LayTheoMa(id);

        if (sanPham == null || sanPham.TrangThai != "Đang bán")
        {
            return NotFound();
        }

        // Lấy các đánh giá đã được duyệt
        var danhSachDanhGia = _danhGiaRepository.LayTheoSanPham(id);

        ViewBag.DanhSachDanhGia = danhSachDanhGia;
        ViewBag.TongDanhGia = danhSachDanhGia.Count;

        ViewBag.SaoTrungBinh = danhSachDanhGia.Count > 0
            ? danhSachDanhGia.Average(dg => dg.SoSao)
            : 0.0;

        // Đánh giá của chính khách đang đăng nhập (nếu có) để hiện form "Sửa đánh giá"
        var maKH = User.LayMaKH();
        ViewBag.DanhGiaCuaToi = maKH == null
            ? null
            : _danhGiaRepository.LayCuaKhach(maKH.Value, id);

        return View(sanPham);
    }


    // POST: /SanPham/GuiDanhGia
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public IActionResult GuiDanhGia(DanhGiaViewModel model)
    {
        var maKH = User.LayMaKH();

        if (maKH == null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["LoiDanhGia"] =
                "Vui lòng kiểm tra số sao và nội dung đánh giá.";

            return VeKhuDanhGia(model.MaSP);
        }

        var sanPham = _sanPhamRepository.LayTheoMa(model.MaSP);

        if (!_danhGiaRepository.KhachDaMuaSanPham(maKH.Value, model.MaSP))
        {
            TempData["LoiDanhGia"] =
                "Chỉ khách đã mua sản phẩm này (đơn đã hoàn thành) mới được đánh giá.";

            return VeKhuDanhGia(model.MaSP);
        }

        if (sanPham == null || sanPham.TrangThai != "Đang bán")
        {
            return NotFound();
        }

        try
        {
            _danhGiaRepository.ThemDanhGia(
                model.MaSP,
                maKH.Value,
                model.SoSao,
                model.NoiDung
            );

            TempData["ThanhCongDanhGia"] =
                "Gửi đánh giá thành công! " +
                "Đánh giá của bạn đang chờ quản trị viên duyệt.";
        }
        catch (ArgumentException ex)
        {
            TempData["LoiDanhGia"] = ex.Message;
        }

        return VeKhuDanhGia(model.MaSP);
    }

    // POST: /SanPham/SuaDanhGia
    // TV1: khách sửa đánh giá của chính mình; MaKH lấy từ phiên đăng nhập, sửa xong về "Chờ duyệt"
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public IActionResult SuaDanhGia(DanhGiaViewModel model)
    {
        var maKH = User.LayMaKH();

        if (maKH == null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["LoiDanhGia"] =
                "Vui lòng kiểm tra số sao và nội dung đánh giá.";

            return VeKhuDanhGia(model.MaSP);
        }

        try
        {
            _danhGiaRepository.SuaDanhGia(
                model.MaSP,
                maKH.Value,
                model.SoSao,
                model.NoiDung
            );

            TempData["ThanhCongDanhGia"] =
                "Đánh giá đã cập nhật và đang chờ duyệt.";
        }
        catch (ArgumentException ex)
        {
            TempData["LoiDanhGia"] = ex.Message;
        }

        return VeKhuDanhGia(model.MaSP);
    }

    // TV1: quay lại đúng khu đánh giá (neo #danh-gia) sau khi gửi/sửa, không nhảy lên đầu trang
    private IActionResult VeKhuDanhGia(int maSP) =>
        RedirectToAction("ChiTiet", "SanPham", new { id = maSP }, "danh-gia");
}
