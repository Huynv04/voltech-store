# Checklist kiểm thử bảo mật VoltechStore

Chạy từ thư mục gốc repo với .NET 10 SDK.

```powershell
dotnet test backend/tests/VoltechStore.UnitTests -c Release --filter FullyQualifiedName~Security
dotnet test backend/tests/VoltechStore.UnitTests -c Release
```

| Hạng mục | Điều kiện đạt | Kiểm thử |
|---|---|---|
| CORS | Preflight checkout từ `http://localhost:4200` nhận đúng origin, phương thức, header và quyền gửi credentials. Origin khác hoặc sai cổng không nhận quyền CORS. | `HttpSecurityTests` |
| SQL Injection trong tìm kiếm catalog | EF Core/Npgsql đưa từ khóa chứa dấu nháy và ký tự đặc biệt vào tham số `ILIKE`. Nội dung đầu vào nằm trong giá trị tham số. `%`, `_` và `\` được escape theo nghĩa văn bản. | `CatalogQuerySecurityTests` |
| Chữ ký VNPay IPN | Thiếu chữ ký, chữ ký sai độ dài hoặc sai HMAC đều trả HTTP 200 với `RspCode` `97` theo hợp đồng IPN. Các ca này không truy cập database. | `HttpSecurityTests`, `VnPayGatewayTests` |
| SignalR JWT | Kết nối negotiate ẩn danh hoặc có JWT không hợp lệ trả HTTP 401. | `SignalRSecurityTests` |
| SignalR cách ly quyền | Một WebSocket Admin nhận `ReceiveNewOrder`. Chỉ Shipper được gán nhận `OrderAssigned`. Chỉ Customer sở hữu đơn nhận `OrderDelivered`. Một Shipper khác và một Customer khác không nhận các sự kiện này. | `SignalRSecurityTests` |

HTTP và SignalR chạy qua ASP.NET Core TestServer với khóa giả dành cho test. Kiểm tra SQL dùng câu lệnh do provider PostgreSQL sinh ra. Phạm vi của checklist là cấu hình ứng dụng và truy vấn đã nêu. Reverse proxy, cấu hình CORS sau deploy và kết nối VNPay Sandbox thật cần được xác nhận riêng khi triển khai.
