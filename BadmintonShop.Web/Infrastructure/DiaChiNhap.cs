using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BadmintonShop.Web.Infrastructure;

/// <summary>Dia chi nhap tu 3 o: dia chi chi tiet, phuong/xa, tinh/thanh (dung chung Dat hang, Dang ky, Ho so).</summary>
public static class DiaChiNhap
{
    public const int DoDaiToiDa = 255;

    // TV1: gop dia chi chi tiet, phuong/xa, tinh/thanh thanh mot chuoi "chi tiet, phuong, tinh"
    public static string Gop(string? chiTiet, string? phuongXa, string? tinhThanh)
        => string.IsNullOrWhiteSpace(chiTiet)
            ? ""
            : string.Join(", ", new[] { chiTiet, phuongXa, tinhThanh }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));

    // TV1: dia chi ho so (khong bat buoc): bo trong ca 3 o -> null; da nhap thi phai du ca 3 o, gop lai khong qua 255 ky tu
    public static string? KiemTraHoSo(string? chiTiet, string? phuongXa, string? tinhThanh, ModelStateDictionary loi, string oChiTiet)
    {
        bool coChiTiet = !string.IsNullOrWhiteSpace(chiTiet);
        bool coTinh = !string.IsNullOrWhiteSpace(tinhThanh);
        bool coPhuong = !string.IsNullOrWhiteSpace(phuongXa);
        if (!coChiTiet && !coTinh && !coPhuong) return null;

        if (!coTinh) loi.AddModelError("TinhThanh", "Vui lòng chọn Tỉnh/Thành phố.");
        else if (!coPhuong) loi.AddModelError("PhuongXa", "Vui lòng chọn Phường/Xã.");
        if (!coChiTiet) loi.AddModelError(oChiTiet, "Vui lòng nhập số nhà, tên đường.");
        if (!coTinh || !coPhuong || !coChiTiet) return null;

        var diaChi = Gop(chiTiet, phuongXa, tinhThanh);
        if (diaChi.Length > DoDaiToiDa)
        {
            loi.AddModelError(oChiTiet, $"Địa chỉ tối đa {DoDaiToiDa} ký tự (tính cả phường/xã, tỉnh/thành).");
            return null;
        }
        return diaChi;
    }
}
