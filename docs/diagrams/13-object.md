# Sơ đồ đối tượng (Object)

Mỗi hình là ảnh chụp các đối tượng tại một thời điểm, theo dạng `tên : Lớp`.

## 1. Đơn hàng online dùng voucher

Lấy từ đơn mẫu thứ 22 trong `database/03_SampleData.sql` (mã đơn đúng khi cài trên CSDL trống). Hai sản phẩm Yonex được giảm 10%, sau đó voucher giảm thêm 10% trên tổng tiền hàng: 1.096.000 − 109.600 = 986.400 đồng.

```mermaid
classDiagram
    direction LR
    class kh2["<u>kh2 : KhachHang</u>"] {
        MaKH = 2
        HoTen = "Trần Quốc Bảo"
        TrangThai = true
    }
    class hd22["<u>hd22 : HoaDon</u>"] {
        MaHD = 22
        MaKH = 2
        NgayLap = 18/10/2026 15h00
        LoaiBan = "Online"
        HinhThucTT = "Online"
        TienGiamGia = 109600
        TongTien = 986400
        TrangThai = "Chờ xác nhận"
    }
    class ct1["<u>ct1 : ChiTietHoaDon</u>"] {
        SoLuong = 2
        DonGia = 390000
        GiamGia = 10
        ThanhTien = 702000
    }
    class ct2["<u>ct2 : ChiTietHoaDon</u>"] {
        SoLuong = 2
        DonGia = 180000
        GiamGia = 10
        ThanhTien = 324000
    }
    class ct3["<u>ct3 : ChiTietHoaDon</u>"] {
        SoLuong = 2
        DonGia = 35000
        GiamGia = 0
        ThanhTien = 70000
    }
    class sp10["<u>sp10 : SanPham</u>"] {
        MaSP = 10
        TenSP = "Quần short Yonex 15048"
        DonGiaBan = 390000
    }
    class sp11["<u>sp11 : SanPham</u>"] {
        MaSP = 11
        TenSP = "Cước Yonex BG80"
        DonGiaBan = 180000
    }
    class sp12["<u>sp12 : SanPham</u>"] {
        MaSP = 12
        TenSP = "Quấn cán Kumpoo KG-104"
        DonGiaBan = 35000
    }
    class vc["<u>welcome10 : KMTheoVoucher</u>"] {
        MaVoucher = "WELCOME10"
        PhanTramGG = 10
        SoLuong = 100
        DaDung = 1
    }
    class km3["<u>km3 : CTKM</u>"] {
        MaCTKM = 3
        TenCTKM = "Voucher chào khách mới"
        LoaiKM = "VOUCHER"
    }
    kh2 -- hd22 : đặt
    hd22 -- ct1
    hd22 -- ct2
    hd22 -- ct3
    ct1 -- sp10
    ct2 -- sp11
    ct3 -- sp12
    hd22 -- vc : dùng
    vc -- km3 : thuộc
```

## 2. Phiếu nhập hàng

Phiếu nhập đầu tiên trong `database/03_SampleData.sql`, hiển thị 2 trong 4 dòng chi tiết.

```mermaid
classDiagram
    direction LR
    class ncc1["<u>ncc1 : NhaCungCap</u>"] {
        MaNCC = 1
        TenNCC = "Công ty TNHH Yonex Việt Nam"
    }
    class nv4["<u>nv4 : NhanVien</u>"] {
        MaNV = 4
        HoTen = "Phạm Thị Kho"
    }
    class tk4["<u>tk4 : TaiKhoan</u>"] {
        TenDangNhap = "kho"
        VaiTro = "KHO"
        TrangThai = true
    }
    class pn1["<u>pn1 : PhieuNhap</u>"] {
        MaPN = 1
        NgayNhap = 08/01/2026
        TongTien = 152800000
    }
    class c1["<u>ctpn1 : ChiTietPhieuNhap</u>"] {
        SoLuong = 15
        DonGia = 3500000
        ThanhTien = 52500000
    }
    class c2["<u>ctpn2 : ChiTietPhieuNhap</u>"] {
        SoLuong = 15
        DonGia = 2900000
        ThanhTien = 43500000
    }
    class s1["<u>sp1 : SanPham</u>"] {
        MaSP = 1
        TenSP = "Vợt Yonex Astrox 88D Pro"
    }
    class s2["<u>sp2 : SanPham</u>"] {
        MaSP = 2
        TenSP = "Vợt Yonex Nanoflare 700"
    }
    ncc1 -- pn1 : cung cấp
    nv4 -- pn1 : lập
    tk4 -- nv4 : thuộc
    pn1 -- c1
    pn1 -- c2
    c1 -- s1
    c2 -- s2
```
