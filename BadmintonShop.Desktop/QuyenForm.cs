using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

/// <summary>
/// Chan mo form khi nguoi dang dang nhap khong du quyen (SV1 - ROADMAP 2.1).
/// An menu chua du: form van co the bi mo tu cho khac, nen moi form tu kiem lai trong OnLoad.
/// </summary>
internal static class QuyenForm
{
    // TV1: kiem tra quyen dung nhom chuc nang; CDX-03 truoc het doi chieu lai CSDL (tai khoan bi khoa / doi vai tro luc dang mo app co hieu luc ngay, bi khoa thi dua ve man hinh dang nhap); khong du quyen thi bao va tra ve false
    public static bool DuQuyen(ChucNang chucNang)
    {
        bool conHieuLuc, coPhien = PhienDangNhap.DaDangNhap;
        try { conHieuLuc = PhienDangNhap.XacThucLai(); }
        catch (Exception ex)
        {
            // khong doi chieu duoc (mat ket noi CSDL...): tu choi thao tac thay vi mac dinh cho phep
            MessageBox.Show(LoiCsdl.ThongBao(ex), "Phân quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        if (coPhien && !conHieuLuc)
        {
            MessageBox.Show("Tài khoản đã bị khóa hoặc không còn tồn tại. Vui lòng đăng nhập lại.", "Phân quyền",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            // phien da bi xoa: dong form chinh de Program.cs hien lai man hinh dang nhap
            Application.OpenForms.OfType<FrmMain>().FirstOrDefault()?.DangXuatBatBuoc();
            return false;
        }
        if (PhienDangNhap.CoQuyen(chucNang)) return true;
        MessageBox.Show("Bạn không có quyền sử dụng chức năng này.", "Phân quyền",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    // TV1: dung trong OnLoad cua form - khong du quyen thi bao va dong form, tra ve false
    public static bool KiemTraKhiMo(Form form, ChucNang chucNang)
    {
        if (DuQuyen(chucNang)) return true;
        // OnLoad runs in the initial display call. Queue the denial close after that call returns;
        // an owner may already have closed the form before the posted delegate is dispatched.
        LifecycleDiagnostics.Record(form.GetType().Name+" access denied; queue close");
        form.BeginInvoke((Action)(()=> { if(!form.IsDisposed && !form.Disposing && form.IsHandleCreated)form.Close(); }));
        return false;
    }
}
