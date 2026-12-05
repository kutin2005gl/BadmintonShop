namespace BadmintonShop.Core.Services;

/// <summary>
/// SEC-04: chot phan quyen o tang Core cho cac thao tac GHI cua nhan vien (Desktop). Form van an nut / chan mo form,
/// nhung repository tu kiem lai de mot form bi mo tu cho khac hoac code goi thang repository cung khong vuot duoc vai tro.
/// Doc phien hien tai (PhienDangNhap) va dung lai bang PhanQuyen, khong co quy tac rieng.
/// Chi gan vao ham ghi CHI Desktop dung; Web (khach hang, khong co phien nhan vien) khong di qua cac ham nay.
/// </summary>
public static class KiemTraQuyen
{
    // TV1: SEC-04 yeu cau phien nhan vien hien tai co quyen dung nhom chuc nang; chua dang nhap hoac sai vai tro thi nem UnauthorizedAccessException tieng Viet (khong cham CSDL)
    public static void YeuCau(ChucNang chucNang)
    {
        if (!PhienDangNhap.DaDangNhap)
            throw new UnauthorizedAccessException("Bạn chưa đăng nhập nên không thể thực hiện thao tác này.");
        if (!PhanQuyen.CoQuyen(PhienDangNhap.VaiTro, chucNang))
            throw new UnauthorizedAccessException(
                $"Vai trò {PhanQuyen.TenVaiTro(PhienDangNhap.VaiTro)} không có quyền thực hiện thao tác này.");
    }
}
