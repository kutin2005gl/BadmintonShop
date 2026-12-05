
using System.Data;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using Microsoft.Data.SqlClient;

namespace BadmintonShop.Core.DataAccess;

public class DanhGiaRepository
{
    // Lấy các đánh giá đã duyệt của một sản phẩm
    public List<DanhGia> LayTheoSanPham(int maSP)
    {
        const string sql = @"
            SELECT MaDG, MaSP, MaKH, SoSao,
                   NoiDung, NgayDanhGia, TrangThai
            FROM dbo.DanhGiaSanPham
            WHERE MaSP = @maSP
              AND TrangThai = N'Đã duyệt'
            ORDER BY NgayDanhGia DESC, MaDG DESC";

        var dt = DbHelper.ExecuteQuery(
            sql,
            new SqlParameter("@maSP", maSP)
        );

        return dt.AsEnumerable()
                 .Select(Map)
                 .ToList();
    }

    // TV1: khách gửi đánh giá mới; mỗi khách chỉ 1 đánh giá cho mỗi sản phẩm, gửi lại thì báo "Bạn đã đánh giá sản phẩm này."
    public void ThemDanhGia(
        int maSP,
        int maKH,
        int soSao,
        string? noiDung)
    {
        if (maSP <= 0 || maKH <= 0)
            throw new ArgumentException(
                "Thông tin sản phẩm hoặc khách hàng không hợp lệ."
            );

        if (soSao < 1 || soSao > 5)
            throw new ArgumentException(
                "Số sao phải từ 1 đến 5."
            );

        noiDung = noiDung?.Trim();

        if (noiDung?.Length > 1000)
            throw new ArgumentException(
                "Nội dung đánh giá không được quá 1000 ký tự."
            );

        const string sql = @"
            INSERT INTO dbo.DanhGiaSanPham
                (MaSP, MaKH, SoSao, NoiDung, TrangThai)
            VALUES
                (@maSP, @maKH, @soSao, @noiDung, N'Chờ duyệt')";

        try
        {
            DbHelper.ExecuteNonQuery(
                sql,
                new SqlParameter("@maSP", maSP),
                new SqlParameter("@maKH", maKH),
                new SqlParameter("@soSao", soSao),
                new SqlParameter("@noiDung",
                    DbHelper.GiaTriHoacNull(noiDung))
            );
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)   // UQ_DanhGia_KH_SP: trùng (khách, sản phẩm), kể cả 2 lần gửi cùng lúc
        {
            throw new ArgumentException("Bạn đã đánh giá sản phẩm này.");
        }
    }

    // TV1: lấy đánh giá của chính khách cho sản phẩm (mọi trạng thái) để điền sẵn form sửa; chưa đánh giá trả về null
    public DanhGia? LayCuaKhach(int maKH, int maSP)
    {
        const string sql = @"
            SELECT MaDG, MaSP, MaKH, SoSao,
                   NoiDung, NgayDanhGia, TrangThai
            FROM dbo.DanhGiaSanPham
            WHERE MaKH = @maKH AND MaSP = @maSP";

        var dt = DbHelper.ExecuteQuery(
            sql,
            new SqlParameter("@maKH", maKH),
            new SqlParameter("@maSP", maSP));

        return dt.Rows.Count == 0 ? null : Map(dt.Rows[0]);
    }

    // TV1: khách sửa đánh giá của chính mình (khóa theo MaKH+MaSP), đưa về "Chờ duyệt" và cập nhật ngày; không có dòng của khách thì từ chối
    public void SuaDanhGia(
        int maSP,
        int maKH,
        int soSao,
        string? noiDung)
    {
        if (maSP <= 0 || maKH <= 0)
            throw new ArgumentException(
                "Thông tin sản phẩm hoặc khách hàng không hợp lệ."
            );

        if (soSao < 1 || soSao > 5)
            throw new ArgumentException(
                "Số sao phải từ 1 đến 5."
            );

        noiDung = noiDung?.Trim();

        if (noiDung?.Length > 1000)
            throw new ArgumentException(
                "Nội dung đánh giá không được quá 1000 ký tự."
            );

        const string sql = @"
            UPDATE dbo.DanhGiaSanPham
            SET SoSao = @soSao,
                NoiDung = @noiDung,
                NgayDanhGia = GETDATE(),
                TrangThai = N'Chờ duyệt'
            WHERE MaKH = @maKH AND MaSP = @maSP";

        int soDong = DbHelper.ExecuteNonQuery(
            sql,
            new SqlParameter("@soSao", soSao),
            new SqlParameter("@noiDung",
                DbHelper.GiaTriHoacNull(noiDung)),
            new SqlParameter("@maKH", maKH),
            new SqlParameter("@maSP", maSP)
        );

        if (soDong == 0)
            throw new ArgumentException(
                "Bạn chưa có đánh giá cho sản phẩm này để sửa."
            );
    }

    // SV2: chỉ khách đã mua sản phẩm này (đơn Hoàn thành) mới được đánh giá
    public bool KhachDaMuaSanPham(int maKH, int maSP)
    {
        const string sql = @"
        SELECT COUNT(*)
        FROM dbo.HoaDon hd
        JOIN dbo.ChiTietHoaDon ct ON ct.MaHD = hd.MaHD
        WHERE hd.MaKH = @maKH
          AND ct.MaSP = @maSP
          AND hd.TrangThai = N'Hoàn thành'";

        return (int)DbHelper.ExecuteScalar(
            sql,
            new SqlParameter("@maKH", maKH),
            new SqlParameter("@maSP", maSP))! > 0;
    }

    // Lấy toàn bộ đánh giá để quản trị viên duyệt
    public List<DanhGia> LayTatCa()
    {
        const string sql = @"
            SELECT MaDG, MaSP, MaKH, SoSao,
                   NoiDung, NgayDanhGia, TrangThai
            FROM dbo.DanhGiaSanPham
            ORDER BY NgayDanhGia DESC, MaDG DESC";

        var dt = DbHelper.ExecuteQuery(sql);

        return dt.AsEnumerable()
                 .Select(Map)
                 .ToList();
    }

    /// <summary>CDX-12: thong bao khi danh gia da bi doi / xu ly giua luc admin tai danh sach va luc bam duyet.</summary>
    public const string ThongBaoXungDot = "Đánh giá đã thay đổi hoặc đã được xử lý, vui lòng tải lại.";

    // TV1: CDX-12 duyet / tu choi danh gia chi khi con "Cho duyet" va dung phien ban admin da xem (NgayDanhGia luc tai danh sach): khach sua danh gia thi ngay doi, UPDATE khong khop dong nao -> tra false (xung dot), khong duyet nham ban chua xem; SEC-04 can quyen ThongKeBinhLuan
    public bool CapNhatTrangThai(int maDG, string trangThai, DateTime ngayDaXem)
    {
        KiemTraQuyen.YeuCau(ChucNang.ThongKeBinhLuan);
        if (trangThai != "Đã duyệt" &&
            trangThai != "Từ chối")
        {
            throw new ArgumentException(
                "Trạng thái đánh giá không hợp lệ."
            );
        }

        const string sql = @"
            UPDATE dbo.DanhGiaSanPham
            SET TrangThai = @trangThai
            WHERE MaDG = @maDG
              AND TrangThai = N'Chờ duyệt'
              AND NgayDanhGia = @ngayDaXem";

        int soDong = DbHelper.ExecuteNonQuery(
            sql,
            new SqlParameter("@trangThai", trangThai),
            new SqlParameter("@maDG", maDG),
            new SqlParameter("@ngayDaXem", SqlDbType.DateTime) { Value = ngayDaXem }
        );

        return soDong > 0;
    }

    // Chuyển dữ liệu SQL thành đối tượng DanhGia
    private static DanhGia Map(DataRow r)
    {
        return new DanhGia
        {
            MaDG = r.Field<int>("MaDG"),
            MaSP = r.Field<int>("MaSP"),
            MaKH = r.Field<int>("MaKH"),
            SoSao = r.Field<int>("SoSao"),
            NoiDung = r.Field<string?>("NoiDung"),
            NgayDanhGia = r.Field<DateTime>("NgayDanhGia"),
            TrangThai = r.Field<string>("TrangThai")!
        };
    }

    // TV1: số đánh giá đang chờ duyệt (số đếm trên thanh bên Desktop)
    public int DemChoDuyet() =>
        Convert.ToInt32(DbHelper.ExecuteScalar("SELECT COUNT(*) FROM dbo.DanhGiaSanPham WHERE TrangThai = N'Chờ duyệt'"));
}
