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

    public const string LienKetMaKHKey = "LienKet.MaKH";
    public const string LienKetSdtKey = "LienKet.SDT";
    public const string LienKetOtpDemoKey = "LienKet.OtpDemo";
    public const string LienKetGuiLucKey = "LienKet.GuiLuc";
    public const string LienKetSoLanSaiKey = "LienKet.SoLanSai";
    public const string LienKetKhoaDenKey = "LienKet.KhoaDen";

    // TV1: Xóa OTP liên kết và thông tin tài khoản đã yêu cầu mã
    public static void XoaOtpLienKet(ISession s)
    {
        foreach (var k in new[] { LienKetMaKHKey, LienKetSdtKey, LienKetOtpDemoKey, LienKetGuiLucKey })
            s.Remove(k);
    }

    // TV1: Xóa quyền xem đơn và trạng thái liên kết khi đăng nhập hoặc đăng xuất
    public static void XoaQuyen(ISession s)
    {
        foreach (var k in new[] { GuestHDKey, GuestKHKey, TraCuuHDKey, TraCuuKHKey, SdtChoOtpKey, SdtDaXacThucKey, OtpDemoKey, GuiLucKey })
            s.Remove(k);

        XoaOtpLienKet(s);   // giu bo dem sai/khoa lien ket nhu tra cuu: dang xuat khong lam moi luot doan OTP
    }
}
