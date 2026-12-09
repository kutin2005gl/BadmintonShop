using System.Data;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using ChiTietKhuyenMai = BadmintonShop.Core.DataAccess.KhuyenMaiQuanLyRepository.ChiTietKhuyenMai;

namespace BadmintonShop.Core.Services;

/// <summary>
/// Lop nghiep vu (BUS) cua Khuyen mai (SV3): FrmKhuyenMai -> KhuyenMaiBUS (kiem tra nghiep vu) -> KhuyenMaiQuanLyRepository (chay SQL).
/// Thuc the: chuong trinh khuyen mai (CTKM) va voucher (KM_TheoVoucher). Them / Sua / Xoa / Tim.
/// Repository van goi lai KiemTra lam lop bao ve thu hai; CSDL con CHECK, khoa chinh MaVoucher, ON DELETE CASCADE.
/// </summary>
public class KhuyenMaiBUS
{
    public const int SoMaSinhToiDa = 500;
    private const string KyTuMa = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // bo O, 0, I, 1 de khach khong doc nham
    private static readonly Regex MaVoucherHopLe = new("^[A-Z0-9_-]{3,30}$", RegexOptions.Compiled);
    private static readonly Regex TienToHopLe = new("^[A-Z0-9]{0,10}$", RegexOptions.Compiled);

    private readonly KhuyenMaiQuanLyRepository _repo = new();

    // ===== TIM =====

    // TV3: danh sach chuong trinh kem trang thai tinh san (Dang ap dung / Sap dien ra / Ngung ...)
    public DataTable LayDanhSach() => _repo.LayDanhSach();

    // TV3: lay 1 chuong trinh va chi tiet ca ba nhom de sua
    public CTKM? LayCTKM(int ma) => _repo.LayCTKM(ma);
    public ChiTietKhuyenMai LayChiTietTatCa(int ma) => _repo.LayChiTietTatCa(ma);

    // TV3: nhom cua tab loc: 1 = Dang ap dung, 2 = Sap dien ra, 3 = Da ngung (tat tay hoac het han)
    public static int NhomTrangThai(string? trangThai) => trangThai switch
    {
        "Đang áp dụng" => 1,
        "Sắp diễn ra" => 2,
        _ => 3,
    };

    // TV3: loc danh sach da nap theo tab (0 = tat ca), khong truy van lai CSDL
    public static IEnumerable<DataRow> Loc(DataTable danhSach, int nhom)
        => danhSach.AsEnumerable().Where(r => nhom == 0 || NhomTrangThai(Convert.ToString(r["TrangThai"])) == nhom);

    // ===== THEM / SUA =====

    // TV3: them (MaCTKM = 0) hoac sua chuong trinh: kiem tra quyen + du lieu roi Repository luu trong 1 transaction
    public int Luu(CTKM k, ChiTietKhuyenMai ct)
    {
        KiemTraQuyen.YeuCau(ChucNang.SanPhamDanhMucKhuyenMai);
        KiemTra(k, ct);
        return _repo.Luu(k, ct);
    }

    // TV3: bat / tat chuong trinh (khong xoa du lieu)
    public void DatTrangThai(int ma, bool bat)
    {
        KiemTraQuyen.YeuCau(ChucNang.SanPhamDanhMucKhuyenMai);
        if (ma <= 0) throw new LoiNghiepVu("Hãy chọn một chương trình trong danh sách.");
        _repo.DatTrangThai(ma, bat);
    }

    // ===== XOA =====

    // TV3: xoa chuong trinh; da ap dung cho hoa don thi khong cho xoa (giu lich su), chi duoc Bat/Tat
    public void Xoa(int ma)
    {
        KiemTraQuyen.YeuCau(ChucNang.SanPhamDanhMucKhuyenMai);
        if (ma <= 0) throw new LoiNghiepVu("Hãy chọn một chương trình trong danh sách.");
        var dung = _repo.DemHoaDonDung(ma);
        if (dung > 0)
            throw new InvalidOperationException($"Chương trình đã được áp dụng cho {dung} hóa đơn nên không thể xóa. Hãy chọn “Bật/Tắt” để ngừng áp dụng.");
        _repo.Xoa(ma);
    }

    // ===== KIEM TRA NGHIEP VU =====

    // TV3: loai luu trong CTKM.LoaiKM: 1 nhom -> ten nhom do, tu 2 nhom tro len -> HONHOP
    public static string TinhLoai(ChiTietKhuyenMai ct)
    {
        var co = KhuyenMaiQuanLyRepository.CacLoai.Where(l => Dong(ct.Bang(l)).Count > 0).ToList();
        return co.Count == 1 ? co[0] : KhuyenMaiQuanLyRepository.LoaiHonHop;
    }

    // TV3: kiem tra chuong trinh truoc khi luu; sai thi nem LoiNghiepVu (thong bao tieng Viet, co "Tab ...:" de form chuyen dung tab)
    public static void KiemTra(CTKM k, ChiTietKhuyenMai ct)
    {
        k.TenCTKM = QuyTacBanHang.BatBuoc(k.TenCTKM, 150, "Tên chương trình");
        if (k.NgayKetThuc.Date < k.NgayBatDau.Date) throw new LoiNghiepVu("Ngày kết thúc phải từ ngày bắt đầu trở đi.");

        if (KhuyenMaiQuanLyRepository.CacLoai.All(l => Dong(ct.Bang(l)).Count == 0))
            throw new LoiNghiepVu("Hãy cấu hình ít nhất một nhóm ưu đãi (Sản phẩm, Hóa đơn hoặc Voucher) cho chương trình.");

        foreach (var loai in KhuyenMaiQuanLyRepository.CacLoai)
        {
            try { KiemTraNhom(loai, Dong(ct.Bang(loai))); }
            catch (ArgumentException ex) { throw new LoiNghiepVu($"Tab {KhuyenMaiQuanLyRepository.TenNhom(loai)}: {ex.Message}"); }
        }
    }

    // TV1/TV3: kiem tra tung dong cua mot nhom uu dai (phan tram toi da 2 so le khop DECIMAL(5,2), moc, ma voucher, so luot)
    private static void KiemTraNhom(string loai, List<DataRow> rows)
    {
        var daCo = new HashSet<string>();
        foreach (var r in rows)
        {
            var pt = So(r, "PhanTramGG", "Phần trăm giảm");
            if (pt <= 0 || pt > 100) throw new LoiNghiepVu("Phần trăm giảm phải lớn hơn 0 và không quá 100.");
            if (decimal.Round(pt, 2) != pt) throw new LoiNghiepVu("Phần trăm giảm chỉ được tối đa 2 chữ số thập phân (ví dụ 12,5).");

            switch (loai)
            {
                case "SANPHAM":
                    var maSP = (int)So(r, "MaSP", "Sản phẩm");
                    if (!daCo.Add(maSP.ToString())) throw new LoiNghiepVu("Một sản phẩm bị chọn nhiều lần trong cùng chương trình.");
                    break;
                case "HOADON":
                    var tong = So(r, "TongTienToiThieu", "Từ tổng tiền");
                    if (tong < 0 || tong != Math.Round(tong)) throw new LoiNghiepVu("Mốc tổng tiền phải là số đồng không âm.");
                    if (!daCo.Add(tong.ToString("0"))) throw new LoiNghiepVu("Có hai bậc trùng mốc tổng tiền.");
                    break;
                case "VOUCHER":
                    var ma = MaVoucher(r);
                    if (!MaVoucherHopLe.IsMatch(ma)) throw new LoiNghiepVu($"Mã voucher “{ma}” không hợp lệ (3–30 ký tự: chữ A-Z, số, gạch ngang/dưới).");
                    if (!daCo.Add(ma)) throw new LoiNghiepVu($"Mã voucher “{ma}” bị trùng trong danh sách.");
                    var sl = (int)So(r, "SoLuong", "Số lượt");
                    if (sl < 1) throw new LoiNghiepVu($"Voucher {ma}: số lượt dùng phải từ 1 trở lên.");
                    if (!r.IsNull("DaDung") && sl < Convert.ToInt32(r["DaDung"]))
                        throw new LoiNghiepVu($"Voucher {ma}: số lượt không được nhỏ hơn số lượt đã dùng ({r["DaDung"]}).");
                    break;
            }
        }
    }

    // ===== THEM VOUCHER HANG LOAT =====

    // TV3: sinh soMa ma dang "TIENTO-XXXXXX" (6 ky tu ngau nhien an toan), khong trung voi cac ma trong dangCo.
    // Chi tra ve danh sach ma; form them vao bang, bam "Lưu" moi ghi CSDL.
    public static List<string> SinhMaVoucher(string? tienTo, int soMa, ISet<string> dangCo)
    {
        var tt = (tienTo ?? "").Trim().ToUpperInvariant();
        if (!TienToHopLe.IsMatch(tt)) throw new LoiNghiepVu("Tiền tố chỉ gồm chữ A-Z và số, tối đa 10 ký tự.");
        if (soMa < 1 || soMa > SoMaSinhToiDa) throw new LoiNghiepVu($"Số mã cần sinh phải từ 1 đến {SoMaSinhToiDa}.");

        var kq = new List<string>(soMa);
        for (var i = 0; i < soMa; i++)
        {
            string code;
            do
            {
                var s = new char[6];
                for (var j = 0; j < s.Length; j++) s[j] = KyTuMa[RandomNumberGenerator.GetInt32(KyTuMa.Length)];
                code = tt + (tt.Length > 0 ? "-" : "") + new string(s);
            } while (!dangCo.Add(code));   // trung thi sinh lai
            kq.Add(code);
        }
        return kq;
    }

    // ham phu
    private static List<DataRow> Dong(DataTable bang)
        => bang.Rows.Cast<DataRow>().Where(r => r.RowState != DataRowState.Deleted).ToList();

    private static decimal So(DataRow r, string cot, string ten)
    {
        if (r.IsNull(cot)) throw new LoiNghiepVu($"Thiếu giá trị: {ten}.");
        return Convert.ToDecimal(r[cot]);
    }

    private static string MaVoucher(DataRow r)
        => (r.IsNull("MaVoucher") ? "" : Convert.ToString(r["MaVoucher"])!).Trim().ToUpperInvariant();
}
