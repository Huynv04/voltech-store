# Checkout và VNPay Sandbox

Khởi động PostgreSQL, backend với profile `https` và Angular bằng `npm start`. Từ giỏ hàng Customer, mở `/checkout` để đặt COD hoặc mở VNPay Sandbox. Lịch sử nằm ở `/account/orders`.

## Cấu hình Sandbox

Trong thư mục project API, lưu thông tin merchant Sandbox vào User Secrets:

```powershell
dotnet user-secrets set "VNPay:TmnCode" "MA_MERCHANT_SANDBOX"
dotnet user-secrets set "VNPay:HashSecret" "KHOA_SANDBOX"
dotnet user-secrets set "VNPay:ReturnUrl" "http://localhost:4200/payment/vnpay/return"
```

`ReturnUrl` là URL trình duyệt của khách và cần khớp cấu hình merchant. Đăng ký IPN Sandbox ở URL HTTPS mà VNPay có thể gọi tới, trỏ vào `GET /api/payments/vnpay/ipn` của backend. Địa chỉ `localhost` trên máy dev chỉ dùng để mở trang Return, vì máy chủ VNPay cần truy cập được IPN từ bên ngoài. Chỉ sử dụng dữ liệu và thẻ thử nghiệm trong luồng Sandbox.

## Luồng kiểm tra

1. **COD** — Customer thêm sản phẩm còn hàng vào giỏ, đặt COD và thấy đơn `Pending/Unpaid` trong lịch sử. Admin duyệt và gán shipper. Shipper bắt đầu giao và gửi 1–5 ảnh PoD qua Swagger hoặc Postman. Customer thấy đơn `Delivered/Paid` và bấm **Đã nhận hàng**.
2. **VNPay** — Customer tạo đơn và được chuyển đến trang VNPay Sandbox. Sau khi quay về, UI đọc trạng thái từ backend. Nếu IPN chưa tới, kết quả vẫn ở trạng thái chờ.
3. **IPN** — Callback hợp lệ chuyển đơn thành `Paid + Confirmed`, trả `RspCode: "00"` và phát `ReceiveNewOrder` tới Admin. Callback lặp trả `"02"` và không phát thêm sự kiện. Nếu giao dịch thất bại và còn hạn, nút **Thanh toán lại** tạo mã giao dịch mới.

VNPay Sandbox và upload PoD thật cần thông tin merchant và Cloudinary tương ứng. Một giao dịch thành công tới sau khi đơn đã hủy cần được đối soát thủ công. IPN giữ nguyên đơn đã hủy.

[Tài liệu PAY chính thức của VNPay Sandbox](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html)
