# Sơ đồ hoạt động (Activity)

Activity **đăng nhập Desktop** nằm ở [05-dang-nhap.md](05-dang-nhap.md). Các khung trong hình là làn (swimlane) theo người hoặc hệ thống thực hiện.

## 1. Xử lý đơn hàng từ lúc đặt đến lúc giao xong

```mermaid
flowchart TB
    subgraph K["Khách hàng"]
        A((" ")) --> A1["Chọn hàng, điền thông tin và đặt hàng"]
        A6["Nhận hàng"]
        A7["Xem thông báo lỗi và sửa giỏ hàng"]
    end
    subgraph H["Hệ thống"]
        B1{"Giá, tồn kho, voucher còn hợp lệ?"}
        B2["Lưu đơn Chờ xác nhận, trừ tồn kho"]
        B3["Gửi email xác nhận nếu đã cấu hình"]
        B4["Chuyển sang Đã hủy, hoàn kho và lượt voucher"]
    end
    subgraph N["Nhân viên"]
        C1["Mở đơn Chờ xác nhận"]
        C2{"Nhận đơn?"}
        C3["Chuyển Đã xác nhận, chuẩn bị hàng"]
        C4{"Giao được?"}
        C5["Chuyển Đang giao"]
        C6["Chuyển Hoàn thành"]
        C7["Nhập lý do hủy"]
    end
    A1 --> B1
    B1 -- Không --> A7 --> A1
    B1 -- Có --> B2 --> B3 --> C1 --> C2
    C2 -- Có --> C3 --> C4
    C2 -- Không --> C7
    C4 -- Không --> C7
    C4 -- Có --> C5 --> A6 --> C6 --> Z@{ shape: framed-circle, label: " " }
    C7 --> B4 --> Z
    classDef dau fill:#0f172a,stroke:#0f172a,color:#0f172a
    class A dau
    style Z fill:#fff,stroke:#0f172a,stroke-width:3px
```

Khách cũng có thể tự hủy khi đơn còn Chờ xác nhận và chưa thanh toán online.

## 2. Đặt hàng và thanh toán trên Web

```mermaid
flowchart TD
    A((" ")) --> B["Xem giỏ hàng"]
    B --> C{"Đủ tồn kho?"}
    C -- Không --> C1["Giảm số lượng hoặc xóa sản phẩm"] --> B
    C -- Có --> D{"Đã đăng nhập?"}
    D -- Có --> D1["Lấy họ tên, SĐT từ hồ sơ"]
    D -- Không --> D2["Nhập họ tên, SĐT"]
    D1 --> E["Chọn địa chỉ và hình thức thanh toán"]
    D2 --> E
    E --> F["Bấm Đặt hàng"]
    F --> G{"Thông tin hợp lệ và báo giá chưa đổi?"}
    G -- Không --> E
    G -- Có --> H["Tạo đơn trong một transaction"]
    H --> I{"Thành công?"}
    I -- Không --> I1["Rollback, báo lỗi"] --> E
    I -- Có --> J{"Hình thức thanh toán?"}
    J -- COD --> M["Trang đặt hàng thành công"]
    J -- Online --> K["Trang thanh toán giả lập"]
    K --> L{"Khách chọn?"}
    L -- Thanh toán --> L1["Ghi DaThanhToan = 1"] --> M
    L -- Đổi sang COD --> L2["Đổi hình thức thành COD"] --> M
    M --> Z@{ shape: framed-circle, label: " " }
    classDef dau fill:#0f172a,stroke:#0f172a,color:#0f172a
    class A dau
    style Z fill:#fff,stroke:#0f172a,stroke-width:3px
```

## 3. Bán hàng tại quầy (POS)

```mermaid
flowchart TD
    A((" ")) --> B["Chọn sản phẩm và số lượng"]
    B --> C{"Khách có voucher?"}
    C -- Có --> C1["Nhập mã và áp dụng"] --> D
    C -- Không --> D["Tính báo giá"]
    D --> E{"Đủ tồn kho và voucher hợp lệ?"}
    E -- Không --> B
    E -- Có --> F["Nhập tiền khách đưa"]
    F --> G{"Đủ tiền?"}
    G -- Không --> F
    G -- Có --> H["Xác nhận thanh toán"]
    H --> I{"Giá có thay đổi khi lưu?"}
    I -- Có --> I1["Hiện báo giá mới"] --> F
    I -- Không --> J["Lưu hóa đơn Hoàn thành, trừ tồn kho"]
    J --> K{"In hóa đơn?"}
    K -- Có --> K1["Xuất PDF"] --> Z@{ shape: framed-circle, label: " " }
    K -- Không --> Z
    classDef dau fill:#0f172a,stroke:#0f172a,color:#0f172a
    class A dau
    style Z fill:#fff,stroke:#0f172a,stroke-width:3px
```

## 4. Đánh giá sản phẩm và duyệt đánh giá

```mermaid
flowchart TB
    subgraph K["Khách hàng"]
        A((" ")) --> A1["Viết đánh giá và chọn số sao"]
        A2["Sửa đánh giá"]
    end
    subgraph H["Hệ thống Web"]
        B1{"Đã mua, đơn Hoàn thành?"}
        B2["Báo không đủ điều kiện"]
        B3["Lưu với trạng thái Chờ duyệt"]
        B4["Hiện đánh giá ở trang sản phẩm"]
    end
    subgraph Q["Quản lý (Desktop)"]
        C1["Đọc đánh giá"]
        C2{"Nội dung phù hợp?"}
        C3["Chuyển Đã duyệt"]
        C4["Chuyển Từ chối"]
    end
    A1 --> B1
    B1 -- Không --> B2 --> Z@{ shape: framed-circle, label: " " }
    B1 -- Có --> B3 --> C1 --> C2
    C2 -- Có --> C3 --> B4 --> Z
    C2 -- Không --> C4 --> D{"Khách sửa lại?"}
    D -- Có --> A2 --> B3
    D -- Không --> Z
    classDef dau fill:#0f172a,stroke:#0f172a,color:#0f172a
    class A dau
    style Z fill:#fff,stroke:#0f172a,stroke-width:3px
```

## 5. Quên mật khẩu (Web, môi trường Development)

```mermaid
flowchart TD
    A((" ")) --> B["Nhập email"]
    B --> C["Tạo OTP 6 số, hạn 5 phút"]
    C --> D["Nhập OTP"]
    D --> E{"OTP đúng và còn hạn?"}
    E -- "Không, dưới 5 lần" --> D
    E -- "Hết hạn hoặc sai 5 lần" --> B
    E -- Đúng --> F["Nhập mật khẩu mới"]
    F --> G{"Mật khẩu đủ mạnh?"}
    G -- Không --> F
    G -- Có --> H["Lưu mật khẩu đã băm, hủy cookie cũ"]
    H --> I["Chuyển tới trang đăng nhập"] --> Z@{ shape: framed-circle, label: " " }
    classDef dau fill:#0f172a,stroke:#0f172a,color:#0f172a
    class A dau
    style Z fill:#fff,stroke:#0f172a,stroke-width:3px
```

## 6. Nhập sản phẩm từ Excel

```mermaid
flowchart TD
    A((" ")) --> B["Tải file mẫu và điền sản phẩm"]
    B --> C["Chọn file .xlsx"]
    C --> D{"Đúng định dạng, tối đa 5 MB và 1000 dòng?"}
    D -- Không --> D1["Báo lỗi file"] --> C
    D -- Có --> E["Kiểm tra từng dòng, hiện bảng xem trước"]
    E --> F{"Có dòng lỗi?"}
    F -- Có --> F1["Sửa các ô lỗi trong file"] --> C
    F -- Không --> G{"Xác nhận nhập?"}
    G -- Không --> Z@{ shape: framed-circle, label: " " }
    G -- Có --> H["Ghi tất cả trong một transaction"]
    H --> I{"Thành công?"}
    I -- Không --> I1["Rollback, không ghi dòng nào"] --> C
    I -- Có --> J["Báo số sản phẩm đã thêm, tồn kho = 0"] --> Z
    classDef dau fill:#0f172a,stroke:#0f172a,color:#0f172a
    class A dau
    style Z fill:#fff,stroke:#0f172a,stroke-width:3px
```

## 7. Phục hồi cơ sở dữ liệu

```mermaid
flowchart TD
    A((" ")) --> B["Quản trị viên chọn file .bak"]
    B --> C{"Đọc được tên CSDL nguồn?"}
    C -- Không --> C1["Báo lỗi"] --> B
    C -- Có --> D{"Xác nhận ghi đè dữ liệu?"}
    D -- Không --> Z@{ shape: framed-circle, label: " " }
    D -- Có --> E{"File hợp lệ và đúng CSDL?"}
    E -- Không --> C1
    E -- Có --> F["Ngắt mọi kết nối (SINGLE_USER)"]
    F --> G["RESTORE DATABASE"]
    G --> H["Mở lại nhiều người dùng (MULTI_USER)"]
    H --> I{"Phục hồi thành công?"}
    I -- Không --> C1
    I -- Có --> J["Đăng xuất, yêu cầu đăng nhập lại"] --> Z
    classDef dau fill:#0f172a,stroke:#0f172a,color:#0f172a
    class A dau
    style Z fill:#fff,stroke:#0f172a,stroke-width:3px
```
