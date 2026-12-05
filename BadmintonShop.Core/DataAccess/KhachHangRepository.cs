using System.Data;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using Microsoft.Data.SqlClient;

namespace BadmintonShop.Core.DataAccess;

/// <summary>
/// Truy xuat bang KhachHang - SV1 lam phan dang ky / dang nhap (co che xac thuc Web),
/// SV2 them cac ham ho so, quan ly khach hang... vao CHINH file nay.
/// Email luon luu dang chu thuong, da cat khoang trang. Mat khau luon bam BCrypt.
/// </summary>
public class KhachHangRepository
{
    private const string Cot = "MaKH, HoTen, SDT, Email, MatKhau, DiaChi, NgayDangKy, TrangThai, SoLanSaiLienTiep, KhoaDen, DauBaoMat";

    // TV1: lay 1 khach hang theo ma, khong co tra ve null
    public KhachHang? LayTheoMa(int maKH)
        => LayMot($"SELECT {Cot} FROM KhachHang WHERE MaKH = @gt", maKH);

    // TV1: lay 1 khach hang theo email (khong phan biet hoa thuong), khong co tra ve null
    public KhachHang? LayTheoEmail(string email)
        => LayMot($"SELECT {Cot} FROM KhachHang WHERE Email = @gt", ChuanHoaEmail(email));

    // TV1: kiem tra email da duoc dang ky chua
    public bool EmailDaTonTai(string email)
        => (int)DbHelper.ExecuteScalar("SELECT COUNT(*) FROM KhachHang WHERE Email = @email",
                                       new SqlParameter("@email", ChuanHoaEmail(email)))! > 0;

    // TV1: true khi SDT (so sanh theo dang chuan hoa) dang thuoc ve khach hang KHAC maKH; chi doc, dung khi doi SDT o Ho so
    public bool SdtThuocKhachKhac(string? sdt, int maKH)
    {
        var so = ChuanHoaSDT(sdt);
        if (so == null) return false;
        return (int)DbHelper.ExecuteScalar(@"
            SELECT COUNT(*) FROM KhachHang
            WHERE MaKH <> @ma
              AND REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(SDT,' ',''),'-',''),'.',''),'+',''),'(',''),')','') IN (@a, @b)",
            new SqlParameter("@ma", maKH),
            new SqlParameter("@a", so),
            new SqlParameter("@b", "84" + so[1..]))! > 0;
    }

    // SV2: kiểm tra số điện thoại đã được đăng ký chưa
    public bool SdtDaTonTai(string? sdt)
    {
        if (string.IsNullOrWhiteSpace(sdt)) return false;
        // So sanh theo dang chuan hoa: +84333..., 84333..., 0333... la CUNG MOT so (khach vang lai luu dang 0xxx)
        var so = ChuanHoaSDT(sdt);
        if (so == null)
            return (int)DbHelper.ExecuteScalar(
                "SELECT COUNT(*) FROM KhachHang WHERE SDT = @sdt",
                new SqlParameter("@sdt", sdt.Trim()))! > 0;
        return (int)DbHelper.ExecuteScalar(@"
            SELECT COUNT(*) FROM KhachHang
            WHERE REPLACE(REPLACE(REPLACE(REPLACE(SDT,' ',''),'-',''),'.',''),'+','') IN (@a, @b)",
            new SqlParameter("@a", so),
            new SqlParameter("@b", "84" + so[1..]))! > 0;
    }

    // TV1: dang ky khach hang moi (bam mat khau), tra ve MaKH. Goi EmailDaTonTai truoc de bao loi dep
    public int DangKy(KhachHang kh, string matKhauTho)
    {
        const string sql = @"INSERT INTO KhachHang (HoTen, SDT, Email, MatKhau, DiaChi)
                             VALUES (@ten, @sdt, @email, @mk, @dc);
                             SELECT CAST(SCOPE_IDENTITY() AS INT);";
        return (int)DbHelper.ExecuteScalar(sql,
            new SqlParameter("@ten",   kh.HoTen.Trim()),
            new SqlParameter("@sdt",   DbHelper.GiaTriHoacNull(kh.SDT)),
            new SqlParameter("@email", ChuanHoaEmail(kh.Email)),
            new SqlParameter("@mk",    MatKhauHelper.BamMatKhau(matKhauTho)),
            new SqlParameter("@dc",    DbHelper.GiaTriHoacNull(kh.DiaChi)))!;
    }

    // Chuoi bam gia de email khong ton tai cung ton thoi gian BCrypt nhu email co that (chong do email qua do tre)
    private static readonly Lazy<string> HashGia = new(() => MatKhauHelper.BamMatKhau(Guid.NewGuid().ToString("N")));

    // TV1: dang nhap Web bang email + mat khau (khong can biet gio khoa); xem ban day du ben duoi
    public KetQuaDangNhap DangNhap(string email, string matKhau, out KhachHang? kh)
        => DangNhap(email, matKhau, out kh, out _);

    // TV1: dang nhap Web bang email + mat khau; SEC-01 sai du 5 lan lien tiep thi tam khoa 15 phut (khoaDenUtc), dang khoa thi mat khau dung cung bi tu choi; dung thi dat lai bo dem; chan khach bi khoa; thanh cong tra khach qua 'kh'
    public KetQuaDangNhap DangNhap(string email, string matKhau, out KhachHang? kh, out DateTime? khoaDenUtc)
    {
        kh = null;
        khoaDenUtc = null;
        var tim = LayTheoEmail(email);
        if (tim == null)
        {
            MatKhauHelper.KiemTra(matKhau, HashGia.Value);
            return KetQuaDangNhap.SaiThongTin;
        }
        // dang bi tam khoa: tu choi ngay, KHONG kiem mat khau (mat khau dung cung khong mo duoc, ke tan cong khong biet da doan trung chua)
        if (tim.KhoaDen is { } den && den > ChinhSachKhoaDangNhap.BayGioUtc())
        {
            khoaDenUtc = den;
            return KetQuaDangNhap.TamKhoa;
        }
        if (!MatKhauHelper.KiemTra(matKhau, tim.MatKhau))
        {
            khoaDenUtc = ChinhSachKhoaDangNhap.GhiLanSai("KhachHang", "MaKH", tim.MaKH);
            return khoaDenUtc != null ? KetQuaDangNhap.TamKhoa : KetQuaDangNhap.SaiThongTin;
        }
        // dung mat khau: chi thanh cong neu trang thai HIEN HANH (khong phai ban doc luc dau) xac nhan khong khoa; neu request khac vua khoa thi van tu choi
        if (!ChinhSachKhoaDangNhap.DatLaiNeuKhongKhoa("KhachHang", "MaKH", tim.MaKH, out khoaDenUtc))
            return khoaDenUtc != null ? KetQuaDangNhap.TamKhoa : KetQuaDangNhap.SaiThongTin;
        // kiem mat khau truoc, de nguoi sai mat khau khong biet duoc TK co bi khoa hay khong
        if (!tim.TrangThai) return KetQuaDangNhap.BiKhoa;
        kh = tim;
        return KetQuaDangNhap.ThanhCong;
    }

    // TV1: dat mat khau moi cho khach hang (doi / quen mat khau), bam lai bang BCrypt; SEC-06 doi DauBaoMat de cookie cu het hieu luc, dat lai bo dem khoa
    public bool DatMatKhau(int maKH, string matKhauMoiTho)
        => DatMatKhau(maKH, matKhauMoiTho, out _);

    // TV1: nhu tren nhung tra ve DauBaoMat do CHINH lan ghi nay tao ra (Guid sinh o C#, ghi cung cau UPDATE), de Web cap cookie dung dau do ma khong doc lai bang (tranh nhan nham dau cua lan dat lai dong thoi)
    public bool DatMatKhau(int maKH, string matKhauMoiTho, out Guid dauBaoMat)
    {
        dauBaoMat = Guid.NewGuid();
        return DbHelper.ExecuteNonQuery("UPDATE KhachHang SET MatKhau = @mk, DauBaoMat = @dau, SoLanSaiLienTiep = 0, KhoaDen = NULL WHERE MaKH = @ma",
                                        new SqlParameter("@mk", MatKhauHelper.BamMatKhau(matKhauMoiTho)),
                                        new SqlParameter("@dau", dauBaoMat),
                                        new SqlParameter("@ma", maKH)) > 0;
    }

    // TV1: chuan hoa email: cat khoang trang, doi ve chu thuong

    // SV2: Cap nhat thong tin ho so khach hang
    public bool CapNhatHoSo(int maKH, string hoTen, string? sdt, string? diaChi)
    {
        const string sql = @"
            UPDATE KhachHang
            SET HoTen = @hoTen,
                SDT = @sdt,
                DiaChi = @diaChi
            WHERE MaKH = @maKH
              AND TrangThai = 1";

        return DbHelper.ExecuteNonQuery(
            sql,
            new SqlParameter("@hoTen", hoTen.Trim()),
            new SqlParameter("@sdt", DbHelper.GiaTriHoacNull(sdt)),
            new SqlParameter("@diaChi", DbHelper.GiaTriHoacNull(diaChi)),
            new SqlParameter("@maKH", maKH)
        ) > 0;
    }

    /// <summary>Duoi email gia cho khach vang lai (.invalid = ten mien du phong, khong bao gio gui duoc thu).</summary>
    public const string DuoiEmailVangLai = "@khach.invalid";

    public static bool LaEmailVangLai(string? email)
        => email != null && email.EndsWith(DuoiEmailVangLai, StringComparison.OrdinalIgnoreCase);

    // TV1: chuan hoa SDT ve 0xxxxxxxxx; uy quyen cho KiemTraDuLieu.ChuanHoaSdtDiDong (quy tac duy nhat cho Dang ky, Ho so, Dat hang, tra cuu). Khong hop le tra ve null
    public static string? ChuanHoaSDT(string? sdt) => KiemTraDuLieu.ChuanHoaSdtDiDong(sdt);

    // TV1: chuan hoa SDT de TRA CUU don cu: neu khong dat chuan di dong VN thi van tra theo day chu so (don cu co the luu SDT khong chuan); qua ngan thi null
    public static string? ChuanHoaSdtTraCuu(string? sdt)
    {
        var chuan = ChuanHoaSDT(sdt);
        if (chuan != null) return chuan;
        var so = new string((sdt ?? "").Where(char.IsDigit).ToArray());
        if (so.StartsWith("84") && so.Length > 9) so = "0" + so[2..];
        return so.Length >= 8 && so[0] == '0' ? so : null;
    }

    /// <summary>
    /// Dat hang khong can dang nhap: tim khach theo SDT, chua co thi tao khach moi (email gia, mat khau ngau nhien
    /// nen khong dang nhap duoc cho toi khi khach tu dang ky/quen mat khau). Khong ghi de ho so khach da co.
    /// Tra ve MaKH. Loi nhap lieu nem ArgumentException, khach bi khoa nem InvalidOperationException.
    /// </summary>
    public int LayHoacTaoKhachVangLai(string? hoTen, string? sdt, string? diaChi)
    {
        hoTen = (hoTen ?? "").Trim();
        if (hoTen.Length == 0 || hoTen.Length > 100) throw new ArgumentException("Vui lòng nhập họ tên (tối đa 100 ký tự).");
        var so = ChuanHoaSDT(sdt) ?? throw new ArgumentException(KiemTraDuLieu.ThongBaoSdtKhongHopLe);

        int? Tim()
        {
            // SDT co the da luu o dang +84..., 84..., co dau cach/cham
            var dt = DbHelper.ExecuteQuery(@"
                SELECT TOP 1 MaKH, TrangThai FROM KhachHang
                WHERE REPLACE(REPLACE(REPLACE(REPLACE(SDT,' ',''),'-',''),'.',''),'+','') IN (@a, @b)
                ORDER BY TrangThai DESC, MaKH",
                new SqlParameter("@a", so), new SqlParameter("@b", "84" + so[1..]));
            if (dt.Rows.Count == 0) return null;
            if (!dt.Rows[0].Field<bool>("TrangThai"))
                throw new InvalidOperationException("Số điện thoại này thuộc tài khoản đang bị khóa. Vui lòng liên hệ cửa hàng.");
            return dt.Rows[0].Field<int>("MaKH");
        }

        var co = Tim();
        if (co != null) return co.Value;

        try
        {
            return (int)DbHelper.ExecuteScalar(@"INSERT INTO KhachHang (HoTen, SDT, Email, MatKhau, DiaChi)
                                                 VALUES (@ten, @sdt, @email, @mk, @dc);
                                                 SELECT CAST(SCOPE_IDENTITY() AS INT);",
                new SqlParameter("@ten", hoTen),
                new SqlParameter("@sdt", so),
                new SqlParameter("@email", "khach" + so + DuoiEmailVangLai),
                new SqlParameter("@mk", MatKhauHelper.BamMatKhau(Guid.NewGuid().ToString("N"))),
                new SqlParameter("@dc", DbHelper.GiaTriHoacNull(diaChi)))!;
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)   // hai don dong thoi cung SDT moi: lay khach vua tao
        {
            var vuaTao = Tim();
            if (vuaTao == null) throw;
            return vuaTao.Value;
        }
    }

    // TV1: nang cap khach vang lai (email gia @khach.invalid) thanh tai khoan that: dat email + mat khau cho CHINH khach do
    public bool NangCapKhachVangLai(int maKH, string email, string matKhauTho)
        => NangCapKhachVangLaiDaBam(maKH, email, MatKhauHelper.BamMatKhau(matKhauTho));

    // TV1: tim khach vang lai (con hoat dong, email gia) theo SDT da chuan hoa; khong co tra ve null
    public KhachHang? LayKhachVangLaiTheoSdt(string? sdt)
    {
        var so = ChuanHoaSDT(sdt);
        if (so == null) return null;
        var dt = DbHelper.ExecuteQuery($@"
            SELECT TOP 1 {Cot} FROM KhachHang
            WHERE REPLACE(REPLACE(REPLACE(REPLACE(SDT,' ',''),'-',''),'.',''),'+','') IN (@a, @b)
                  AND TrangThai = 1 AND Email LIKE N'%' + @duoi
            ORDER BY MaKH",
            new SqlParameter("@a", so), new SqlParameter("@b", "84" + so[1..]), new SqlParameter("@duoi", DuoiEmailVangLai));
        return dt.Rows.Count == 0 ? null : LayTheoMa(dt.Rows[0].Field<int>("MaKH"));
    }

    // TV1: nhu NangCapKhachVangLai nhung nhan mat khau DA bam (de khong phai giu mat khau tho trong session)
    public bool NangCapKhachVangLaiDaBam(int maKH, string email, string matKhauDaBam)
        => DbHelper.ExecuteNonQuery(@"UPDATE KhachHang SET Email = @email, MatKhau = @mk, DauBaoMat = NEWID()
                                      WHERE MaKH = @ma AND TrangThai = 1 AND Email LIKE N'%' + @duoi",
                                    new SqlParameter("@email", ChuanHoaEmail(email)),
                                    new SqlParameter("@mk", matKhauDaBam),
                                    new SqlParameter("@ma", maKH),
                                    new SqlParameter("@duoi", DuoiEmailVangLai)) > 0;

    // Danh sach khach hang cho man hinh quan ly (khong tra mat khau): loc theo ten/SDT/email,
    // kem so don va tong tien da mua (khong tinh don huy)
    public DataTable LayDanhSach(string? tuKhoa = null)
    {
        const string sql = @"
            SELECT kh.MaKH, kh.HoTen, kh.SDT, kh.Email, kh.DiaChi, kh.NgayDangKy, kh.TrangThai,
                   COUNT(hd.MaHD) AS SoDon, ISNULL(SUM(hd.TongTien), 0) AS TongMua
            FROM KhachHang kh
            LEFT JOIN HoaDon hd ON hd.MaKH = kh.MaKH AND hd.TrangThai <> N'Đã hủy'
            WHERE @tk = N'' OR kh.HoTen LIKE N'%' + @tk + N'%'
                  OR kh.SDT LIKE N'%' + @tk + N'%' OR kh.Email LIKE N'%' + @tk + N'%'
            GROUP BY kh.MaKH, kh.HoTen, kh.SDT, kh.Email, kh.DiaChi, kh.NgayDangKy, kh.TrangThai
            ORDER BY kh.MaKH DESC";
        return DbHelper.ExecuteQuery(sql, new SqlParameter("@tk", (tuKhoa ?? "").Trim()));
    }

    // TV1: khoa / mo khoa tai khoan khach hang tu Desktop (khach bi khoa khong dang nhap Web duoc); SEC-04 can quyen DonHangPOS
    public bool DatTrangThai(int maKH, bool hoatDong)
    {
        KiemTraQuyen.YeuCau(ChucNang.DonHangPOS);
        return DbHelper.ExecuteNonQuery("UPDATE KhachHang SET TrangThai = @tt, SoLanSaiLienTiep = CASE WHEN @tt = 1 THEN 0 ELSE SoLanSaiLienTiep END, KhoaDen = CASE WHEN @tt = 1 THEN NULL ELSE KhoaDen END WHERE MaKH = @ma",
                                        new SqlParameter("@tt", hoatDong), new SqlParameter("@ma", maKH)) > 0;
    }

    private static string ChuanHoaEmail(string email) => email.Trim().ToLowerInvariant();

    // TV1: chay cau SELECT tra ve toi da 1 khach hang theo 1 tham so @gt
    private static KhachHang? LayMot(string sql, object giaTri)
    {
        var dt = DbHelper.ExecuteQuery(sql, new SqlParameter("@gt", giaTri));
        return dt.Rows.Count == 0 ? null : Map(dt.Rows[0]);
    }

    // TV1: chuyen 1 dong DataRow thanh doi tuong KhachHang
    private static KhachHang Map(DataRow r) => new()
    {
        MaKH       = r.Field<int>("MaKH"),
        HoTen      = r.Field<string>("HoTen")!,
        SDT        = r.Field<string?>("SDT"),
        Email      = r.Field<string>("Email")!,
        MatKhau    = r.Field<string>("MatKhau")!,
        DiaChi     = r.Field<string?>("DiaChi"),
        NgayDangKy = r.Field<DateTime>("NgayDangKy"),
        TrangThai  = r.Field<bool>("TrangThai"),
        SoLanSaiLienTiep = r.Field<int>("SoLanSaiLienTiep"),
        KhoaDen    = r.Field<DateTime?>("KhoaDen"),
        DauBaoMat  = r.Field<Guid>("DauBaoMat"),
    };
}
