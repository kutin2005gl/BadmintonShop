using System.Data;

namespace BadmintonShop.Core.Services;

public static class LocKhachHang
{
    private static readonly HashSet<string> Truong = ["DiaChi", "NgayDangKy", "TongMua", "SoDon", "TrangThai"];

    // TV1: Biên dịch nhóm hai điều kiện và điều kiện ngoài nhóm, đồng thời tạo câu mô tả.
    public static (Func<DataRow, bool> KiemTra, string MoTa) Tao(DataTable nguon, DieuKienLoc mot,
        DieuKienLoc? hai = null, string noiNhom = "AND", bool phuDinhNhom = false,
        DieuKienLoc? ba = null, string noiNgoai = "AND")
    {
        var nhom = LocNangCao.Tao(nguon, Truong, mot, hai, noiNhom);
        string moTa = hai == null ? MoTaDieuKien(mot) : $"({MoTaDieuKien(mot)} {noiNhom} {MoTaDieuKien(hai)})";
        Func<DataRow, bool> kiemTra = nhom;
        if (phuDinhNhom)
        {
            kiemTra = row => !nhom(row);
            moTa = hai == null ? $"NOT ({moTa})" : $"NOT {moTa}";
        }
        if (ba != null)
        {
            kiemTra = LocNangCao.KetHop(kiemTra, LocNangCao.Tao(nguon, Truong, ba), noiNgoai);
            moTa += $" {noiNgoai} {MoTaDieuKien(ba)}";
        }
        return (kiemTra, moTa);
    }

    // TV1: Hiển thị một điều kiện, bao gồm dấu nháy trong giá trị nhập.
    private static string MoTaDieuKien(DieuKienLoc dieuKien)
    {
        string giaTri = dieuKien.GiaTri.Trim().Replace("'", "''");
        return $"{(dieuKien.PhuDinh ? "NOT " : "")}{dieuKien.Truong} {dieuKien.ToanTu} '{giaTri}'";
    }
}
