
using System.ComponentModel.DataAnnotations;

namespace BadmintonShop.Web.Models;

public class HoSoViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(100, ErrorMessage = "Họ tên tối đa 100 ký tự")]
    [Display(Name = "Họ và tên")]
    public string HoTen { get; set; } = string.Empty;

    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [SoDienThoaiVN]
    [StringLength(20, ErrorMessage = "Số điện thoại tối đa 20 ký tự")]
    [Display(Name = "Số điện thoại")]
    public string? SDT { get; set; }

    [StringLength(255, ErrorMessage = "Địa chỉ tối đa 255 ký tự")]
    [Display(Name = "Địa chỉ chi tiết")]
    public string? DiaChi { get; set; }

    [StringLength(100, ErrorMessage = "Tỉnh/Thành phố không hợp lệ")]
    [Display(Name = "Tỉnh/Thành phố")]
    public string? TinhThanh { get; set; }

    [StringLength(100, ErrorMessage = "Phường/Xã không hợp lệ")]
    [Display(Name = "Phường/Xã")]
    public string? PhuongXa { get; set; }
}
