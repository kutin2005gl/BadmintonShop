using System.Data;
using System.Security.Cryptography;
using BadmintonShop.Core.Services;
using Microsoft.Data.SqlClient;

namespace BadmintonShop.Core.DataAccess;

/// <summary>Mot dong khach hang da kiem tra tu file Excel (email da chuan hoa chu thuong, SDT dang 0xxxxxxxxx).</summary>
public sealed record KhachHangNhap(string HoTen, string? SDT, string Email, string? DiaChi);

public sealed class NhapKhachHangRepository
{
    // TV1: nhap nhieu khach hang moi tu Excel, all-or-nothing; kiem lai trung email / SDT duoi khoa luc ghi.
    // Mat khau ngau nhien (khach dung "Quen mat khau" tren web de dat mat khau rieng).
    public int ThemMoi(IReadOnlyList<KhachHangNhap> rows)
    {
        KiemTraQuyen.YeuCau(ChucNang.DonHangPOS);
        if (rows.Count is < 1 or > 1000) throw new ArgumentException("Nhập từ 1 đến 1000 khách hàng mỗi lần.");
        // bam 1 lan mot chuoi ngau nhien roi bo chuoi goc: khong ai dang nhap duoc cho toi khi khach dat lai mat khau (BCrypt cham, khong bam lai tung dong)
        var matKhauKhoa = MatKhauHelper.BamMatKhau(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));
        return DbHelper.ExecuteTransaction((connection, transaction) =>
        {
            foreach (var row in rows)
            {
                var ten = row.HoTen.Trim();
                var email = row.Email.Trim().ToLowerInvariant();
                var sdt = KhachHangRepository.ChuanHoaSDT(row.SDT);
                if (ten.Length is < 1 or > 100 || email.Length > 100 || !KiemTraDuLieu.LaEmail(email)
                    || (!string.IsNullOrWhiteSpace(row.SDT) && sdt == null) || row.DiaChi?.Length > 255
                    || KhachHangRepository.LaEmailVangLai(email))
                    throw new ArgumentException("Dữ liệu khách hàng không hợp lệ. Hãy xem trước lại.");
                using var cmd = new SqlCommand(@"
                    IF EXISTS(SELECT 1 FROM KhachHang WITH(UPDLOCK,HOLDLOCK) WHERE Email=@email)
                        THROW 50001,N'Có email đã được đăng ký trong lúc nhập. Hãy xem trước lại.',1;
                    IF @sdt IS NOT NULL AND EXISTS(SELECT 1 FROM KhachHang WITH(UPDLOCK,HOLDLOCK)
                        WHERE LOWER(Email) NOT LIKE N'%' + @duoi
                          AND REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(SDT,' ',''),'-',''),'.',''),'+',''),'(',''),')','') IN (@sdt, @sdt84))
                        THROW 50001,N'Có số điện thoại đã thuộc khách khác trong lúc nhập. Hãy xem trước lại.',1;
                    INSERT KhachHang(HoTen,SDT,Email,MatKhau,DiaChi) VALUES(@ten,@sdt,@email,@mk,@dc);", connection, transaction);
                cmd.Parameters.AddWithValue("@email", email);
                cmd.Parameters.AddWithValue("@sdt", DbHelper.GiaTriHoacNull(sdt));
                cmd.Parameters.AddWithValue("@sdt84", sdt == null ? DBNull.Value : "84" + sdt[1..]);
                cmd.Parameters.AddWithValue("@duoi", KhachHangRepository.DuoiEmailVangLai);
                cmd.Parameters.AddWithValue("@ten", ten);
                cmd.Parameters.AddWithValue("@mk", matKhauKhoa);
                cmd.Parameters.AddWithValue("@dc", string.IsNullOrWhiteSpace(row.DiaChi) ? DBNull.Value : row.DiaChi.Trim());
                cmd.ExecuteNonQuery();
            }
            return rows.Count;
        }, IsolationLevel.Serializable);
    }
}
