namespace BadmintonShop.Core.Models;

/// <summary>Bang KhachHang</summary>
public class KhachHang
{
    public int MaKH { get; set; }
    public string HoTen { get; set; } = "";
    public string? SDT { get; set; }
    public string Email { get; set; } = "";
    public string MatKhau { get; set; } = "";  // chuoi bam BCrypt
    public string? DiaChi { get; set; }
    public DateTime NgayDangKy { get; set; }
    public bool TrangThai { get; set; }  // false = bi khoa
    public int SoLanSaiLienTiep { get; set; }  // SEC-01: so lan sai mat khau lien tiep
    public DateTime? KhoaDen { get; set; }     // SEC-01: tam khoa dang nhap den moc nay (UTC), null = khong khoa
    public Guid DauBaoMat { get; set; }        // SEC-06: doi khi doi/dat lai mat khau; cookie Web mang dau cu thi bi tu choi
}
