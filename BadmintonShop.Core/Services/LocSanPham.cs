namespace BadmintonShop.Core.Services;

/// <summary>
/// Dieu kien cua cua so "Bo loc san pham" (theo mockup): gia ban lon hon / tu ... be hon / den, danh muc va thuong hieu (Lay / Tru),
/// ton kho tu ... den, dang ban (Tat ca / Co / Khong). O de trong = khong gioi han. Loc tren danh sach da nap, khong truy van CSDL.
/// </summary>
public sealed class LocSanPham
{
    public decimal? GiaDuoi { get; set; }
    public bool GiaDuoiNghiem { get; set; } = true;    // true = "lớn hơn" (>), false = "từ" (>=)
    public decimal? GiaTren { get; set; }
    public bool GiaTrenNghiem { get; set; } = true;    // true = "bé hơn" (<), false = "đến" (<=)

    public bool TruDanhMuc { get; set; }               // false = Lấy các danh mục đã chọn, true = Trừ
    public HashSet<string> DanhMuc { get; } = new();
    public bool TruThuongHieu { get; set; }
    public HashSet<string> ThuongHieu { get; } = new();

    public int? TonDuoi { get; set; }
    public bool TonDuoiNghiem { get; set; }            // mặc định "từ" (>=)
    public int? TonTren { get; set; }
    public bool TonTrenNghiem { get; set; }            // mặc định "đến" (<=)

    public bool? DangBan { get; set; }                 // null = Tất cả

    /// <summary>So nhom dieu kien dang bat (hien tren nut "Bộ lọc").</summary>
    public int SoDieuKien => (GiaDuoi != null || GiaTren != null ? 1 : 0) + (DanhMuc.Count > 0 ? 1 : 0)
                           + (ThuongHieu.Count > 0 ? 1 : 0) + (TonDuoi != null || TonTren != null ? 1 : 0) + (DangBan != null ? 1 : 0);

    // TV1: san pham co khop moi dieu kien dang bat khong
    public bool Khop(string tenDanhMuc, string? thuongHieu, decimal gia, int ton, string trangThai)
    {
        if (GiaDuoi is decimal gd && (GiaDuoiNghiem ? gia <= gd : gia < gd)) return false;
        if (GiaTren is decimal gt && (GiaTrenNghiem ? gia >= gt : gia > gt)) return false;
        if (DanhMuc.Count > 0 && DanhMuc.Contains(tenDanhMuc) == TruDanhMuc) return false;
        if (ThuongHieu.Count > 0 && ThuongHieu.Contains(thuongHieu?.Trim() ?? "") == TruThuongHieu) return false;
        if (TonDuoi is int td && (TonDuoiNghiem ? ton <= td : ton < td)) return false;
        if (TonTren is int tt && (TonTrenNghiem ? ton >= tt : ton > tt)) return false;
        if (DangBan is bool b && (trangThai == "Đang bán") != b) return false;
        return true;
    }

    // TV1: doc o so co dau cham ngan nghin; trong hoac khong phai so = khong gioi han (null)
    public static decimal? DocSo(string? s)
    {
        var so = new string((s ?? "").Where(char.IsDigit).ToArray()).TrimStart('0');
        if ((s ?? "").Any(char.IsDigit) && so.Length == 0) return 0;
        return so.Length is 0 or > 18 ? null : decimal.Parse(so);
    }

    // TV1: bo moi dieu kien, ve mac dinh (nut Xoa bo loc)
    public void XoaHet()
    {
        var m = new LocSanPham();
        GiaDuoi = GiaTren = null; GiaDuoiNghiem = m.GiaDuoiNghiem; GiaTrenNghiem = m.GiaTrenNghiem;
        TruDanhMuc = TruThuongHieu = false; DanhMuc.Clear(); ThuongHieu.Clear();
        TonDuoi = TonTren = null; TonDuoiNghiem = m.TonDuoiNghiem; TonTrenNghiem = m.TonTrenNghiem; DangBan = null;
    }

    // TV1: chep moi dieu kien tu bo loc khac sang bo loc nay
    public void GanTu(LocSanPham k)
    {
        GiaDuoi = k.GiaDuoi; GiaDuoiNghiem = k.GiaDuoiNghiem; GiaTren = k.GiaTren; GiaTrenNghiem = k.GiaTrenNghiem;
        TruDanhMuc = k.TruDanhMuc; TruThuongHieu = k.TruThuongHieu;
        TonDuoi = k.TonDuoi; TonDuoiNghiem = k.TonDuoiNghiem; TonTren = k.TonTren; TonTrenNghiem = k.TonTrenNghiem; DangBan = k.DangBan;
        if (!ReferenceEquals(this, k)) { DanhMuc.Clear(); DanhMuc.UnionWith(k.DanhMuc); ThuongHieu.Clear(); ThuongHieu.UnionWith(k.ThuongHieu); }
    }

    public LocSanPham SaoChep() { var moi = new LocSanPham(); moi.GanTu(this); return moi; }
}