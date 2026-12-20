# Sơ đồ tuần tự – Web (khách hàng)

Mỗi sơ đồ ứng với một chức năng của `BadmintonShop.Web`. Tên lớp và phương thức lấy theo mã nguồn; bước kiểm tra phụ được lược bớt cho dễ đọc.
Web gọi thẳng Repository hoặc Service trong `BadmintonShop.Core`, mọi câu SQL chạy qua `DbHelper`.

## 1. Đăng ký tài khoản

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách vãng lai
    participant C as TaiKhoanController
    participant R as KhachHangRepository
    participant DB as SQL Server
    K->>C: Gửi form đăng ký (họ tên, email, SĐT, địa chỉ, mật khẩu)
    C->>C: Kiểm tra dữ liệu và độ mạnh mật khẩu
    C->>R: EmailDaTonTai(email), SdtDaTonTai(sdt)
    R->>DB: SELECT KhachHang
    DB-->>R: Kết quả
    R-->>C: true hoặc false
    alt Dữ liệu sai hoặc email, SĐT đã có tài khoản
        C-->>K: Hiện lại form kèm thông báo lỗi
    else Hợp lệ
        C->>R: DangKy(khachHang, matKhau)
        R->>R: Băm mật khẩu bằng BCrypt
        R->>DB: INSERT KhachHang
        DB-->>R: MaKH
        R-->>C: MaKH
        C->>C: Cấp cookie đăng nhập
        C-->>K: Chuyển về trang chủ
    end
```

## 2. Đăng nhập khách hàng

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách hàng
    participant C as TaiKhoanController
    participant R as KhachHangRepository
    participant S as ChinhSachKhoaDangNhap
    participant DB as SQL Server
    K->>C: Gửi email và mật khẩu
    C->>R: DangNhap(email, matKhau)
    R->>DB: SELECT KhachHang theo email
    DB-->>R: Thông tin khách hàng
    alt Đang bị tạm khóa
        R-->>C: TamKhoa
        C-->>K: Báo thử lại sau số phút còn lại
    else Sai email hoặc mật khẩu
        R->>S: GhiLanSai (khi tài khoản tồn tại)
        S->>DB: Tăng bộ đếm, sai 5 lần thì khóa 15 phút
        R-->>C: SaiThongTin hoặc TamKhoa
        C-->>K: Báo lỗi
    else Đúng mật khẩu nhưng tài khoản bị khóa
        R-->>C: BiKhoa
        C-->>K: Báo tài khoản đã bị khóa
    else Đăng nhập thành công
        R->>S: DatLaiNeuKhongKhoa
        S->>DB: Đặt bộ đếm về 0
        R-->>C: ThanhCong, khachHang
        C->>C: Cấp cookie kèm DauBaoMat
        C-->>K: Về trang trước đó hoặc trang chủ
    end
```

## 3. Quên mật khẩu bằng OTP

Chức năng này chỉ mở ở môi trường Development; OTP hiển thị trên màn hình để demo.

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách hàng
    participant C as TaiKhoanController
    participant O as OtpService
    participant R as KhachHangRepository
    participant DB as SQL Server
    K->>C: Nhập email cần khôi phục
    C->>R: LayTheoEmail(email)
    R->>DB: SELECT KhachHang
    DB-->>R: Kết quả
    R-->>C: khachHang hoặc null
    alt Tài khoản thật đang hoạt động
        C->>O: TaoOtp(email)
        O-->>C: Mã 6 số, hạn 5 phút
    else Không có tài khoản
        C->>C: Tạo mã giả để không lộ email tồn tại hay không
    end
    C-->>K: Trang nhập OTP (hiện mã demo)
    K->>C: Nhập OTP
    C->>O: XacThucOtp(email, otp)
    O-->>C: true hoặc false
    alt OTP sai, hết hạn hoặc sai quá 5 lần
        C-->>K: Báo lỗi, nhập lại
    else OTP đúng
        C-->>K: Trang đặt mật khẩu mới
        K->>C: Gửi mật khẩu mới
        C->>R: DatMatKhau(maKH, matKhauMoi)
        R->>DB: UPDATE MatKhau, DauBaoMat
        Note over C,DB: DauBaoMat đổi nên cookie cũ hết hiệu lực
        C-->>K: Báo thành công, chuyển tới đăng nhập
    end
```

## 4. Cập nhật hồ sơ và đổi mật khẩu

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách hàng
    participant C as TaiKhoanController
    participant R as KhachHangRepository
    participant DB as SQL Server
    opt Cập nhật hồ sơ
        K->>C: Gửi họ tên, SĐT, địa chỉ
        C->>R: SdtThuocKhachKhac(sdt, maKH)
        R->>DB: SELECT KhachHang
        R-->>C: true hoặc false
        alt SĐT thuộc tài khoản khác
            C-->>K: Báo lỗi ở ô SĐT
        else Hợp lệ
            C->>R: CapNhatHoSo(maKH, hoTen, sdt, diaChi)
            R->>DB: UPDATE KhachHang
            C-->>K: Cập nhật hồ sơ thành công
        end
    end
    opt Đổi mật khẩu
        K->>C: Gửi mật khẩu hiện tại và mật khẩu mới
        C->>R: LayTheoMa(maKH)
        R->>DB: SELECT KhachHang
        R-->>C: khachHang
        C->>C: So mật khẩu hiện tại bằng BCrypt
        alt Sai mật khẩu hiện tại hoặc mật khẩu mới trùng cũ
            C-->>K: Báo lỗi
        else Hợp lệ
            C->>R: DatMatKhau(maKH, matKhauMoi)
            R->>DB: UPDATE MatKhau, DauBaoMat
            C->>C: Cấp lại cookie cho phiên hiện tại
            C-->>K: Thành công, thiết bị khác bị đăng xuất
        end
    end
```

## 5. Tìm kiếm, lọc và xem sản phẩm

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách
    participant C as SanPhamController
    participant M as DanhMucCongKhai
    participant SR as SanPhamRepository
    participant DR as DanhGiaRepository
    participant DB as SQL Server
    K->>C: Nhập từ khóa, chọn danh mục, thương hiệu, mức giá
    C->>M: Lay()
    alt Bộ nhớ đệm còn hạn
        M-->>C: Sản phẩm và danh mục đã lưu
    else Hết hạn hoặc dữ liệu đã thay đổi
        M->>DB: Đọc SanPham và DanhMuc qua Repository
        DB-->>M: Dữ liệu mới
        M-->>C: Sản phẩm và danh mục mới
    end
    C->>C: Lọc, sắp xếp, phân trang (8 sản phẩm mỗi trang)
    C-->>K: Danh sách sản phẩm
    K->>C: Mở chi tiết sản phẩm
    C->>SR: LayTheoMa(maSP)
    SR->>DB: SELECT SanPham
    SR-->>C: sanPham
    alt Không tồn tại hoặc đã ngừng bán
        C-->>K: Trang không tìm thấy
    else Đang bán
        C->>DR: LayTheoSanPham(maSP)
        DR->>DB: SELECT DanhGiaSanPham đã duyệt
        DR-->>C: Danh sách đánh giá
        C-->>K: Trang chi tiết và đánh giá
    end
```

## 6. Giỏ hàng và mã giảm giá

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách
    participant C as GioHangController
    participant SS as Session
    participant SR as SanPhamRepository
    participant G as GioHangService
    participant KM as TinhKhuyenMaiService
    participant DB as SQL Server
    K->>C: Thêm(maSP, soLuong)
    C->>SS: LayGio()
    C->>SR: LayTheoMa(maSP)
    SR->>DB: SELECT SanPham
    SR-->>C: sanPham
    alt Ngừng bán, hết hàng hoặc vượt giới hạn
        C-->>K: Báo lỗi, giỏ không đổi
    else Hợp lệ
        C->>SS: LuuGio(gio)
        C-->>K: Đã thêm vào giỏ hàng
    end
    opt Có mã giảm giá
        K->>C: ApDungVoucher(maVoucher)
        alt Đã đăng nhập và từng dùng mã này
            C-->>K: Mỗi khách chỉ dùng một mã một lần
        else Chưa dùng
            C->>SS: LuuVoucher(maVoucher)
        end
    end
    K->>C: Xem giỏ hàng
    C->>G: TinhTuSession(session)
    G->>DB: Đọc giá và tồn kho hiện tại
    G->>KM: Tính giảm theo sản phẩm, hóa đơn, voucher
    KM->>DB: Đọc khuyến mãi còn hiệu lực
    KM-->>G: Mức giảm có lợi hơn
    G-->>C: KetQuaGioHang
    C-->>K: Giỏ hàng, tiền giảm, tổng thanh toán
```

## 7. Đặt hàng

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách
    participant C as DatHangController
    participant G as GioHangService
    participant KR as KhachHangRepository
    participant D as DonHangOnlineRepository
    participant T as GiaoDichBanHang
    participant DB as SQL Server
    participant E as EmailService
    K->>C: XacNhan(địa chỉ, hình thức thanh toán, ghi chú)
    C->>G: TinhTuSession(session)
    G-->>C: KetQuaGioHang
    alt Thiếu thông tin hoặc báo giá đã đổi
        C-->>K: Hiện lại trang đặt hàng kèm thông báo
    else Hợp lệ
        opt Khách chưa đăng nhập
            C->>KR: LayHoacTaoKhachVangLai(hoTen, sdt, diaChi)
            KR-->>C: maKH
        end
        C->>D: TaoDon(maKH, diaChi, hinhThucTT, gio, ghiChu)
        D->>DB: BEGIN TRANSACTION (Serializable)
        D->>T: TinhLai(gio)
        T->>DB: Đọc lại giá, tồn kho, khuyến mãi
        D->>T: DungVoucher(gio, maKH)
        T->>DB: Tăng DaDung của voucher (nếu có)
        D->>DB: INSERT HoaDon, trạng thái Chờ xác nhận
        D->>T: GhiVoucher và GhiChiTiet
        loop Mỗi sản phẩm
            T->>DB: INSERT ChiTietHoaDon
            Note over DB: trg_CTHD_GiamTon trừ tồn kho<br/>và tính TongTien
        end
        alt Thành công
            D->>DB: COMMIT
            D-->>C: maHD
            C->>C: Xóa giỏ hàng trong session
            C-)E: GuiXacNhanDonAsync(maHD, maKH)
            Note over E: Không chờ kết quả, lỗi gửi mail<br/>không làm hỏng đơn
            C-->>K: Trang thanh toán online hoặc đặt hàng thành công
        else Giá đổi, hết hàng hoặc voucher hết lượt
            D->>DB: ROLLBACK
            D-->>C: Ném lỗi
            C-->>K: Báo lỗi và tổng tiền mới
        end
    end
```

## 8. Thanh toán online (giả lập)

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách
    participant C as DatHangController
    participant D as DonHangOnlineRepository
    participant DB as SQL Server
    K->>C: Mở ThanhToanOnline(maHD)
    C->>D: LayDonCuaKhach(maHD, maKH)
    D->>DB: SELECT HoaDon
    D-->>C: hoaDon hoặc null
    alt Không phải đơn của khách
        C-->>K: Trang không tìm thấy
    else Đã thanh toán hoặc không còn Chờ xác nhận
        C-->>K: Chuyển tới trang đơn hàng
    else Được thanh toán
        C-->>K: Trang thanh toán giả lập
        alt Khách xác nhận thanh toán
            K->>C: ThanhToanOnline(maHD, xacNhan)
            C->>D: XacNhanThanhToanOnline(maHD, maKH)
            D->>DB: UPDATE DaThanhToan = 1, NgayThanhToan
            D-->>C: true hoặc false
            C-->>K: Báo kết quả thanh toán
        else Khách đổi sang trả khi nhận hàng
            K->>C: DoiSangCOD(maHD)
            C->>D: DoiSangCOD(maHD, maKH)
            D->>DB: UPDATE HinhThucTT = COD
            D-->>C: true hoặc false
            C-->>K: Báo đã chuyển sang COD hoặc lỗi
        end
    end
```

## 9. Xem lịch sử và hủy đơn

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách hàng
    participant C as DonHangController
    participant D as DonHangOnlineRepository
    participant DB as SQL Server
    K->>C: Mở Đơn hàng của tôi
    C->>D: LayLichSu(maKH)
    D->>DB: SELECT HoaDon của khách
    D-->>C: Danh sách đơn
    C-->>K: Danh sách và trạng thái đơn
    K->>C: Huy(maHD)
    C->>D: HuyDon(maHD, maKH)
    D->>DB: UPDATE TrangThai = Đã hủy nếu Chờ xác nhận và chưa thanh toán
    alt Cập nhật được
        Note over DB: trg_HoaDon_CapNhat hoàn tồn kho<br/>và hoàn lượt voucher
        D-->>C: true
        C-->>K: Đã hủy đơn, hàng được hoàn kho
    else Không đủ điều kiện
        D-->>C: false
        C-->>K: Báo đơn đã thanh toán hoặc đã được xác nhận
    end
```

## 10. Tra cứu đơn không cần đăng nhập

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách vãng lai
    participant C as DonHangController
    participant O as OtpService
    participant D as DonHangOnlineRepository
    participant DB as SQL Server
    K->>C: TraCuu(maDon, sdt)
    alt Có mã đơn và SĐT
        C->>D: TraCuuMaKHTheoSDT(maHD, sdt)
        D->>DB: SELECT HoaDon JOIN KhachHang
        D-->>C: maKH hoặc null
        alt Không khớp
            C-->>K: Báo lỗi, sai 5 lần khóa 15 phút
        else Khớp
            C-->>K: Trang chi tiết đúng đơn đó
        end
    else Chỉ có SĐT
        C->>O: TaoOtp(sdt)
        O-->>C: Mã 6 số, hạn 5 phút
        C-->>K: Trang nhập OTP (hiện mã demo)
        K->>C: NhapOtp(otp)
        C->>O: XacThucOtp(sdt, otp)
        O-->>C: true hoặc false
        alt OTP đúng
            C->>D: LayDonTheoSDT(sdt)
            D->>DB: SELECT đơn online vãng lai
            D-->>C: Danh sách đơn
            C-->>K: Danh sách đơn của SĐT
        else OTP sai hoặc hết hạn
            C-->>K: Báo lỗi, cho gửi lại sau 60 giây
        end
    end
```

## 11. Liên kết đơn vãng lai vào tài khoản

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách hàng
    participant C as DonHangController
    participant O as OtpService
    participant D as DonHangOnlineRepository
    participant DB as SQL Server
    K->>C: BatDauLienKet()
    C->>DB: Đọc SĐT trong hồ sơ qua KhachHangRepository
    alt Hồ sơ chưa có SĐT hợp lệ
        C-->>K: Yêu cầu bổ sung SĐT
    else Có SĐT
        C->>O: TaoOtp(phiên, maKH, sdt)
        C-->>K: Trang nhập OTP
        K->>C: NhapOtpLienKet(otp)
        C->>O: XacThucOtp
        O-->>C: true hoặc false
        alt OTP sai
            C-->>K: Báo lỗi, sai 5 lần khóa 15 phút
        else OTP đúng
            C->>D: LienKetDonVangLai(maKH, sdt)
            D->>DB: BEGIN, khóa và kiểm tra tài khoản
            D->>DB: UPDATE HoaDon SET MaKH = tài khoản
            D->>DB: COMMIT
            D-->>C: Số đơn đã chuyển
            C-->>K: Báo số đơn đã liên kết
        end
    end
```

## 12. Gửi và sửa đánh giá sản phẩm

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách hàng
    participant C as SanPhamController
    participant R as DanhGiaRepository
    participant DB as SQL Server
    alt Gửi đánh giá mới
        K->>C: GuiDanhGia(maSP, soSao, noiDung)
        C->>R: KhachDaMuaSanPham(maKH, maSP)
        R->>DB: Đếm đơn Hoàn thành có sản phẩm này
        R-->>C: true hoặc false
        alt Chưa mua
            C-->>K: Chỉ khách đã mua mới được đánh giá
        else Đã mua
            C->>R: ThemDanhGia(maSP, maKH, soSao, noiDung)
            R->>DB: INSERT DanhGiaSanPham, Chờ duyệt
            alt Đã từng đánh giá sản phẩm này
                R-->>C: Lỗi trùng
                C-->>K: Bạn đã đánh giá sản phẩm này
            else Thêm được
                C-->>K: Đã gửi, chờ duyệt
            end
        end
    else Sửa đánh giá đã gửi
        K->>C: SuaDanhGia(maSP, soSao, noiDung)
        C->>R: SuaDanhGia(maSP, maKH, soSao, noiDung)
        R->>DB: UPDATE nội dung, về Chờ duyệt
        C-->>K: Đã cập nhật, chờ duyệt lại
    end
```
