# Kế hoạch sửa đồ án trước bảo vệ

Lập ngày 08/12/2026. Đóng băng code: **09/12**. Bảo vệ: **10/12**.

Trạng thái (09/12): mục 1–5 đã xong và đã gộp vào `develop` (PR #101–#106). Còn phần "Chốt sổ tối 09/12".

## Việc cần làm (theo thứ tự)

### [x] 1. Thêm lớp BUS (tối 08/12)

Lý do: form đang gọi thẳng Repository, thiếu lớp nghiệp vụ của mô hình 3 lớp.

```
Form (GUI)  →  BUS (kiểm tra dữ liệu)  →  Repository (DAO, chạy SQL)
```

- [x] `NhanVienBUS`: Thêm, Sửa, Xóa, Tìm. Chuyển phần kiểm tra dữ liệu từ `FrmNhanVien` sang.
- [x] `NhaCungCapBUS`: Thêm, Sửa, Xóa, Tìm. Chuyển phần kiểm tra dữ liệu từ `FrmNhaCungCap` sang.
- [x] `SanPhamBUS`: Thêm, Sửa, Ngừng bán, Tìm. Chuyển phần kiểm tra dữ liệu từ `SanPhamRepository.Luu` sang.
- [x] `KhachHangBUS`: Tìm, Khóa / Mở khóa.
- [x] Các form `FrmNhanVien`, `FrmNhaCungCap`, `FrmSanPham`, `FrmSanPhamSua`, `FrmKhachHang` gọi qua BUS.
- [x] Tìm kiếm Nhân viên và Nhà cung cấp dùng lại danh sách trong bộ nhớ, không truy vấn lại mỗi lần gõ.

Nơi đặt file: `BadmintonShop.Core/Services/`.
Quy tắc: giữ nguyên cách chạy và câu thông báo lỗi, chỉ đổi chỗ code.

### [x] 2. Bộ lọc sản phẩm (09/12)

Theo mockup "Bộ lọc sản phẩm": giá từ–đến, tồn kho, danh mục, thương hiệu, đang bán.
Mockup: https://claude.ai/artifact/DAFnf1KNKjzNosenAZ22q9

### [x] 3. Dọn dữ liệu demo, trên máy sẽ chạy demo (09/12)

Mở màn Khuyến mãi và kiểm tra:

- [x] "Voucher chào khách mới" đang bật (để dùng được WELCOME10, BADMINTON20).
- [x] Tắt các chương trình thử nghiệm, ví dụ chương trình tên "test".

### [x] 4. Nhập khách hàng từ Excel (09/12)

Theo mockup "Nhập khách hàng từ Excel" (cùng link trên). Có thêm nghiệp vụ mới nên báo cả nhóm trước khi gộp.

### [x] 5. Nếu còn giờ

Đổi bộ lọc Đơn hàng và Khách hàng theo mockup. Hai phần này hiện đã đạt yêu cầu.

Đã gộp ngày 09/12: PR #105, kèm bản sửa sau review ở PR #106 (gom cách viết tỉnh/thành, ghi rõ "Số đơn hoàn thành").

## Chốt sổ tối 09/12

- [ ] Mọi người lấy code mới nhất từ nhánh `develop`, build lại.
- [ ] Chạy thử trọn kịch bản demo trên máy sẽ chạy demo.
- [ ] Mục nào chưa chắc chạy ổn thì bỏ.

## Ngày 10/12

Không sửa code. Ai chọn gói 50 thì ôn Thêm / Sửa / Xóa / Tìm của 3 thực thể.

## Không làm trong đợt này

- Thống kê và biểu đồ: giữ theo mẫu của cô. Top 10 sản phẩm theo quý (bảng và biểu đồ) đã đúng số lượng đề yêu cầu.
- Nhập hóa đơn từ Excel: đụng tồn kho và khuyến mãi, rủi ro cao.
- Nút trái tim và 5 liên kết ở chân trang web: giữ nguyên.

## Cách làm

Mỗi mục một nhánh và PR riêng, kiểm thử xong mới gộp vào `develop`.
