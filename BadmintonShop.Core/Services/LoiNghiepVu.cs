namespace BadmintonShop.Core.Services;

/// <summary>
/// Loi kiem tra du lieu do lop BUS nem ra: Message la cau bao tieng Viet hien nguyen van cho nguoi dung,
/// Truong la ten thuoc tinh bi sai (vd. nameof(NhanVien.HoTen)) de form dua con tro ve dung o nhap.
/// Ke thua ArgumentException nen cac cho dang bat ArgumentException van chay nhu cu.
/// </summary>
public class LoiNghiepVu : ArgumentException
{
    public string? Truong { get; }

    public LoiNghiepVu(string thongBao, string? truong = null) : base(thongBao) => Truong = truong;
}
