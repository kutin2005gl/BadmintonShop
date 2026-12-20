# Sơ đồ kiến trúc hệ thống

Hệ thống gồm hai ứng dụng: **BadmintonShop.Web** (ASP.NET Core MVC) cho khách hàng mua hàng qua trình duyệt và **BadmintonShop.Desktop** (WinForms) cho nhân viên, thủ kho, quản lý và quản trị viên vận hành cửa hàng.
Cả hai không tự viết SQL mà cùng tham chiếu thư viện **BadmintonShop.Core** (Models, DataAccess/Repository, Services), thư viện này truy cập **một CSDL SQL Server duy nhất** bằng ADO.NET.
Tồn kho và tổng tiền do **trigger** trong CSDL cập nhật, nên dù đơn đến từ web hay từ POS thì số liệu vẫn đúng.
Email xác nhận đơn hàng web do `EmailService` trong Core gửi qua **Gmail SMTP**. Ảnh sản phẩm nằm trong thư mục `media` dùng chung, CSDL chỉ lưu đường dẫn tương đối.

![Sơ đồ kiến trúc](png/01-kien-truc.png)

Bản sửa được: [`svg/01-kien-truc.svg`](svg/01-kien-truc.svg).

**Màu theo tầng:** xanh lá = giao diện Web · cam = giao diện Desktop · xanh dương = nghiệp vụ · vàng = truy cập dữ liệu · tím = CSDL. Ý nghĩa từng hình khối nằm ở hàng chú thích dưới sơ đồ.

**Đường gọi:** danh mục, sản phẩm, hóa đơn, khách hàng, khuyến mãi, nhân viên và nhà cung cấp trên Desktop có lớp BUS. Phiếu nhập, đánh giá, tài khoản, sao lưu và các trang Web gọi thẳng Repository hoặc qua Services. Một số form có BUS vẫn đọc thêm dữ liệu trực tiếp từ Repository. Mọi lớp đều dùng chung Models nên hình lược bớt các mũi tên này.

## Phân công

| Phần | Phụ trách |
|---|---|
| CSDL, trigger, nền tảng Core, cơ chế đăng nhập và phân quyền | SV1 |
| Desktop: nhà cung cấp, phiếu nhập, nhân viên và tài khoản, sao lưu | SV1 |
| Web: tài khoản, sản phẩm, đánh giá; Desktop: duyệt đánh giá | SV2 |
| Web: giỏ hàng, đặt hàng, thanh toán, email; Core: tính khuyến mãi; Desktop: khuyến mãi | SV3 |
| Desktop: sản phẩm, danh mục, đơn hàng, POS, thống kê | SV4 |

## Vì sao tách thư viện dùng chung BadmintonShop.Core?

- **Viết SQL một lần, hai ứng dụng cùng dùng.** Ví dụ `SanPhamRepository.LayTheoMa` được cả trang chi tiết sản phẩm trên web lẫn màn hình POS trên desktop gọi; sửa câu truy vấn ở một chỗ thì cả hai cùng được sửa.
- **Logic nghiệp vụ không lệch nhau.** Băm/kiểm mật khẩu (`MatKhauHelper`), tính khuyến mãi (`TinhKhuyenMaiService`), lưu hóa đơn trong transaction… chỉ có một bản cài đặt, tránh tình trạng web tính một kiểu, desktop tính một kiểu.
- **Tách lớp rõ ràng, dễ phân công và dễ kiểm thử.** Controller/Form chỉ lo giao diện, không chứa SQL; mỗi thành viên viết `XxxRepository` cho bảng mình phụ trách và có thể kiểm thử Core độc lập với giao diện.
- **Ràng buộc quan trọng đặt ở CSDL** (khóa, CHECK, trigger tồn kho), nên dù dữ liệu đến từ ứng dụng nào cũng không thể bán quá tồn hay làm sai tổng tiền.
