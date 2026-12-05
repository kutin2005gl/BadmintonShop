using System.Data;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using Microsoft.Data.SqlClient;

namespace BadmintonShop.Core.DataAccess;

/// <summary>
/// Truy xuat bang TaiKhoan (tai khoan nhan vien dang nhap Desktop) - SV1.
/// Mat khau luon bam bang MatKhauHelper truoc khi luu, KHONG luu mat khau tho.
/// DangNhap: kiem mat khau BCrypt + chan TK bi khoa, thanh cong thi luu vao PhienDangNhap.
/// </summary>
public class TaiKhoanRepository
{
    private const string Cot = "MaTK, TenDangNhap, MatKhau, VaiTro, MaNV, TrangThai";

    // TV1: lay tat ca tai khoan, sap xep theo ten dang nhap
    public List<TaiKhoan> LayTatCa()
        => DbHelper.ExecuteQuery($"SELECT {Cot} FROM TaiKhoan ORDER BY TenDangNhap")
                   .AsEnumerable().Select(Map).ToList();

    // TV1: lay danh sach tai khoan kem ho ten, chuc vu nhan vien (de do len DataGridView)
    public DataTable LayDanhSachHienThi()
        => DbHelper.ExecuteQuery(@"SELECT tk.MaTK, tk.TenDangNhap, tk.VaiTro, tk.TrangThai,
                                          nv.MaNV, nv.HoTen, nv.ChucVu
                                   FROM TaiKhoan tk JOIN NhanVien nv ON nv.MaNV = tk.MaNV
                                   ORDER BY tk.TenDangNhap");

    // TV1: lay 1 tai khoan theo ma, khong co tra ve null
    public TaiKhoan? LayTheoMa(int maTK)
        => LayMot($"SELECT {Cot} FROM TaiKhoan WHERE MaTK = @gt", maTK);

    // TV1: lay tai khoan theo ten dang nhap (dung cho dang nhap), khong co tra ve null
    public TaiKhoan? LayTheoTenDangNhap(string tenDangNhap)
        => LayMot($"SELECT {Cot} FROM TaiKhoan WHERE TenDangNhap = @gt", tenDangNhap);

    // TV1: lay tai khoan cua 1 nhan vien (moi NV toi da 1 TK), khong co tra ve null
    public TaiKhoan? LayTheoMaNV(int maNV)
        => LayMot($"SELECT {Cot} FROM TaiKhoan WHERE MaNV = @gt", maNV);

    // TV1: kiem tra ten dang nhap da bi dung chua
    public bool TenDangNhapDaTonTai(string tenDangNhap)
        => (int)DbHelper.ExecuteScalar("SELECT COUNT(*) FROM TaiKhoan WHERE TenDangNhap = @ten",
                                       new SqlParameter("@ten", tenDangNhap))! > 0;

    // TV1: cap tai khoan moi cho nhan vien, bam mat khau tho truoc khi luu, tra ve MaTK
    public int Them(TaiKhoan tk, string matKhauTho)
    {
        KiemTraQuyen.YeuCau(ChucNang.NhanVienTaiKhoan);
        const string sql = @"INSERT INTO TaiKhoan (TenDangNhap, MatKhau, VaiTro, MaNV, TrangThai)
                             VALUES (@ten, @mk, @vt, @nv, @tt);
                             SELECT CAST(SCOPE_IDENTITY() AS INT);";
        return (int)DbHelper.ExecuteScalar(sql,
            new SqlParameter("@ten", tk.TenDangNhap),
            new SqlParameter("@mk",  MatKhauHelper.BamMatKhau(matKhauTho)),
            new SqlParameter("@vt",  tk.VaiTro),
            new SqlParameter("@nv",  tk.MaNV),
            new SqlParameter("@tt",  tk.TrangThai))!;
    }

    // TV1: doi vai tro (ADMIN / QUANLY / NHANVIEN / KHO) cua tai khoan; SEC-04 can quyen NhanVienTaiKhoan
    public bool DoiVaiTro(int maTK, string vaiTro)
    {
        KiemTraQuyen.YeuCau(ChucNang.NhanVienTaiKhoan);
        return DbHelper.ExecuteNonQuery("UPDATE TaiKhoan SET VaiTro = @vt WHERE MaTK = @ma",
                                        new SqlParameter("@vt", vaiTro), new SqlParameter("@ma", maTK)) > 0;
    }

    // TV1: khoa (false) hoac mo khoa (true) tai khoan; SEC-04 can quyen NhanVienTaiKhoan
    public bool DoiTrangThai(int maTK, bool hoatDong)
    {
        KiemTraQuyen.YeuCau(ChucNang.NhanVienTaiKhoan);
        return DbHelper.ExecuteNonQuery("UPDATE TaiKhoan SET TrangThai = @tt, SoLanSaiLienTiep = CASE WHEN @tt = 1 THEN 0 ELSE SoLanSaiLienTiep END, KhoaDen = CASE WHEN @tt = 1 THEN NULL ELSE KhoaDen END WHERE MaTK = @ma",
                                        new SqlParameter("@tt", hoatDong), new SqlParameter("@ma", maTK)) > 0;
    }

    // TV1: dat lai mat khau tai khoan voi quyen NhanVienTaiKhoan
    public bool DatMatKhau(int maTK, string matKhauMoiTho)
    {
        KiemTraQuyen.YeuCau(ChucNang.NhanVienTaiKhoan);
        return GhiMatKhau(maTK, matKhauMoiTho);
    }

    // TV1: Lưu mật khẩu; khi tự đổi chỉ cập nhật tài khoản hoạt động có mật khẩu cũ khớp.
    private static bool GhiMatKhau(int maTK, string matKhauMoiTho, string? hashCu = null)
    {
        const string sql = @"UPDATE TaiKhoan SET MatKhau = @mk, SoLanSaiLienTiep = 0, KhoaDen = NULL
                             WHERE MaTK = @ma AND (@hashCu IS NULL OR (TrangThai = 1 AND MatKhau COLLATE Latin1_General_100_BIN2 = @hashCu))";
        return DbHelper.ExecuteNonQuery(sql,
            new SqlParameter("@mk", SqlDbType.VarChar, 255) { Value = MatKhauHelper.BamMatKhau(matKhauMoiTho) },
            new SqlParameter("@ma", maTK),
            new SqlParameter("@hashCu", SqlDbType.VarChar, 255) { Value = (object?)hashCu ?? DBNull.Value }) > 0;
    }

    // Chuoi bam gia de ten dang nhap khong ton tai cung ton thoi gian BCrypt nhu ten co that
    private static readonly Lazy<string> HashGia = new(() => MatKhauHelper.BamMatKhau(Guid.NewGuid().ToString("N")));

    // TV1: dang nhap Desktop (khong can biet gio khoa); xem ban day du ben duoi
    public KetQuaDangNhap DangNhap(string tenDangNhap, string matKhau)
        => DangNhap(tenDangNhap, matKhau, out _);

    // TV1: dang nhap Desktop - kiem tra ten DN + mat khau BCrypt; SEC-01 sai du 5 lan lien tiep thi tam khoa 15 phut (khoaDenUtc), dang khoa thi mat khau dung cung bi tu choi; dung thi dat lai bo dem; chan TK bi khoa, thanh cong thi mo PhienDangNhap
    public KetQuaDangNhap DangNhap(string tenDangNhap, string matKhau, out DateTime? khoaDenUtc)
    {
        khoaDenUtc = null;
        var dt = DbHelper.ExecuteQuery(
            @"SELECT tk.MaTK, tk.TenDangNhap, tk.MatKhau, tk.VaiTro, tk.MaNV, tk.TrangThai, tk.SoLanSaiLienTiep, tk.KhoaDen, nv.HoTen
              FROM TaiKhoan tk JOIN NhanVien nv ON nv.MaNV = tk.MaNV
              WHERE tk.TenDangNhap = @ten",
            new SqlParameter("@ten", tenDangNhap.Trim()));
        if (dt.Rows.Count == 0)
        {
            MatKhauHelper.KiemTra(matKhau, HashGia.Value);
            return KetQuaDangNhap.SaiThongTin;
        }

        var r  = dt.Rows[0];
        var tk = Map(r);
        var khoaDen = r.Field<DateTime?>("KhoaDen");
        // dang bi tam khoa: tu choi ngay, khong kiem mat khau
        if (khoaDen is { } den && den > ChinhSachKhoaDangNhap.BayGioUtc())
        {
            khoaDenUtc = den;
            return KetQuaDangNhap.TamKhoa;
        }
        if (!MatKhauHelper.KiemTra(matKhau, tk.MatKhau))
        {
            khoaDenUtc = ChinhSachKhoaDangNhap.GhiLanSai("TaiKhoan", "MaTK", tk.MaTK);
            return khoaDenUtc != null ? KetQuaDangNhap.TamKhoa : KetQuaDangNhap.SaiThongTin;
        }
        // dung mat khau: chi thanh cong neu trang thai HIEN HANH xac nhan khong khoa; neu request khac vua khoa thi van tu choi va khong mo phien
        if (!ChinhSachKhoaDangNhap.DatLaiNeuKhongKhoa("TaiKhoan", "MaTK", tk.MaTK, out khoaDenUtc))
            return khoaDenUtc != null ? KetQuaDangNhap.TamKhoa : KetQuaDangNhap.SaiThongTin;
        // kiem mat khau truoc, de nguoi sai mat khau khong biet duoc TK co bi khoa hay khong
        if (!tk.TrangThai) return KetQuaDangNhap.BiKhoa;

        PhienDangNhap.BatDau(tk.MaTK, tk.MaNV, tk.TenDangNhap, r.Field<string>("HoTen")!, tk.VaiTro, xacThucLaiVoiCsdl: true);
        return KetQuaDangNhap.ThanhCong;
    }

    // TV1: Cho tài khoản nhân viên hoạt động tự đổi mật khẩu sau khi xác minh mật khẩu cũ.
    public bool DoiMatKhau(int maTK, string matKhauCu, string matKhauMoi)
    {
        if (!PhienDangNhap.DaDangNhap)
            throw new UnauthorizedAccessException("Bạn cần đăng nhập để đổi mật khẩu.");
        if (maTK != PhienDangNhap.MaTK)
            throw new UnauthorizedAccessException("Bạn chỉ có quyền tự đổi mật khẩu của chính mình.");

        var tk = LayTheoMa(maTK);
        if (tk == null)
            throw new UnauthorizedAccessException("Tài khoản đang đăng nhập không còn tồn tại.");
        const string loiBiKhoa = "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.";
        if (!tk.TrangThai)
            throw new UnauthorizedAccessException(loiBiKhoa);
        if (!MatKhauHelper.KiemTra(matKhauCu, tk.MatKhau))
            throw new ArgumentException("Mật khẩu hiện tại không đúng.");

        if (GhiMatKhau(maTK, matKhauMoi, tk.MatKhau))
            return true;
        if (LayTheoMa(maTK)?.TrangThai == false)
            throw new UnauthorizedAccessException(loiBiKhoa);
        return false;
    }

    // TV1: chay cau SELECT tra ve toi da 1 tai khoan theo 1 tham so @gt
    private static TaiKhoan? LayMot(string sql, object giaTri)
    {
        var dt = DbHelper.ExecuteQuery(sql, new SqlParameter("@gt", giaTri));
        return dt.Rows.Count == 0 ? null : Map(dt.Rows[0]);
    }

    // TV1: chuyen 1 dong DataRow thanh doi tuong TaiKhoan
    private static TaiKhoan Map(DataRow r) => new()
    {
        MaTK        = r.Field<int>("MaTK"),
        TenDangNhap = r.Field<string>("TenDangNhap")!,
        MatKhau     = r.Field<string>("MatKhau")!,
        VaiTro      = r.Field<string>("VaiTro")!,
        MaNV        = r.Field<int>("MaNV"),
        TrangThai   = r.Field<bool>("TrangThai"),
    };
}
