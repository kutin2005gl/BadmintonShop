using System.ComponentModel.DataAnnotations;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Web.Models;

/// <summary>Kiem tra SDT di dong VN bang ham dung chung cua Core. De trong thi hop le (truong tuy chon).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class SoDienThoaiVNAttribute : ValidationAttribute
{
    public SoDienThoaiVNAttribute() : base(KiemTraDuLieu.ThongBaoSdtKhongHopLe) { }

    // TV1: hop le khi de trong hoac la SDT di dong VN (03/05/07/08/09, chap nhan +84, 84, dau cach, cham)
    public override bool IsValid(object? value)
        => value is not string s || string.IsNullOrWhiteSpace(s) || KiemTraDuLieu.LaSdtDiDongVN(s);
}
