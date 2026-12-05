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

    // TV1: ghi nhan 1 lan sai cho (bang, ma) trong MOT cau UPDATE nguyen tu: khoa dang con hieu luc thi KHONG doi gi (khong xoa, khong rut ngan); chua khoa thi tang bo dem, du nguong thi dat KhoaDen va dem ve 0; OUTPUT tra trang thai sau khi ghi, tra ve KhoaDen neu tai khoan dang bi khoa
    internal static DateTime? GhiLanSai(string bang, string cotKhoa, int ma)
    {
        var bayGio = BayGioUtc();
        // moi ve phai cua SET deu doc gia tri CU cua dong, nen cac CASE ben duoi nhat quan voi nhau
        var dt = DbHelper.ExecuteQuery($@"
            UPDATE {bang} SET
                SoLanSaiLienTiep = CASE WHEN KhoaDen > @now THEN SoLanSaiLienTiep
                                        WHEN SoLanSaiLienTiep + 1 >= @max THEN 0 ELSE SoLanSaiLienTiep + 1 END,
                KhoaDen          = CASE WHEN KhoaDen > @now THEN KhoaDen
                                        WHEN SoLanSaiLienTiep + 1 >= @max THEN @den ELSE NULL END
            OUTPUT inserted.KhoaDen
            WHERE {cotKhoa} = @ma",
            new SqlParameter("@now", bayGio),
            new SqlParameter("@max", SoLanSaiToiDa),
            new SqlParameter("@den", bayGio + ThoiGianKhoa),
            new SqlParameter("@ma", ma));
        if (dt.Rows.Count == 0 || dt.Rows[0][0] is not DateTime den) return null;
        return den > bayGio ? den : null;
    }

    // TV1: dang nhap dung: chi dat lai bo dem + KhoaDen khi KHONG co khoa con hieu luc (dieu kien nam ngay trong UPDATE); tra ve true neu trang thai hien hanh xac nhan khong khoa, false neu vua bi request khac khoa (khoaDen = moc khoa, null neu dong khong con). Khong goi BaoDuLieuThayDoi de khong lam moi cache moi lan dang nhap
    internal static bool DatLaiNeuKhongKhoa(string bang, string cotKhoa, int ma, out DateTime? khoaDen)
    {
        khoaDen = null;
        var bayGio = BayGioUtc();
        using var conn = DbHelper.TaoKetNoi();
        conn.Open();
        using (var cmd = new SqlCommand($@"UPDATE {bang} SET SoLanSaiLienTiep = 0, KhoaDen = NULL
                                           WHERE {cotKhoa} = @ma AND (KhoaDen IS NULL OR KhoaDen <= @now)", conn))
        {
            cmd.Parameters.AddWithValue("@ma", ma);
            cmd.Parameters.AddWithValue("@now", bayGio);
            if (cmd.ExecuteNonQuery() > 0) return true;
        }
        using var doc = new SqlCommand($"SELECT KhoaDen FROM {bang} WHERE {cotKhoa} = @ma", conn);
        doc.Parameters.AddWithValue("@ma", ma);
        khoaDen = doc.ExecuteScalar() as DateTime?;
        return false;
    }
}
