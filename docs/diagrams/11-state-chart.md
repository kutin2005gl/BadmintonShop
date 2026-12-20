# Sơ đồ trạng thái (State chart)

## 1. Đơn hàng (`HoaDon.TrangThai`)

Luồng trạng thái do `QuyTacBanHang.DuocChuyen` quy định. Đơn POS được tạo thẳng ở trạng thái **Hoàn thành**.

```mermaid
stateDiagram-v2
    direction TB
    state "Chờ xác nhận" as Cho
    state "Đã xác nhận" as XN
    state "Đang giao" as Giao
    state "Hoàn thành" as HT
    state "Đã hủy" as Huy
    [*] --> Cho : Khách đặt hàng online / trừ tồn kho
    [*] --> HT : Bán tại quầy / trừ tồn kho
    Cho --> Cho : Thanh toán online hoặc đổi sang COD
    Cho --> XN : Nhân viên xác nhận
    XN --> Giao : Nhân viên giao hàng
    Giao --> HT : Giao thành công
    Cho --> Huy : Khách hủy [chưa thanh toán] / hoàn kho
    Cho --> Huy : Nhân viên hủy [có lý do] / hoàn kho
    XN --> Huy : Nhân viên hủy [có lý do] / hoàn kho
    HT --> [*]
    Huy --> [*]
```

Khi hủy, trigger `trg_HoaDon_CapNhat` hoàn tồn kho và lượt voucher. Đơn đã hủy không mở lại được.

## 2. Thanh toán của đơn online (`HinhThucTT`, `DaThanhToan`)

```mermaid
stateDiagram-v2
    direction LR
    state "COD" as COD
    state "Online, chưa thanh toán" as Chua
    state "Online, đã thanh toán" as Da
    [*] --> COD : Chọn COD
    [*] --> Chua : Chọn Online
    Chua --> Da : Xác nhận thanh toán [đơn Chờ xác nhận]
    Chua --> COD : Đổi sang COD [đơn Chờ xác nhận]
```

## 3. Đánh giá sản phẩm (`DanhGiaSanPham.TrangThai`)

```mermaid
stateDiagram-v2
    direction LR
    state "Chờ duyệt" as Cho
    state "Đã duyệt" as Duyet
    state "Từ chối" as TuChoi
    [*] --> Cho : Khách gửi đánh giá
    Cho --> Duyet : Quản lý duyệt / hiện trên Web
    Cho --> TuChoi : Quản lý từ chối
    Cho --> Cho : Khách sửa
    Duyet --> Cho : Khách sửa
    TuChoi --> Cho : Khách sửa
```

## 4. Tài khoản đăng nhập (khách hàng và nhân viên)

```mermaid
stateDiagram-v2
    direction LR
    state "Hoạt động" as HD
    state "Tạm khóa 15 phút" as Tam
    state "Bị khóa" as Khoa
    [*] --> HD : Đăng ký hoặc được cấp tài khoản
    HD --> Tam : Sai mật khẩu 5 lần
    Tam --> HD : Hết 15 phút hoặc được mở
    HD --> Khoa : Người quản lý khóa
    Tam --> Khoa : Người quản lý khóa
    Khoa --> HD : Người quản lý mở khóa
```

Sai dưới 5 lần liên tiếp thì tài khoản vẫn Hoạt động, chỉ tăng bộ đếm. Đặt lại mật khẩu cũng mở tạm khóa. Khách hàng do nhân viên có quyền bán hàng khóa; tài khoản nhân viên do quản trị viên khóa.

## 5. Sản phẩm (`SanPham.TrangThai`)

```mermaid
stateDiagram-v2
    direction LR
    state "Đang bán" as Ban
    state "Ngừng bán" as Ngung
    state Ban {
        direction LR
        state "Hết hàng (tồn = 0)" as Het
        state "Còn hàng (tồn > 0)" as Con
        [*] --> Het
        Het --> Con : Nhập hàng hoặc hoàn kho
        Con --> Het : Bán hết
    }
    [*] --> Ban : Thêm sản phẩm
    Ban --> Ngung : Ngừng bán
    Ngung --> Ban : Sửa về Đang bán
```

## 6. Chương trình khuyến mãi

```mermaid
stateDiagram-v2
    direction LR
    state "Sắp diễn ra" as Sap
    state "Đang áp dụng" as Dang
    state "Đã ngừng" as Ngung
    [*] --> Sap : Tạo [chưa tới ngày bắt đầu]
    [*] --> Dang : Tạo [trong thời gian áp dụng]
    Sap --> Dang : Tới ngày bắt đầu
    Dang --> Ngung : Hết hạn hoặc quản lý tắt
    Sap --> Ngung : Quản lý tắt
    Ngung --> Dang : Bật lại [còn hạn, đã bắt đầu]
    Ngung --> Sap : Bật lại [chưa tới ngày bắt đầu]
```

Trạng thái khuyến mãi được tính từ `CTKM.TrangThai` và khoảng ngày, không lưu thành cột riêng.
