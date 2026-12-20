# Sơ đồ hệ thống BadmintonShop

Các sơ đồ viết bằng [Mermaid](https://mermaid.js.org/) – GitHub và VS Code (extension Markdown Preview Mermaid Support) hiển thị trực tiếp.
Bản PNG để dán vào báo cáo Word nằm trong thư mục [`png/`](png/).

| # | Sơ đồ | Loại | Nội dung |
|:-:|---|---|---|
| 1 | [Kiến trúc hệ thống](01-kien-truc.md) | SVG | Các tầng Web, Desktop, Core (Services, BUS, DataAccess), SQL Server, Gmail SMTP, kho ảnh; phân công SV1–SV4, lý do tách thư viện dùng chung |
| 2 | [ERD](02-erd.md) | erDiagram | 17 bảng: `01_CreateDatabase.sql` + `07_SV2_DanhGiaSanPham.sql`, các cột mở rộng theo `BadmintonShop.sql` + bảng so sánh với ERD vẽ tay |
| 3 | [Lược đồ quan hệ](03-luoc-do-quan-he.md) | văn bản | Mỗi bảng 1 dòng, PK in đậm, FK in nghiêng, bảng tóm tắt khóa ngoại |
| 4 | [Lập phiếu nhập – tồn kho](04-ton-kho.md) | sequenceDiagram | FrmPhieuNhap → PhieuNhapRepository → DbHelper → SQL Server, trigger tăng tồn, rollback khi lỗi |
| 5 | [Đăng nhập Desktop](05-dang-nhap.md) | flowchart | Kiểm tra kết nối, BCrypt, tài khoản bị khóa, PhienDangNhap, phân quyền menu |
| 6 | [Lớp Core và nghiệp vụ](06-lop-core-sv4.md) | classDiagram | 4 hình: thực thể, repository và giao diện, luồng thanh toán, các lớp BUS |
| 7 | [Use case](07-use-case.md) | SVG | 3 hình: tổng quát, Web, Desktop |
| 8 | [Tuần tự – Web](08-sequence-web.md) | sequenceDiagram | 12 hình, từ đăng ký tới đánh giá sản phẩm |
| 9 | [Tuần tự – Desktop](09-sequence-desktop.md) | sequenceDiagram | 14 hình, từ đăng nhập tới sao lưu, phục hồi |
| 10 | [Cộng tác](10-collaboration.md) | SVG | 3 hình: đặt hàng, POS, xử lý và hủy đơn |
| 11 | [Trạng thái](11-state-chart.md) | stateDiagram | 6 hình: đơn hàng, thanh toán, đánh giá, tài khoản, sản phẩm, khuyến mãi |
| 12 | [Hoạt động](12-activity.md) | flowchart | 7 hình: xử lý đơn, đặt hàng, POS, đánh giá, quên mật khẩu, nhập Excel, phục hồi CSDL |
| 13 | [Đối tượng](13-object.md) | classDiagram | 2 hình: đơn hàng dùng voucher, phiếu nhập |
| 14 | [Thành phần](14-component.md) | SVG | Web, Desktop, Core, thư viện và hệ thống ngoài |
| 15 | [Triển khai](15-deployment.md) | SVG | Máy khách, máy chủ Web, máy nhân viên, máy chủ CSDL, Gmail SMTP |

Sơ đồ loại SVG (1, 7, 10, 14, 15) không có ký hiệu tương ứng trong Mermaid: sửa file trong [`svg/`](svg/) bằng Inkscape rồi xuất PNG cùng tên vào `png/`.
File có nhiều hình Mermaid thì PNG đánh số theo thứ tự, ví dụ `08-sequence-web-7.png`.

**Xuất lại PNG** (cần Node.js): tách khối ` ```mermaid ` ra file `.mmd` rồi chạy
`npx -y @mermaid-js/mermaid-cli -i <file.mmd> -o docs/diagrams/png/<ten>.png -b white -s 2`.
