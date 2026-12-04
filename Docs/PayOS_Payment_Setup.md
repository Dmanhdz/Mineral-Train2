# Tích hợp Thanh toán VietQR thực tế (PayOS + Netlify Functions + Netlify Blobs)

## 1. Kiến trúc luồng thanh toán

```mermaid
sequenceDiagram
    participant U as Người chơi (Unity WebGL)
    participant S as Netlify Functions (/api/payments/*)
    participant B as Netlify Blobs (payment-orders)
    participant P as PayOS v2 API (VietQR)

    U->>S: POST /api/payments/create { productId, playerId }
    S->>S: Tra giá chuẩn từ Server Catalog + ký HMAC-SHA256
    S->>P: POST /v2/payment-requests
    P-->>S: { checkoutUrl, qrCode, accountNumber, orderCode }
    S->>B: Lưu đơn PENDING
    S-->>U: Trả về checkoutUrl & thông tin chuyển khoản
    U->>U: Mở trang VietQR PayOS + bắt đầu polling status
    U->>P: Quét QR & chuyển khoản ngân hàng
    P-->>S: POST /api/payments/webhook (kèm chữ ký HMAC-SHA256)
    S->>S: Verify signature bằng Checksum Key
    S->>B: Cập nhật trạng thái PAID
    U->>S: GET /api/payments/status?orderCode=...
    S-->>U: status = PAID
    U->>S: POST /api/payments/claim { orderCode, playerId }
    S->>B: Đánh dấu fulfilled = true (chống nhận trùng)
    S-->>U: { ok: true, alreadyClaimed: false }
    U->>U: Cộng Coin / Boost / Infinite Heart vào tài khoản
```

## 2. Các bước cấu hình để chạy thanh toán thật

### Bước 1: Lấy 3 khóa API trên PayOS (`my.payos.vn`)
1. Đăng nhập [my.payos.vn](https://my.payos.vn), liên kết tài khoản ngân hàng nhận tiền và tạo **Kênh thanh toán (Payment Channel)**.
2. Copy 3 giá trị:
   - `Client ID`
   - `API Key`
   - `Checksum Key`

### Bước 2: Cấu hình Environment Variables trên Netlify
Vào **Netlify Site Settings → Environment variables** và thêm 3 biến (scope **Functions**):
- `PAYOS_CLIENT_ID` = `<Client ID từ PayOS>`
- `PAYOS_API_KEY` = `<API Key từ PayOS>`
- `PAYOS_CHECKSUM_KEY` = `<Checksum Key từ PayOS>`
- *(Tùy chọn khi demo hội đồng)* `PAYOS_DEMO_PRICE_MODE` = `true` → tự động quy đổi giá các gói thành **2.000 đ – 10.000 đ** để quét QR chuyển khoản thật khi bảo vệ mà không tốn nhiều tiền.

### Bước 3: Đăng ký Webhook URL trên PayOS
1. Sau khi deploy site lên Netlify (ví dụ `https://mineral-train.netlify.app`), vào cấu hình Kênh thanh toán trên PayOS.
2. Nhập **Webhook URL**:
   `https://<domain-netlify-cua-ban>/api/payments/webhook`
3. PayOS sẽ gửi ping kiểm tra (`orderCode = 123`); endpoint `payments-webhook.mts` đã xử lý sẵn để xác nhận hợp lệ.

### Bước 4: Cấu hình Unity (nếu test trong Unity Editor hoặc ngoài WebGL)
- Trên **WebGL**, [PaymentConfig.cs](file:///d:/Mineral%20Train2/Assets/Scripts/Economy/PaymentConfig.cs) tự động lấy `origin` của trang web đang chạy (không cần điền tay).
- Nếu muốn test thanh toán thật ngay trong **Unity Editor** hoặc **Windows build**: tạo asset `Assets/Resources/PaymentConfig.asset` (`Create → MineralTrain → PaymentConfig`), bật `useRealPayments = true` và điền `apiBaseUrl = "https://<domain-netlify-cua-ban>"` (hoặc `"http://localhost:8888"` khi chạy `netlify dev`).

