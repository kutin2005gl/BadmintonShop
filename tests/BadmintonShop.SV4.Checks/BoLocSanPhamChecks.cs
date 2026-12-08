using BadmintonShop.Desktop;

// Bo loc san pham (Desktop): khoang gia tu - den, khong can CSDL
internal static partial class Program
{
    // TV1: doc o gia (co dau cham ngan nghin) va so sanh trong khoang, ke ca khi nhap nguoc
    private static void BoLocSanPhamUnit()
    {
        Test("F01 bo loc gia: doc o gia co dau ngan nghin, trong = khong gioi han", () =>
        {
            Eq(1500000m, FrmSanPham.DocGia("1.500.000")!.Value);
            True(FrmSanPham.DocGia("") == null); True(FrmSanPham.DocGia("  ") == null);
        });
        Test("F02 bo loc gia: tu / den / ca hai / nhap nguoc", () =>
        {
            True(FrmSanPham.TrongKhoangGia(500, null, null));
            True(FrmSanPham.TrongKhoangGia(500, 500, null)); True(!FrmSanPham.TrongKhoangGia(499, 500, null));
            True(FrmSanPham.TrongKhoangGia(500, null, 500)); True(!FrmSanPham.TrongKhoangGia(501, null, 500));
            True(FrmSanPham.TrongKhoangGia(700, 500, 1000)); True(!FrmSanPham.TrongKhoangGia(1001, 500, 1000));
            True(FrmSanPham.TrongKhoangGia(700, 1000, 500));
        });
    }
}
