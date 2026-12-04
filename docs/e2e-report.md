# Báo cáo E2E đơn hàng VoltechStore

Chạy ngày 04/12/2026 trên máy local. ASP.NET Core TestServer dùng API và worker thật, PostgreSQL 16 chạy trong Docker với database riêng `voltech_store_e2e`. Thời gian gồm phần chuẩn bị dữ liệu và khởi động API ở ca đầu tiên.

| Kịch bản | Kết quả | Kiểm tra chính |
|---|---|---|
| VNPay thành công, Shipper giao, Customer chốt | Pass | IPN hợp lệ chuyển `Paid + Confirmed`, Shipper lưu PoD, Customer đưa đơn tới `Completed`. |
| COD và tự thu tiền khi giao | Pass | Đơn ban đầu `Unpaid`, sau khi Shipper gửi PoD đơn là `Delivered + Paid`. |
| VNPay lỗi và thanh toán lại | Pass | Lần đầu `Failed + Pending`, thanh toán lại sinh mã giao dịch mới và chuyển `Paid + Confirmed` khi nhận kết quả thành công. |
| Timeout sau 17 phút | Pass | API đặt hạn thanh toán 15 phút. Đơn thử được đưa về mốc đã qua hạn và 2 phút đệm. Worker thật hủy đơn và trả tồn kho từ 2 về 3. |

Tổng cộng **4/4 pass** trong khoảng 1 phút 12 giây. Xem lệnh tái lập và cách tải `.trx` từ CI trong [hướng dẫn triển khai](deployment.md#ci-và-e2e).

VNPay được mô phỏng bằng fixture thanh toán cục bộ. Cloudinary được thay bằng bộ lưu trữ fixture để kiểm tra upload multipart và lưu tham chiếu ảnh. Kết quả này kiểm chứng luồng API và trạng thái PostgreSQL. Lần nghiệm thu trên website công khai cần thêm giao dịch VNPay Sandbox và upload PoD Cloudinary thật.

Kiểm thử triển khai local đã build hai image và chạy ba container đến healthy. Qua Nginx, kiểm tra thành công `/health`, deep link Angular, API catalog và WebSocket SignalR có JWT. PostgreSQL restore đủ 20 sản phẩm demo vào database trống từ dump do script backup tạo. Hai cấu hình Nginx ACME và HTTPS qua `nginx -t` với chứng chỉ self-signed dành cho test. Chứng chỉ Let's Encrypt và kết quả GitHub Actions chạy trên repo cần xác nhận riêng.

Một stack Production riêng cũng khởi động healthy từ database trống. Migrations hoàn tất, catalog chưa có dữ liệu demo và endpoint Swagger trả `404` trực tiếp từ API. NuGet báo cảnh báo cho `System.Security.Cryptography.Pkcs` 9.0.0 trong quá trình build. DLL từ gói đó không nằm trong thư mục ứng dụng đã publish vào image runtime.
