# Hướng dẫn sử dụng SV4 — 26/10/2026

## Mở trong Visual Studio và thiết lập

Mở `D:\CodexWorktrees\BadmintonShop-sv4\BadmintonShop.sln` trên nhánh `feature/sv4-final-integration`, đặt `BadmintonShop.Desktop` làm Startup Project, Build rồi F5. Cần Windows, .NET 8 Desktop Runtime/SDK và SQL Server. Mở đúng worktree ổ D, không sửa/build bản dự phòng ổ C. Kết quả/commit trước PR và lệnh chạy demo hiện có: [rà soát cuối](../final-integration/pr-review/README.md).

Cả web và desktop ưu tiên biến môi trường `ConnectionStrings__BadmintonShop`; nếu không có thì đọc appsettings.json/App.config tương ứng. Giữ cấu hình cá nhân ở máy. Có thể kiểm schema mà không ghi dữ liệu:

```powershell
dotnet run --project tests/BadmintonShop.SV4.Checks -- --schema-readonly
```

Ngày 26/10, cấu hình hiện tại trỏ `localhost / BadmintonShop`; kết nối thực tế `DESKTOP-FGE20L2`. Thiếu `HoaDon.LyDoHuy`, `MaYeuCauPOS`, `TienKhachDua`, `DauVanTayPOS` và index `UX_HoaDon_MaYeuCauPOS`. Ba trigger vẫn bật. Công cụ chỉ SELECT metadata, không sửa/seed CSDL; xem [kết quả](../final-integration/schema-readonly.txt). Máy khác cần chạy lại kiểm tra.

### Nâng cấp CSDL hiện có

**Web và Desktop bản mới cần migration `17_KhoaDangNhap.sql` để đăng nhập.** Trước khi cập nhật ứng dụng, sao lưu CSDL, xác minh thứ tự dưới đây trên bản sao và xác định các bước đã áp dụng. Chạy các bước còn thiếu theo thứ tự phụ thuộc. Kiểm tra tên CSDL đích trong các lệnh `USE BadmintonShop` trước khi chạy và dừng ngay nếu có lỗi.

| Thứ tự | Script | Cách xử lý với CSDL hiện có |
| --- | --- | --- |
| 01 | `01_CreateDatabase.sql` | Schema nền đã có. Bỏ qua script tạo lại CSDL. |
| 02 | `02_Triggers.sql` | Kiểm tra các trigger nền đã có. Áp dụng nếu thiếu. |
| 03 | `03_SampleData.sql` | Dữ liệu mẫu ban đầu. Chỉ dùng khi dựng CSDL demo mới. |
| 04 | `04_SV4_Migration.sql` | Bổ sung schema SV4. |
| 05 | `05_SV4_Demo.sql` | Dữ liệu demo tùy chọn. Chỉ chạy trên CSDL demo/test sau bước 06. |
| 06 | `06_SV4_POS_Request.sql` | Bổ sung mã yêu cầu và trường thanh toán POS. |
| 07 | `07_SV2_DanhGiaSanPham.sql` | Bổ sung đánh giá sản phẩm. |
| 08 | `08_SV1_KhachHangHaNoi.sql` | Dữ liệu mẫu khách hàng Hà Nội. Dùng trên CSDL demo/test. |
| 09 | `09_NhanVienNgaySinh.sql` | Bổ sung ngày sinh nhân viên. |
| 10 | `10_AnhSanPham.sql` | Bổ sung ảnh sản phẩm. |
| 11 | `11_SV3_GhiChuDon.sql` | Bổ sung ghi chú đơn. |
| 12 | `12_SV3_KhuyenMaiNhieuLoai.sql` | Bổ sung các loại khuyến mãi và liên kết hóa đơn với voucher. |
| 13 | `13_VaiTroKho.sql` | Bổ sung vai trò kho. |
| 14 | `14_HoanLuotVoucher.sql` | Bổ sung quy tắc hoàn lượt voucher khi hủy đơn. |
| 15 | `15_RangBuocChiMuc.sql` | Bổ sung ràng buộc và chỉ mục. Rà soát dữ liệu cũ, gồm email nhân viên trùng, trước khi áp dụng. |
| 16 | `16_DuLieuMauNhatQuan.sql` | Hiệu chỉnh dữ liệu mẫu và bổ sung đơn POS mẫu. Kiểm tra các tài khoản mẫu trước khi chạy trên CSDL demo. Với CSDL cửa hàng, rà soát riêng nội dung script dữ liệu mẫu trước khi quyết định áp dụng. |
| 17 | `17_KhoaDangNhap.sql` | Bắt buộc cho Web và Desktop. Bổ sung các cột khóa đăng nhập và dấu bảo mật. |

Script 01 và script tổng có lệnh xóa/tạo CSDL. Trên CSDL có dữ liệu, dùng các script nâng cấp riêng theo bảng. Nếu bước 15 hoặc 16 báo lỗi, kiểm tra các batch đã áp dụng trên bản sao trước khi tiếp tục. Sau bước 17, xác minh đủ 5 cột `dbo.KhachHang.SoLanSaiLienTiep`, `KhoaDen`, `DauBaoMat` và `dbo.TaiKhoan.SoLanSaiLienTiep`, `KhoaDen`, rồi thử đăng nhập trên cả hai ứng dụng.

Sau khi Desktop phục hồi bản sao lưu cũ, nếu thiếu một trong hai cột trên, ứng dụng hiện “Bản sao lưu cũ chưa có migration 17_KhoaDangNhap.sql - chạy migration rồi đăng nhập lại.” Người quản trị áp dụng các bước còn thiếu theo bảng trước khi đăng nhập lại.

Khi cài trên máy trống, chuẩn bị CSDL riêng và áp dụng các bước schema đến 17 trước khi trỏ Web và Desktop vào đó. CSDL tạm của bộ kiểm tra cài mới có thể thiếu 17 và mặc định được dọn khi bộ kiểm tra kết thúc.

Kho ảnh: đặt `BadmintonShop__MediaRoot` tới cùng thư mục bền vững cho web/desktop, ví dụ `D:\BadmintonShopMedia`; desktop cần ghi, web cần đọc và mount `/media/products`. CSDL chỉ lưu `products/<uuid>.jpg`. Chưa mount/fallback ảnh trên web là việc SV2 cần xác minh.

## Thao tác chính

- **Danh mục/Sản phẩm:** tìm/lọc, thêm/sửa, chọn ảnh, ngừng bán. Tồn 0 khi tạo; dùng Nhập hàng → Phiếu nhập của SV1 để tăng tồn, không sửa tồn trực tiếp. Cảnh báo hết = 0; sắp hết = 1–5.
- **Đơn hàng:** lọc ngày/trạng thái/loại/mã hoặc thông tin khách. Chọn đơn để xem giá và giảm đã lưu; xác nhận → giao → hoàn thành. Nhân viên hủy trước giao phải nhập lý do. Đơn đã thay đổi cần tải lại. Xuất PDF từ đơn đã lưu.
- **POS:** sản phẩm bên trái, giỏ bên phải. Chọn số lượng → Thêm vào giỏ; sửa/bỏ dòng trước thanh toán. Nhập voucher rồi Áp dụng hoặc Bỏ mã. Sau giảm SP, chọn bậc hóa đơn hoặc voucher giảm nhiều hơn; bằng nhau chọn giảm theo hóa đơn (voucher không bị trừ lượt); không cộng hai ưu đãi cấp hóa đơn. Voucher thua bậc hóa đơn không bị trừ lượt.
- **Thanh toán:** kiểm tiền hàng, giảm SP, giảm hóa đơn/voucher, tổng, tiền khách đưa và tiền thiếu/thừa. Nút khóa khi đang xử lý hoặc chưa đủ điều kiện. Giá/ưu đãi thay đổi: xem báo giá mới rồi xác nhận lại, không cần bỏ giỏ. Chỉ báo thành công sau transaction. Khi lỗi kết nối chưa rõ kết quả: giữ nguyên giỏ/tiền/voucher/token để retry hoặc tra Đơn hàng; không bấm Giỏ mới rồi bán lại ngay.
- **Báo cáo:** chọn khoảng/loại bán → Xem báo cáo. Chỉ Hoàn thành tạo doanh thu và số lượng; trạng thái đếm cả đơn hủy. Phân kỳ theo NgayLap. Excel/PDF dùng đúng kết quả đang hiển thị; sửa bộ lọc chưa tải không làm đổi file. PDF hóa đơn dùng giá/giảm/tổng đã lưu.
- **Điều hướng:** chuyển mục giữ giỏ và bản nháp. Đóng/đăng xuất cảnh báo dữ liệu chưa lưu và chặn khi có tác vụ chạy. ADMIN có mọi mục; QUANLY trừ nhân viên/tài khoản và sao lưu; NHANVIEN chỉ đơn hàng/POS (ngoài các mục phiên cá nhân).

## CSDL demo và kịch bản 5–7 phút

Dùng CSDL riêng tên `BadmintonShop_SV4_Demo*` hoặc `BadmintonShop_SV4_Test_*` với schema đã cập nhật đến 17. Tài khoản mẫu thuộc CSDL demo/test. Chuyển chuỗi kết nối của cả hai app bằng biến môi trường phiên rồi mở lại app.

```powershell
# Dùng tên CSDL demo/test riêng đã nâng cấp đến 17.
sqlcmd -S . -E -C -I -b -f 65001 -d '<TEN_CSDL_DEMO_DA_NANG_CAP>' -i database/05_SV4_Demo.sql
$env:ConnectionStrings__BadmintonShop='Server=.;Database=<TEN_CSDL_DEMO_DA_NANG_CAP>;Integrated Security=True;TrustServerCertificate=True;'
dotnet run --project BadmintonShop.Desktop
```

Script 05 chỉ nhận CSDL có tiền tố test/demo trên, nhập kho trước bán, 12 tháng đơn, nhãn `[SV4-DEMO]`; khóa transaction và sentinel chống thêm trùng. Có giảm vợt 10%, bậc đơn từ 1 triệu giảm 5% và `SV4DEMO15` giảm 15%, hiệu lực 30 ngày kể từ lần seed đầu, 30 lượt. Chạy lại không gia hạn chương trình đã có.

| Thời gian | Thao tác và điểm cần thấy |
| --- | --- |
| 0:00–1:00 | ADMIN/QUANLY thêm sản phẩm `[DEMO]`, chọn ảnh; tồn 0. |
| 1:00–2:00 | Phiếu nhập SV1 chọn nhà cung cấp, nhập hàng vừa tạo; lưu rồi kiểm tồn tăng. |
| 2:00–3:30 | POS chọn vợt `[SV4-DEMO]`, áp `SV4DEMO15`: một vợt 500.000 → giảm SP 50.000 → voucher 67.500 → trả 382.500; đưa 400.000 thừa 17.500. Lưu và xuất PDF. |
| 3:30–5:00 | Nếu SV2 login/catalog sẵn sàng: khách đặt COD, desktop thấy cùng mã/chi tiết rồi xác nhận/giao/hoàn thành; web cập nhật trạng thái. Nếu thiếu UI SV2, dùng đơn `[SV4-DEMO]` để minh họa trạng thái và nói rõ đó là dữ liệu demo, không nhận đã đi web E2E. |
| 5:00–6:30 | Thống kê mở từ 13 tháng trước đến hôm nay; lọc Online/Tại quầy, xem biểu đồ và xuất XLSX/PDF. Đơn hoàn thành tính doanh thu; hủy không tính. |

## Kiểm tra và bằng chứng

```powershell
dotnet build BadmintonShop.sln
dotnet run --project tests/BadmintonShop.SV4.Checks -- --integration --server .
python tests/BadmintonShop.SV4.Checks/verify_integration_exports.py '<thu-muc-ket-qua>'
```

Bộ kiểm tra ghi riêng vào CSDL test và mặc định dọn CSDL tạm khi kết thúc. Kết quả và giới hạn xem [biên bản](../final-integration/README.md); checklist SV2 chưa được đánh dấu thay người kiểm. Ảnh render thực tế 1366×768 và 1556×884; 1920×1080 chưa xác minh do giới hạn cửa sổ. Scale mô phỏng không thay thế kiểm DPI Windows thật, hộp thoại, Designer hoặc in giấy.
