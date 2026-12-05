namespace BadmintonShop.Core.Services;

/// <summary>
/// Phien dang nhap Desktop (static, 1 nguoi dung / 1 lan chay app).
/// Cac form lay nguoi dang dang nhap qua day, vd. PhieuNhap.MaNV = PhienDangNhap.MaNV.
/// </summary>
public static class PhienDangNhap
{
    public static int MaTK { get; private set; }
    public static int MaNV { get; private set; }
    public static string TenDangNhap { get; private set; } = "";
    public static string HoTen { get; private set; } = "";
    public static string VaiTro { get; private set; } = "";

    public static bool DaDangNhap => MaTK > 0;

    /// <summary>true = phien do TaiKhoanRepository.DangNhap mo (co tai khoan that trong CSDL): XacThucLai moi doi chieu lai CSDL.</summary>
    public static bool CoTheXacThucLai { get; private set; }

    // TV1: luu thong tin nguoi dung vao phien sau khi dang nhap thanh cong (xacThucLaiVoiCsdl chi bat khi la tai khoan that)
    public static void BatDau(int maTK, int maNV, string tenDangNhap, string hoTen, string vaiTro, bool xacThucLaiVoiCsdl = false)
    {
        MaTK        = maTK;
        MaNV        = maNV;
        TenDangNhap = tenDangNhap;
        HoTen       = hoTen;
        VaiTro      = vaiTro;
        CoTheXacThucLai = xacThucLaiVoiCsdl && maTK > 0;
    }

    // TV1: xoa thong tin phien khi dang xuat
    public static void DangXuat() => BatDau(0, 0, "", "", "");

    // TV1: CDX-03 doi chieu phien voi CSDL tai thao tac quan trong: tai khoan bi khoa / bi xoa thi xoa phien va tra false; doi vai tro thi cap nhat vai tro moi ngay (khong can dang nhap lai); loi CSDL thi nem ra (khong mac dinh cho phep)
    public static bool XacThucLai()
    {
        if (!DaDangNhap) return false;
        if (!CoTheXacThucLai) return true;   // phien thu nghiem / khong gan voi tai khoan that: giu hanh vi cu
        var tk = new DataAccess.TaiKhoanRepository().LayTheoMa(MaTK);
        if (tk == null || !tk.TrangThai)
        {
            DangXuat();
            return false;
        }
        VaiTro = tk.VaiTro;
        return true;
    }

    // TV1: kiem tra nguoi dang dang nhap co quyen dung nhom chuc nang hay khong
    public static bool CoQuyen(ChucNang chucNang) => DaDangNhap && PhanQuyen.CoQuyen(VaiTro, chucNang);
}
