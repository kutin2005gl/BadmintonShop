namespace BadmintonShop.Core.Models;

public class DongGioHang
{
    public int MaSP { get; set; }
    public string TenSP { get; set; } = "";
    public string? HinhAnh { get; set; }
    public int SoLuong { get; set; }
    public int TonKho { get; set; }
    public decimal DonGia { get; set; }          // gia ban hien tai (chua giam)
    public decimal PhanTramGiam { get; set; }    // % giam theo san pham (KM_TheoSP)
    public decimal DonGiaSauGiam { get; set; }
    public decimal ThanhTien { get; set; }       // = SoLuong * DonGia * (1 - %/100), lam tron dong
    public bool DuHang => SoLuong <= TonKho;
    public const int SoLuongToiDaMoiSP = 99;     // tran so luong moi san pham trong gio (khop kiem tra o GioHangController)
    public bool HetHang => TonKho <= 0;
    // TV1: gioi han so luong co the dat cho dong nay = min(ton kho, 99); dung chung cho nut "+" o gio, ngan gio, trang dat hang
    public int GioiHanSoLuong => Math.Max(0, Math.Min(TonKho, SoLuongToiDaMoiSP));
    public bool DatGioiHan => SoLuong >= GioiHanSoLuong;
    public string TieuDeNutTang => DatGioiHan ? (HetHang ? "Đã hết hàng" : $"Tối đa {GioiHanSoLuong} sản phẩm") : "Tăng số lượng";
}

/// <summary>Ket qua tinh gio hang: cac dong, tong tien, khuyen mai cap hoa don, canh bao (SV3).</summary>
public class KetQuaGioHang
{
    public List<DongGioHang> Dong { get; } = new();
    public string? VoucherYeuCau { get; set; } // normalized input, including a valid voucher losing to an invoice offer
    public decimal TienHangTruocGiam => Dong.Where(d=>!d.HetHang).Sum(d=>d.SoLuong*d.DonGia);
    public decimal TienGiamSanPham => TienHangTruocGiam-TongTienHang;
    public decimal TongTienHang { get; set; }    // tong ThanhTien (da giam theo SP)
    public decimal TienGiamHoaDon { get; set; }  // giam theo bac hoa don hoac voucher
    public int? MaCTKM { get; set; }
    public string? MaVoucher { get; set; }       // chi co khi voucher thuc su duoc ap dung
    public decimal PhanTramGiamHoaDon { get; set; } // % cua uu dai cap hoa don duoc chon
    public decimal NguongGiamHoaDon { get; set; }   // moc tien cua bac giam theo nguong (khi khong dung voucher)
    public bool VoucherHopLeNhungThua { get; set; } // voucher hop le nhung giam theo nguong co loi hon
    public bool CoGiamHoaDon => TienGiamHoaDon > 0 || MaVoucher != null;
    public decimal TongGiamGia => TienGiamSanPham + TienGiamHoaDon;
    // nhan hien thi cua uu dai cap hoa don duoc chon: "Voucher ABC (10%)" / "Giảm theo ngưỡng đơn từ X (5%)"
    public string? TenGiamHoaDon => MaVoucher != null
        ? $"mã {MaVoucher} (−{PhanTramGiamHoaDon:0.##}%)"
        : (TienGiamHoaDon > 0 ? $"giảm theo ngưỡng đơn từ {NguongGiamHoaDon.ToString("N0", new System.Globalization.CultureInfo("vi-VN"))} ₫ (−{PhanTramGiamHoaDon:0.##}%)" : null);
    public string? LoiVoucher { get; set; }      // co khi khach nhap voucher nhung khong hop le
    public List<string> CanhBao { get; } = new();
    public decimal TongThanhToan => Math.Max(0, TongTienHang - TienGiamHoaDon);
    public int TongSoLuong => Dong.Where(d => !d.HetHang).Sum(d => d.SoLuong);
    public bool CoTheDatHang => Dong.Count > 0 && Dong.All(d => d.DuHang);
}