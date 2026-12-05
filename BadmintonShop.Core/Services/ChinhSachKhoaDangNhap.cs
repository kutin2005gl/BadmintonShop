using BadmintonShop.Core.DataAccess;
using Microsoft.Data.SqlClient;

namespace BadmintonShop.Core.Services;

/// <summary>
/// SEC-01: chinh sach khoa dang nhap tam thoi dung chung cho Web (KhachHang) va Desktop (TaiKhoan).
/// Sai mat khau <see cref="SoLanSaiToiDa"/> lan lien tiep thi khoa <see cref="ThoiGianKhoa"/>; dang nhap dung thi dat lai bo dem.
/// Gio luon la UTC; kiem thu doi <see cref="BayGioUtc"/> de gia lap thoi gian troi qua.
/// </summary>
public static class ChinhSachKhoaDangNhap
{
    public const int SoLanSaiToiDa = 5;
    public static readonly TimeSpan ThoiGianKhoa = TimeSpan.FromMinutes(15);

    /// <summary>Dong ho (UTC) dung cho moi phep tinh khoa; chi kiem thu duoc thay.</summary>
    public static Func<DateTime> BayGioUtc { get; set; } = () => DateTime.UtcNow;

    // TV1: thong bao tieng Viet khi dang bi tam khoa, ghi so phut con lai (lam tron len, toi thieu 1)
    public static string ThongBaoKhoa(DateTime? khoaDenUtc)
    {
        var con = khoaDenUtc == null ? ThoiGianKhoa : khoaDenUtc.Value - BayGioUtc();
        var phut = Math.Max(1, (int)Math.Ceiling(con.TotalMinutes));
        return $"Bạn đã nhập sai mật khẩu quá {SoLanSaiToiDa} lần nên tài khoản bị tạm khóa. Vui lòng thử lại sau {phut} phút.";
    }

    // TV1: ghi nhan 1 lan sai cho (bang, ma): tang bo dem, du nguong thi dat KhoaDen va dem ve 0 (1 cau UPDATE nguyen tu, chong dua nhau); tra ve KhoaDen neu VUA bi khoa
    internal static DateTime? GhiLanSai(string bang, string cotKhoa, int ma)
    {
        var bayGio = BayGioUtc();
        var dt = DbHelper.ExecuteQuery($@"
            UPDATE {bang} SET
                SoLanSaiLienTiep = CASE WHEN SoLanSaiLienTiep + 1 >= @max THEN 0 ELSE SoLanSaiLienTiep + 1 END,
                KhoaDen          = CASE WHEN SoLanSaiLienTiep + 1 >= @max THEN @den ELSE NULL END
            OUTPUT inserted.KhoaDen
            WHERE {cotKhoa} = @ma",
            new SqlParameter("@max", SoLanSaiToiDa),
            new SqlParameter("@den", bayGio + ThoiGianKhoa),
            new SqlParameter("@ma", ma));
        if (dt.Rows.Count == 0 || dt.Rows[0][0] is not DateTime den) return null;
        return den > bayGio ? den : null;
    }

    // TV1: dang nhap dung: dat lai bo dem va KhoaDen (khong goi BaoDuLieuThayDoi vi day khong phai du lieu hien thi, tranh lam moi cache moi lan dang nhap)
    internal static void DatLai(string bang, string cotKhoa, int ma)
    {
        using var conn = DbHelper.TaoKetNoi();
        using var cmd = new SqlCommand($"UPDATE {bang} SET SoLanSaiLienTiep = 0, KhoaDen = NULL WHERE {cotKhoa} = @ma", conn);
        cmd.Parameters.AddWithValue("@ma", ma);
        conn.Open();
        cmd.ExecuteNonQuery();
    }
}
