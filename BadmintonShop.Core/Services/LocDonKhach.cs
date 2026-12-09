using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BadmintonShop.Core.Services;

/// <summary>Khoang ngay nhanh cua bo loc (mockup "Bản cuối – Bộ lọc"): Tất cả, Hôm nay, 7 ngày, Tháng này, Tháng trước, Tùy chọn.</summary>
public enum KhoangNgay { TatCa, HomNay, BayNgay, ThangNay, ThangTruoc, TuyChon }

/// <summary>Mot dieu kien dang bat, hien thanh chip tren bang (bam × de bo rieng dieu kien do).</summary>
public sealed record DieuKienDangBat(string Nhan, Action Bo);

public static class KhoangNgayLoc
{
    public static readonly string[] Ten = ["Tất cả", "Hôm nay", "7 ngày", "Tháng này", "Tháng trước", "Tùy chọn"];
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    // TV1: doi khoang nhanh thanh [tu, den] (ca hai tinh theo ngay, bao gom ca hai dau); TatCa = null
    public static (DateTime Tu, DateTime Den)? Khoang(KhoangNgay k, DateTime homNay, DateTime? tu = null, DateTime? den = null)
    {
        var d = homNay.Date; var dauThang = new DateTime(d.Year, d.Month, 1);
        return k switch
        {
            KhoangNgay.HomNay => (d, d),
            KhoangNgay.BayNgay => (d.AddDays(-6), d),
            KhoangNgay.ThangNay => (dauThang, d),
            KhoangNgay.ThangTruoc => (dauThang.AddMonths(-1), dauThang.AddDays(-1)),
            KhoangNgay.TuyChon when tu != null || den != null => (tu?.Date ?? DateTime.MinValue, den?.Date ?? DateTime.MaxValue.Date),
            _ => null
        };
    }

    public static bool Khop(KhoangNgay k, DateTime ngay, DateTime homNay, DateTime? tu = null, DateTime? den = null)
        => Khoang(k, homNay, tu, den) is not var (a, b) || ngay.Date >= a && ngay.Date <= b;

    // TV1: nhan ngan tren chip: "7 ngày", "hôm nay", "01/12/2026 – 05/12/2026"
    public static string NhanNgan(KhoangNgay k, DateTime? tu, DateTime? den)
        => k != KhoangNgay.TuyChon ? Ten[(int)k].ToLowerInvariant()
           : $"{tu?.ToString("dd/MM/yyyy", Vi) ?? "…"} – {den?.ToString("dd/MM/yyyy", Vi) ?? "…"}";

    // TV1: dong goi y duoi hang ngay, vd "7 ngày qua: 03/12/2026 – 09/12/2026"
    public static string MoTa(KhoangNgay k, DateTime homNay, DateTime? tu = null, DateTime? den = null)
    {
        if (Khoang(k, homNay, tu, den) is not var (a, b)) return "Mọi thời gian";
        string Ngay(DateTime x) => x == DateTime.MinValue || x == DateTime.MaxValue.Date ? "…" : x.ToString("dd/MM/yyyy", Vi);
        var dau = k switch { KhoangNgay.BayNgay => "7 ngày qua", KhoangNgay.TuyChon => "Tùy chọn", _ => Ten[(int)k] };
        return a == b ? $"{dau}: {Ngay(a)}" : $"{dau}: {Ngay(a)} – {Ngay(b)}";
    }
}

/// <summary>Khoang so "từ / lớn hơn ... đến / bé hơn"; o trong = khong gioi han.</summary>
public sealed class KhoangSo
{
    public decimal? Duoi { get; set; }
    public bool DuoiNghiem { get; set; }   // true = "lớn hơn" (>), false = "từ" (>=)
    public decimal? Tren { get; set; }
    public bool TrenNghiem { get; set; }   // true = "bé hơn" (<), false = "đến" (<=)
    public bool DangBat => Duoi != null || Tren != null;

    public bool Khop(decimal v)
        => !(Duoi is decimal d && (DuoiNghiem ? v <= d : v < d)) && !(Tren is decimal t && (TrenNghiem ? v >= t : v > t));
    public void Xoa() { Duoi = Tren = null; DuoiNghiem = TrenNghiem = false; }
    public void GanTu(KhoangSo k) { Duoi = k.Duoi; DuoiNghiem = k.DuoiNghiem; Tren = k.Tren; TrenNghiem = k.TrenNghiem; }

    // TV1: mo ta ngan cho chip, vd "1 triệu – 5 triệu", "≥ 3"
    public string MoTa(Func<decimal, string> so)
    {
        if (Duoi != null && Tren != null && !DuoiNghiem && !TrenNghiem) return $"{so(Duoi.Value)} – {so(Tren.Value)}";
        var p = new List<string>();
        if (Duoi != null) p.Add($"{(DuoiNghiem ? ">" : "≥")} {so(Duoi.Value)}");
        if (Tren != null) p.Add($"{(TrenNghiem ? "<" : "≤")} {so(Tren.Value)}");
        return string.Join(", ", p);
    }
}

/// <summary>Cua so "Bộ lọc đơn hàng": ngay dat, trang thai (Lấy / Trừ, nhieu muc = hoặc), tong tien, thanh toan.</summary>
public sealed class LocDonHang
{
    public KhoangNgay NgayDat { get; set; }
    public DateTime? TuNgay { get; set; }
    public DateTime? DenNgay { get; set; }
    public bool TruTrangThai { get; set; }
    public HashSet<string> TrangThai { get; } = new();
    public KhoangSo TongTien { get; } = new();
    public bool? DaThanhToan { get; set; }   // null = Tất cả

    public int SoDieuKien => (NgayDat != KhoangNgay.TatCa ? 1 : 0) + (TrangThai.Count > 0 ? 1 : 0) + (TongTien.DangBat ? 1 : 0) + (DaThanhToan != null ? 1 : 0);

    /// <summary>Don da thanh toan: co co DaThanhToan (online) hoac don da Hoan thanh (tai quay / COD da thu tien).</summary>
    public static bool LaDaThanhToan(bool daThanhToan, string trangThai) => daThanhToan || trangThai == "Hoàn thành";

    public bool Khop(DateTime ngayLap, string trangThai, decimal tongTien, bool daThanhToan, DateTime homNay)
        => KhoangNgayLoc.Khop(NgayDat, ngayLap, homNay, TuNgay, DenNgay)
           && (TrangThai.Count == 0 || TrangThai.Contains(trangThai) != TruTrangThai)
           && TongTien.Khop(tongTien)
           && (DaThanhToan is not bool b || LaDaThanhToan(daThanhToan, trangThai) == b);

    public void XoaHet() { NgayDat = KhoangNgay.TatCa; TuNgay = DenNgay = null; TruTrangThai = false; TrangThai.Clear(); TongTien.Xoa(); DaThanhToan = null; }
    public void GanTu(LocDonHang k)
    {
        NgayDat = k.NgayDat; TuNgay = k.TuNgay; DenNgay = k.DenNgay; TruTrangThai = k.TruTrangThai; TongTien.GanTu(k.TongTien); DaThanhToan = k.DaThanhToan;
        if (!ReferenceEquals(this, k)) { TrangThai.Clear(); TrangThai.UnionWith(k.TrangThai); }
    }
    public LocDonHang SaoChep() { var m = new LocDonHang(); m.GanTu(this); return m; }

    // TV1: cac chip "Ngày đặt: 7 ngày ×", "Trạng thái: Chờ xác nhận hoặc Đang giao ×"... tren bang don hang
    public IReadOnlyList<DieuKienDangBat> CacDieuKien(Func<decimal, string> tien)
    {
        var ds = new List<DieuKienDangBat>();
        if (NgayDat != KhoangNgay.TatCa)
            ds.Add(new($"Ngày đặt: {KhoangNgayLoc.NhanNgan(NgayDat, TuNgay, DenNgay)}",
                () => { NgayDat = KhoangNgay.TatCa; TuNgay = DenNgay = null; }));
        if (TrangThai.Count > 0) ds.Add(new($"Trạng thái: {(TruTrangThai ? "trừ " : "")}{string.Join(" hoặc ", TrangThai)}", () => { TrangThai.Clear(); TruTrangThai = false; }));
        if (TongTien.DangBat) ds.Add(new($"Tổng tiền: {TongTien.MoTa(tien)}", TongTien.Xoa));
        if (DaThanhToan is bool b) ds.Add(new($"Thanh toán: {(b ? "đã thanh toán" : "chưa thanh toán")}", () => DaThanhToan = null));
        return ds;
    }
}

/// <summary>Cua so "Bộ lọc khách hàng": tinh/thanh (Lấy / Trừ), ngay tao tai khoan, co email, co SDT, tong chi tieu, so don da mua.</summary>
public sealed class LocKhach
{
    public const string ChuaCoTinh = "(Chưa có địa chỉ)";
    public bool TruTinh { get; set; }
    public HashSet<string> Tinh { get; } = new();
    public KhoangNgay NgayTao { get; set; }
    public DateTime? TuNgay { get; set; }
    public DateTime? DenNgay { get; set; }
    public bool? CoEmail { get; set; }
    public bool? CoSdt { get; set; }
    public KhoangSo ChiTieu { get; } = new();
    public KhoangSo SoDon { get; } = new();

    public int SoDieuKien => (Tinh.Count > 0 ? 1 : 0) + (NgayTao != KhoangNgay.TatCa ? 1 : 0) + (CoEmail != null ? 1 : 0) + (CoSdt != null ? 1 : 0)
                           + (ChiTieu.DangBat ? 1 : 0) + (SoDon.DangBat ? 1 : 0);

    // Ten chuan cua 5 thanh pho truc thuoc TW, kem cac cach viet (khoa da bo dau, bo tien to TP/Thanh pho/Tinh)
    private static readonly (string Ten, string[] Khoa)[] TenChuan =
    [
        ("TP.HCM", ["hcm", "hochiminh", "saigon"]), ("Hà Nội", ["hanoi", "hn"]),
        ("Đà Nẵng", ["danang"]), ("Hải Phòng", ["haiphong"]), ("Cần Thơ", ["cantho"]),
    ];
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    // TV1: tinh/thanh = phan cuoi dia chi sau dau phay (bo duoi "Việt Nam"); gop cach viet khac hoa/thuong, co/khong dau
    public static string TinhThanh(string? diaChi)
    {
        var phan = (diaChi ?? "").Normalize(NormalizationForm.FormC)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        while (phan.Count > 0 && Khoa(phan[^1]) is "" or "vietnam" or "vn") phan.RemoveAt(phan.Count - 1);
        if (phan.Count == 0) return ChuaCoTinh;
        var cuoi = phan[^1];
        var khoa = BoTienTo(Khoa(cuoi));
        foreach (var (ten, cacKhoa) in TenChuan)
            if (cacKhoa.Contains(khoa)) return ten;
        // Tinh khac: bo tien to, viet hoa chu dau de "đà nẵng"/"Tỉnh Đà Nẵng" ve cung mot nhom
        var ten2 = Regex.Replace(cuoi, @"^\s*(thành\s+phố|tp\.?|tỉnh)\s+", "", RegexOptions.IgnoreCase);
        ten2 = Regex.Replace(ten2.Trim(), @"\s+", " ");
        return ten2.Length == 0 ? cuoi : Vi.TextInfo.ToTitleCase(ten2.ToLower(Vi));
    }

    // TV1: khoa so sanh: chi giu chu cai, bo dau tieng Viet, chu thuong
    private static string Khoa(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || !char.IsLetter(c)) continue;
            sb.Append(c is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    // TV1: bo tien to "thanhpho"/"tinh"/"tp" khoi khoa so sanh
    private static string BoTienTo(string khoa)
    {
        foreach (var t in new[] { "thanhpho", "tinh", "tp" })
            if (khoa.StartsWith(t) && khoa.Length > t.Length) return khoa[t.Length..];
        return khoa;
    }
    /// <summary>Email gia cua khach vang lai (@khach.invalid) tinh la khong co email.</summary>
    public static bool CoEmailThat(string? email) => !string.IsNullOrWhiteSpace(email) && !email.Trim().EndsWith("@khach.invalid", StringComparison.OrdinalIgnoreCase);

    public bool Khop(string? diaChi, DateTime ngayDangKy, string? email, string? sdt, decimal tongMua, int soDonHoanThanh, DateTime homNay)
        => (Tinh.Count == 0 || Tinh.Contains(TinhThanh(diaChi)) != TruTinh)
           && KhoangNgayLoc.Khop(NgayTao, ngayDangKy, homNay, TuNgay, DenNgay)
           && (CoEmail is not bool e || CoEmailThat(email) == e)
           && (CoSdt is not bool s || !string.IsNullOrWhiteSpace(sdt) == s)
           && ChiTieu.Khop(tongMua) && SoDon.Khop(soDonHoanThanh);

    public void XoaHet() { TruTinh = false; Tinh.Clear(); NgayTao = KhoangNgay.TatCa; TuNgay = DenNgay = null; CoEmail = CoSdt = null; ChiTieu.Xoa(); SoDon.Xoa(); }
    public void GanTu(LocKhach k)
    {
        TruTinh = k.TruTinh; NgayTao = k.NgayTao; TuNgay = k.TuNgay; DenNgay = k.DenNgay; CoEmail = k.CoEmail; CoSdt = k.CoSdt;
        ChiTieu.GanTu(k.ChiTieu); SoDon.GanTu(k.SoDon);
        if (!ReferenceEquals(this, k)) { Tinh.Clear(); Tinh.UnionWith(k.Tinh); }
    }
    public LocKhach SaoChep() { var m = new LocKhach(); m.GanTu(this); return m; }

    public IReadOnlyList<DieuKienDangBat> CacDieuKien(Func<decimal, string> tien)
    {
        var ds = new List<DieuKienDangBat>();
        if (Tinh.Count > 0) ds.Add(new($"Tỉnh/Thành: {(TruTinh ? "trừ " : "")}{string.Join(" hoặc ", Tinh)}", () => { Tinh.Clear(); TruTinh = false; }));
        if (NgayTao != KhoangNgay.TatCa)
            ds.Add(new($"Ngày tạo: {KhoangNgayLoc.NhanNgan(NgayTao, TuNgay, DenNgay)}",
                () => { NgayTao = KhoangNgay.TatCa; TuNgay = DenNgay = null; }));
        if (CoEmail is bool e) ds.Add(new(e ? "Có email" : "Không có email", () => CoEmail = null));
        if (CoSdt is bool s) ds.Add(new(s ? "Có SĐT" : "Không có SĐT", () => CoSdt = null));
        if (ChiTieu.DangBat) ds.Add(new($"Tổng chi tiêu: {ChiTieu.MoTa(tien)}", ChiTieu.Xoa));
        if (SoDon.DangBat) ds.Add(new($"Số đơn hoàn thành: {SoDon.MoTa(x => x.ToString("N0"))}", SoDon.Xoa));
        return ds;
    }
}
