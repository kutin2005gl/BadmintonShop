# Sơ đồ cộng tác (Collaboration)

UML 2 gọi là Communication diagram. Số thứ tự cho biết thứ tự gọi, mũi tên cạnh nhãn là hướng gửi thông điệp.

> Bản sửa được nằm trong [`svg/`](svg/).

## 1. Đặt hàng trên Web

![Cộng tác đặt hàng](png/10-collaboration-1.png)

> Luồng theo thời gian: hình đặt hàng trong [08-sequence-web.md](08-sequence-web.md).

## 2. Bán hàng tại quầy (POS)

![Cộng tác POS](png/10-collaboration-2.png)

## 3. Xử lý và hủy đơn hàng

![Cộng tác xử lý đơn](png/10-collaboration-3.png)

`HoaDonBUS` kiểm tra bước chuyển hợp lệ trước khi ghi. Khi hủy, trigger hoàn tồn kho và lượt voucher.
