# Sơ đồ tuần tự – Desktop (nhân viên)

Form gọi lớp nghiệp vụ `*BUS` (nếu có), BUS kiểm tra quyền và dữ liệu rồi gọi Repository. Phiếu nhập, tài khoản, đánh giá và sao lưu gọi thẳng Repository.
Trước mỗi thao tác, form gọi `QuyenForm.DuQuyen` để kiểm tra lại phiên và vai trò; bước này được lược trong hình. Sequence **lập phiếu nhập** nằm ở [04-ton-kho.md](04-ton-kho.md).

## 1. Đăng nhập Desktop

```mermaid
sequenceDiagram
    autonumber
    actor NV as Nhân viên
    participant F as FrmDangNhap
    participant R as TaiKhoanRepository
    participant P as PhienDangNhap
    participant M as FrmMain
    participant DB as SQL Server
    NV->>F: Nhập tên đăng nhập và mật khẩu
    F->>DB: DbHelper.ThuKetNoi()
    alt Không kết nối được
        F-->>NV: Báo lỗi kết nối CSDL
    else Kết nối được
        F->>R: DangNhap(tenDangNhap, matKhau)
        R->>DB: SELECT TaiKhoan JOIN NhanVien
        DB-->>R: Tài khoản
        R->>R: Kiểm tra tạm khóa, so BCrypt, kiểm tra TrangThai
        alt Sai thông tin, tạm khóa hoặc bị khóa
            R-->>F: SaiThongTin, TamKhoa hoặc BiKhoa
            F-->>NV: Báo lỗi tương ứng
        else Thành công
            R->>P: BatDau(maTK, maNV, hoTen, vaiTro)
            R-->>F: ThanhCong
            F->>M: Mở form chính
            M->>P: CoQuyen(chucNang)
            M-->>NV: Menu theo vai trò
        end
    end
```

## 2. Đổi mật khẩu

```mermaid
sequenceDiagram
    autonumber
    actor NV as Nhân viên
    participant F as FrmDoiMatKhau
    participant R as TaiKhoanRepository
    participant DB as SQL Server
    NV->>F: Nhập mật khẩu cũ, mới và xác nhận
    F->>F: Kiểm tra độ mạnh, khớp xác nhận, khác mật khẩu cũ
    alt Không hợp lệ
        F-->>NV: Báo lỗi
    else Hợp lệ
        F->>R: DoiMatKhau(maTK, cu, moi)
        R->>DB: SELECT TaiKhoan
        DB-->>R: Tài khoản
        R->>R: So mật khẩu cũ bằng BCrypt
        alt Sai mật khẩu cũ hoặc tài khoản bị khóa
            R-->>F: Ném lỗi
            F-->>NV: Báo lỗi
        else Đúng
            R->>DB: UPDATE MatKhau
            R-->>F: true
            F-->>NV: Đổi mật khẩu thành công
        end
    end
```

## 3. Bán hàng tại quầy (POS)

```mermaid
sequenceDiagram
    autonumber
    actor NV as Nhân viên
    participant F as FrmPOS
    participant G as GioHangService
    participant B as HoaDonBUS
    participant R as HoaDonRepository
    participant T as GiaoDichBanHang
    participant DB as SQL Server
    NV->>F: Chọn sản phẩm, số lượng, mã voucher
    F->>G: Tinh(dongHang, maVoucher)
    G->>DB: Đọc giá, tồn kho, khuyến mãi
    G-->>F: KetQuaGioHang (báo giá)
    F-->>NV: Tổng thanh toán
    NV->>F: Nhập tiền khách đưa, bấm Thanh toán
    F->>B: KiemTraThanhToan(baoGia, tienKhachDua)
    alt Khách đưa chưa đủ tiền
        B-->>F: LoiNghiepVu
        F-->>NV: Khách chưa đưa đủ tiền
    else Đủ tiền và nhân viên xác nhận
        F->>B: ThanhToan(maNV, baoGia, tien, maYeuCau)
        B->>R: ThanhToanPOS(maNV, baoGia, tien, maYeuCau)
        R->>DB: BEGIN TRANSACTION, khóa theo mã yêu cầu
        R->>DB: Tìm hóa đơn cùng MaYeuCauPOS
        alt Yêu cầu đã lưu trước đó
            R-->>B: MaHD cũ, không trừ kho lần nữa
        else Yêu cầu mới
            R->>T: TinhLai, DungVoucher
            T->>DB: Đọc lại giá, tăng DaDung
            R->>DB: INSERT HoaDon Tại quầy, Hoàn thành
            R->>T: GhiVoucher, GhiChiTiet
            T->>DB: INSERT ChiTietHoaDon
            Note over DB: Trigger trừ tồn kho, tính TongTien
            R->>DB: COMMIT
            R-->>B: MaHD
        end
        B-->>F: MaHD
        F-->>NV: Đã lưu hóa đơn, cho in PDF
    end
    Note over F,R: Giá đổi khi tính lại thì rollback,<br/>form hiện báo giá mới để xác nhận lại
```

## 4. Xử lý đơn hàng online

```mermaid
sequenceDiagram
    autonumber
    actor NV as Nhân viên
    participant F as FrmDonHang
    participant B as HoaDonBUS
    participant R as HoaDonRepository
    participant DB as SQL Server
    F->>B: LayDanhSachHienThi(tu, den)
    B->>R: LayDanhSachHienThi
    R->>DB: SELECT HoaDon LEFT JOIN KhachHang
    R-->>F: Danh sách đơn
    NV->>F: Chọn đơn, bấm chuyển trạng thái
    F->>B: KiemTraChuyen(hienTai, moi)
    alt Sai luồng trạng thái
        B-->>F: LoiNghiepVu
        F-->>NV: Báo lỗi
    else Đúng luồng
        opt Hủy đơn
            F->>NV: Hỏi lý do hủy
            NV-->>F: Lý do (1 đến 500 ký tự)
        end
        F->>B: ChuyenTrangThai(maHD, hienTai, moi, lyDo)
        B->>R: ChuyenTrangThai(maHD, hienTai, moi, lyDo)
        R->>DB: UPDATE HoaDon nếu trạng thái vẫn là hienTai
        alt Đơn đã bị máy khác thay đổi
            DB-->>R: Lỗi 50001
            R-->>F: SqlException
            F-->>NV: Đơn đã thay đổi, hãy tải lại
        else Cập nhật được
            Note over DB: Nếu hủy, trigger hoàn tồn kho<br/>và lượt voucher
            F-->>NV: Nạp lại danh sách đơn
        end
    end
```

## 5. Thêm, sửa và ngừng bán sản phẩm

```mermaid
sequenceDiagram
    autonumber
    actor QL as Quản lý
    participant D as FrmSanPham
    participant F as FrmSanPhamSua
    participant A as AnhSanPham
    participant B as SanPhamBUS
    participant R as SanPhamRepository
    participant DB as SQL Server
    alt Thêm hoặc sửa
        QL->>D: Bấm Thêm hoặc Sửa
        D->>F: Mở form thông tin sản phẩm
        QL->>F: Nhập thông tin, chọn ảnh, bấm Lưu
        F->>B: KiemTraTruocXacNhan(sp)
        opt Có ảnh mới
            F->>A: Luu(anh)
            A-->>F: Đường dẫn ảnh
        end
        F->>B: Luu(sp)
        B->>B: Kiểm tra quyền và dữ liệu
        alt Dữ liệu sai
            B-->>F: LoiNghiepVu
            F-->>QL: Báo lỗi, xóa ảnh vừa lưu
        else Hợp lệ
            B->>R: Luu(sp)
            R->>DB: INSERT (tồn = 0) hoặc UPDATE SanPham
            R-->>F: MaSP
            F-->>D: Đóng form, nạp lại danh sách
        end
    else Ngừng bán
        QL->>D: Bấm Ngừng bán và xác nhận
        D->>B: NgungBan(maSP)
        B->>R: NgungBan(maSP)
        R->>DB: UPDATE TrangThai = Ngừng bán
        D-->>QL: Nạp lại danh sách
    end
```

## 6. Quản lý danh mục

```mermaid
sequenceDiagram
    autonumber
    actor QL as Quản lý
    participant F as FrmDanhMuc
    participant B as DanhMucBUS
    participant R as DanhMucRepository
    participant DB as SQL Server
    alt Thêm hoặc sửa
        QL->>F: Nhập tên, mô tả, bấm Lưu
        F->>B: KiemTra(danhMuc)
        F->>B: Luu(danhMuc)
        B->>R: Luu(danhMuc)
        R->>DB: INSERT hoặc UPDATE DanhMuc
        F-->>QL: Nạp lại danh sách
    else Xóa
        QL->>F: Bấm Xóa và xác nhận
        F->>B: Xoa(maDM)
        B->>R: Xoa(maDM)
        R->>DB: Kiểm tra sản phẩm thuộc danh mục
        alt Danh mục còn sản phẩm
            DB-->>R: Lỗi 50001
            F-->>QL: Hãy chuyển sản phẩm sang danh mục khác
        else Không còn sản phẩm
            R->>DB: DELETE DanhMuc
            F-->>QL: Nạp lại danh sách
        end
    end
```

## 7. Nhập sản phẩm từ Excel

Nhập khách hàng từ Excel (`FrmNhapKhachHangExcel`, `NhapKhachHangRepository`) có cùng trình tự.

```mermaid
sequenceDiagram
    autonumber
    actor QL as Quản lý
    participant F as FrmNhapSanPhamExcel
    participant X as NhapSanPhamExcel
    participant R as NhapSanPhamRepository
    participant DB as SQL Server
    QL->>F: Tải file mẫu
    F->>X: TaoMau(path, danhMuc)
    X-->>QL: MauNhapSanPham.xlsx
    QL->>F: Chọn file đã điền
    F->>X: Doc(path, danhMuc, sanPhamHienCo)
    X->>X: Kiểm tra từng dòng (tối đa 1000)
    X-->>F: XemTruocNhap (dòng hợp lệ và lỗi)
    F-->>QL: Bảng xem trước
    alt File còn lỗi
        QL->>QL: Sửa file rồi chọn lại
    else Không lỗi và xác nhận ghi
        F->>X: Luu(xemTruoc)
        X->>R: ThemMoi(danhSach)
        R->>DB: BEGIN TRANSACTION
        loop Mỗi dòng
            R->>DB: Kiểm tra danh mục, trùng tên rồi INSERT SanPham
        end
        alt Có dòng lỗi
            R->>DB: ROLLBACK toàn bộ
            F-->>QL: Báo lỗi, không ghi dòng nào
        else Thành công
            R->>DB: COMMIT
            R-->>F: Số sản phẩm đã thêm
            F-->>QL: Báo kết quả
        end
    end
```

## 8. Quản lý khuyến mãi

```mermaid
sequenceDiagram
    autonumber
    actor QL as Quản lý
    participant F as FrmKhuyenMai
    participant B as KhuyenMaiBUS
    participant R as KhuyenMaiQuanLyRepository
    participant DB as SQL Server
    alt Thêm hoặc sửa chương trình
        QL->>F: Nhập tên, thời gian, ba nhóm ưu đãi
        opt Sinh mã hàng loạt
            F->>B: SinhMaVoucher(tienTo, soMa, dangCo)
            B-->>F: Danh sách mã không trùng
        end
        F->>B: KiemTra(ctkm, chiTiet)
        F->>B: Luu(ctkm, chiTiet)
        B->>R: Luu(ctkm, chiTiet)
        R->>DB: BEGIN TRANSACTION
        R->>DB: INSERT hoặc UPDATE CTKM
        R->>DB: Ghi KM_TheoSP, KM_TheoHD, KM_TheoVoucher
        R->>DB: COMMIT
        F-->>QL: Nạp lại danh sách
    else Bật hoặc tắt
        QL->>F: Bấm Bật/Tắt
        F->>B: DatTrangThai(ma, bat)
        B->>R: DatTrangThai(ma, bat)
        R->>DB: UPDATE CTKM.TrangThai
    else Xóa
        QL->>F: Bấm Xóa và xác nhận
        F->>B: Xoa(ma)
        B->>R: DemHoaDonDung(ma)
        R-->>B: Số hóa đơn đã áp dụng
        alt Đã có hóa đơn dùng
            B-->>F: Ném lỗi
            F-->>QL: Không thể xóa, hãy chọn Bật/Tắt
        else Chưa dùng
            B->>R: Xoa(ma)
            R->>DB: DELETE CTKM
        end
    end
```

## 9. Quản lý khách hàng (khóa, mở khóa)

```mermaid
sequenceDiagram
    autonumber
    actor NV as Nhân viên
    participant F as FrmKhachHang
    participant B as KhachHangBUS
    participant R as KhachHangRepository
    participant DB as SQL Server
    F->>B: LayDanhSach()
    B->>R: LayDanhSach()
    R->>DB: SELECT KhachHang
    R-->>F: Danh sách khách hàng
    NV->>F: Nhập từ khóa
    F->>B: Tim(duLieu, tuKhoa)
    B-->>F: Các dòng khớp (lọc trong bộ nhớ)
    NV->>F: Chọn khách, bấm Khóa hoặc Mở khóa
    F->>B: DoiTrangThai(maKH, dangHoatDong)
    B->>R: DatTrangThai(maKH, hoatDong)
    R->>DB: UPDATE KhachHang.TrangThai
    Note over DB: Khách bị khóa sẽ bị đăng xuất<br/>ở request Web kế tiếp
    F-->>NV: Nạp lại danh sách
```

## 10. Duyệt đánh giá

```mermaid
sequenceDiagram
    autonumber
    actor QL as Quản lý
    participant F as FrmQuanLyDanhGia
    participant R as DanhGiaRepository
    participant DB as SQL Server
    F->>R: LayTatCa()
    R->>DB: SELECT DanhGiaSanPham
    R-->>F: Danh sách đánh giá
    QL->>F: Chọn đánh giá, bấm Duyệt hoặc Từ chối
    alt Có đánh giá không còn Chờ duyệt
        F-->>QL: Chỉ xử lý đánh giá đang chờ duyệt
    else Xác nhận
        loop Mỗi đánh giá đã chọn
            F->>R: CapNhatTrangThai(maDG, trangThai, ngayDaXem)
            R->>DB: UPDATE nếu Chờ duyệt và NgayDanhGia chưa đổi
            R-->>F: true hoặc false (xung đột)
        end
        F-->>QL: Báo số đánh giá đã xử lý và số xung đột
        F->>R: LayTatCa()
    end
```

## 11. Quản lý nhà cung cấp

```mermaid
sequenceDiagram
    autonumber
    actor TK as Thủ kho
    participant F as FrmNhaCungCap
    participant B as NhaCungCapBUS
    participant R as NhaCungCapRepository
    participant DB as SQL Server
    alt Thêm hoặc sửa
        TK->>F: Nhập tên, địa chỉ, SĐT, email
        F->>B: KiemTra(ncc)
        F->>B: Them(ncc) hoặc Sua(ncc)
        B->>R: Them hoặc Sua
        R->>DB: INSERT hoặc UPDATE NhaCungCap
        F-->>TK: Báo thành công
    else Xóa
        TK->>F: Bấm Xóa
        F->>B: CoTheXoa(maNCC)
        B->>R: CoTheXoa(maNCC)
        R->>DB: Kiểm tra PhieuNhap
        R-->>F: true hoặc false
        alt Đã có phiếu nhập
            F-->>TK: Không thể xóa, chỉ sửa thông tin
        else Chưa có phiếu nhập
            F->>B: Xoa(maNCC)
            B->>R: Xoa(maNCC)
            R->>DB: DELETE NhaCungCap
            F-->>TK: Báo đã xóa
        end
    end
```

## 12. Quản lý nhân viên và cấp tài khoản

```mermaid
sequenceDiagram
    autonumber
    actor AD as Quản trị viên
    participant F as FrmNhanVien
    participant B as NhanVienBUS
    participant NR as NhanVienRepository
    participant TR as TaiKhoanRepository
    participant DB as SQL Server
    AD->>F: Nhập thông tin nhân viên
    F->>B: Them(nv) hoặc Sua(nv)
    B->>B: KiemTra(nv)
    B->>NR: Them hoặc Sua
    NR->>DB: INSERT hoặc UPDATE NhanVien
    F-->>AD: Báo thành công
    AD->>F: Cấp tài khoản (tên đăng nhập, mật khẩu, vai trò)
    F->>F: Kiểm tra tên và độ mạnh mật khẩu
    F->>TR: TenDangNhapDaTonTai(ten), LayTheoMaNV(maNV)
    TR->>DB: SELECT TaiKhoan
    TR-->>F: Kết quả
    alt Trùng tên hoặc nhân viên đã có tài khoản
        F-->>AD: Báo lỗi
    else Hợp lệ
        F->>TR: Them(taiKhoan, matKhau)
        TR->>TR: Băm mật khẩu bằng BCrypt
        TR->>DB: INSERT TaiKhoan
        F-->>AD: Đã cấp tài khoản
    end
    opt Đổi vai trò, khóa hoặc đặt lại mật khẩu
        AD->>F: Chọn thao tác
        F->>TR: DoiVaiTro, DoiTrangThai hoặc DatMatKhau
        TR->>DB: UPDATE TaiKhoan
        F-->>AD: Báo kết quả
    end
```

## 13. Thống kê và xuất báo cáo

```mermaid
sequenceDiagram
    autonumber
    actor QL as Quản lý
    participant F as FrmThongKe
    participant M as BoNhoPhien
    participant R as BaoCaoRepository
    participant S as BaoCaoService
    participant X as XuatTaiLieu
    participant DB as SQL Server
    QL->>F: Chọn kỳ và kênh bán
    F->>M: Lay(kỳ, phạm vi)
    alt Kết quả còn trong bộ nhớ
        M-->>F: KetQuaBaoCao đã lưu
    else Chưa có hoặc hết hạn
        M->>R: LayDuLieuBaoCao(tu, den)
        R->>DB: SELECT dữ liệu bán hàng và nhập hàng
        R-->>M: DuLieuBaoCao
        M->>S: TaoTheoKy(duLieu, tu, den, kenh, theoQuy)
        S-->>M: KetQuaBaoCao
        M-->>F: KetQuaBaoCao
    end
    F-->>QL: Bảng số liệu và biểu đồ
    opt Xuất báo cáo
        QL->>F: Chọn Excel hoặc PDF và nơi lưu
        F->>X: Excel(path, kq) hoặc BaoCaoPdf(path, kq)
        X-->>QL: File báo cáo
    end
```

## 14. Sao lưu và phục hồi CSDL

```mermaid
sequenceDiagram
    autonumber
    actor AD as Quản trị viên
    participant F as FrmSaoLuu
    participant R as SaoLuuRepository
    participant DB as SQL Server (master)
    participant M as FrmMain
    alt Sao lưu
        AD->>F: Chọn thư mục, bấm Sao lưu
        F->>R: SaoLuu(thuMuc)
        R->>DB: BACKUP DATABASE ra file .bak
        R-->>F: Đường dẫn file
        F-->>AD: Sao lưu thành công
    else Phục hồi
        AD->>F: Chọn file .bak, bấm Phục hồi
        F->>R: LayTenCsdlTrongBanSaoLuu(file)
        R->>DB: RESTORE HEADERONLY
        R-->>F: Tên CSDL nguồn
        F-->>AD: Cảnh báo ghi đè dữ liệu
        AD->>F: Xác nhận
        F->>R: PhucHoi(file)
        R->>DB: RESTORE VERIFYONLY, so tên CSDL
        alt File hỏng hoặc sai CSDL
            R-->>F: Ném lỗi
            F-->>AD: Báo lỗi, không ghi đè
        else File đúng
            R->>DB: SET SINGLE_USER
            R->>DB: RESTORE DATABASE WITH REPLACE
            R->>DB: SET MULTI_USER
            F-->>AD: Phục hồi xong
            F->>M: DangXuatBatBuoc()
            M-->>AD: Quay về màn hình đăng nhập
        end
    end
```
