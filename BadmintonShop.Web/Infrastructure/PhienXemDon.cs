namespace BadmintonShop.Web.Infrastructure;

/// <summary>Ten khoa session quyen xem don vang lai / tra cuu, gom mot cho de dat va xoa dong bo.</summary>
public static class PhienXemDon
{
    public const string GuestHDKey = "Checkout.GuestMaHD";
    public const string GuestKHKey = "Checkout.GuestMaKH";
    public const string TraCuuHDKey = "TraCuu.MaHD";
    public const string TraCuuKHKey = "TraCuu.MaKH";
    public const string SdtChoOtpKey = "TraCuu.SdtChoOtp";       // SDT dang cho nhap OTP
    public const string SdtDaXacThucKey = "TraCuu.SdtDaXacThuc"; // SDT da qua OTP -> xem duoc moi don vang lai cua SDT
    public const string OtpDemoKey = "TraCuu.OtpDemo";
    public const string GuiLucKey = "TraCuu.GuiLuc";
    // KHONG xoa: SoLanSai / KhoaDen (bo dem chong do)
    public const string SoLanSaiKey = "TraCuu.SoLanSai";
    public const string KhoaDenKey = "TraCuu.KhoaDen";

    // TV1: xoa moi quyen xem don vang lai trong phien (dang nhap/dang xuat), giu bo dem chong do
    public static void XoaQuyen(ISession s)
    {
        foreach (var k in new[] { GuestHDKey, GuestKHKey, TraCuuHDKey, TraCuuKHKey, SdtChoOtpKey, SdtDaXacThucKey, OtpDemoKey, GuiLucKey })
            s.Remove(k);
    }
}
