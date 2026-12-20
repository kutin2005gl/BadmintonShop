# Sơ đồ use case

> Mermaid không có ký hiệu use case nên các hình này vẽ bằng SVG, bản sửa được nằm trong [`svg/`](svg/).

## 1. Tổng quát

![Use case tổng quát](png/07-use-case-1.png)

Mũi tên tam giác rỗng là quan hệ tổng quát hóa: actor con làm được mọi việc của actor cha. Quản lý có cả quyền của Nhân viên và Thủ kho; Quản trị viên có mọi quyền của Quản lý (theo `Core/Services/PhanQuyen.cs`).

## 2. Web

![Use case Web](png/07-use-case-2.png)

- Thanh toán online là giả lập, không nối cổng thanh toán thật.
- Email xác nhận chỉ gửi khi đã cấu hình Gmail SMTP.
- Quên mật khẩu bằng OTP chỉ bật ở môi trường Development.

## 3. Desktop

![Use case Desktop](png/07-use-case-3.png)
