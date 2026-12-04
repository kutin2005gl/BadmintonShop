using System.Net.Mail;
using System.Text.RegularExpressions;

namespace BadmintonShop.Core.Services;

/// <summary>Cac ham kiem tra dinh dang nhap lieu dung chung cho Desktop/Web (SV1).</summary>
public static class KiemTraDuLieu
{
    // TV1: SDT hop le = toan chu so, dai 10-11 ky tu
    public static bool LaSoDienThoai(string? s)
        => !string.IsNullOrEmpty(s) && Regex.IsMatch(s, @"^\d{10,11}$");

    /// <summary>Thong bao loi chung cho SDT di dong VN khong hop le (Web va Core dung chung).</summary>
    public const string ThongBaoSdtKhongHopLe = "Số điện thoại không hợp lệ (10 số, bắt đầu bằng 03, 05, 07, 08 hoặc 09).";

    // TV1: chuan hoa SDT di dong VN ve 0xxxxxxxxx: bo khoang trang/dau cham/gach/ngoac, +84 hoac 84 -> 0; sai dinh dang (khong phai 10 so dau 03/05/07/08/09) tra ve null
    public static string? ChuanHoaSdtDiDong(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim();
        // chi cho phep chu so va cac ky tu phan cach thong thuong, chu cai hay ky tu la -> khong hop le
        if (!Regex.IsMatch(t, @"^\+?[\d\s.\-()]+$")) return null;
        var so = new string(t.Where(char.IsDigit).ToArray());
        if (t.StartsWith('+') && !so.StartsWith("84")) return null;
        if (so.StartsWith("84") && so.Length == 11) so = "0" + so[2..];
        return Regex.IsMatch(so, @"^0[35789]\d{8}$") ? so : null;
    }

    // TV1: true khi chuoi la SDT di dong VN hop le (sau khi chuan hoa)
    public static bool LaSdtDiDongVN(string? s) => ChuanHoaSdtDiDong(s) != null;

    // TV1: email hop le theo MailAddress va phai co dau cham trong ten mien
    public static bool LaEmail(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        try
        {
            var m = new MailAddress(s);
            return m.Address == s && m.Host.Contains('.');
        }
        catch (FormatException) { return false; }
    }
}
