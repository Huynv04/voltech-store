# Triển khai VoltechStore

## Docker Compose local

Copy `.env.example` thành `.env` nếu chưa có. Điền `POSTGRES_PASSWORD` và `JWT_SECRET_KEY` riêng, khóa JWT dài ít nhất 32 ký tự. Nếu dùng lại volume PostgreSQL cũ, dùng mật khẩu đang có trong PostgreSQL. Biến `POSTGRES_PASSWORD` chỉ tạo mật khẩu khi khởi tạo volume mới.

```powershell
docker compose up --build --wait --wait-timeout 180
docker compose ps
curl.exe -fsS http://localhost:8080/health
```

Mở [VoltechStore local](http://localhost:8080). Nginx phục vụ Angular và chuyển tiếp `/api`, `/health` và `/orderHub` cùng origin. Cổng PostgreSQL local chỉ bind vào loopback. Compose chạy migrations lúc API khởi động. Mặc định production dùng seed `None`.

Compose chờ PostgreSQL healthy trước khi khởi động API và chờ API healthy trước khi mở Nginx. Nếu subnet mặc định trùng với mạng Docker khác trên máy, đặt `COMPOSE_SUBNET` và `PROXY_IP` cùng dải trong `.env`. API chỉ tin forwarded headers từ IP Nginx đã cấu hình. [Thứ tự khởi động Compose](https://docs.docker.com/compose/how-tos/startup-order/)

Để chạy demo **local**, đặt `APP_ENVIRONMENT=Demo` và `SEED_MODE=Demo` trong `.env`. Seed tạo các tài khoản mẫu và 20 sản phẩm. Dùng PostgreSQL riêng nếu đã có dữ liệu thật. Docker build dùng hai build context riêng, cùng npm 11.6.0 với lockfile frontend.

## HTTPS trên VPS

Trỏ DNS của domain về VPS, mở cổng TCP 80 và 443, và đặt `SITE_DOMAIN` trong `.env` thành hostname thực tế. Production override bỏ cổng host của PostgreSQL và tắt demo seed. Với database mới, chuẩn bị tài khoản nhân viên qua quy trình cấp quyền của quản trị viên PostgreSQL hoặc restore dữ liệu đã có trước khi chạy demo công khai.

Trên VPS Linux, dùng Docker Compose v2 có hỗ trợ `!override` (2.24.4 trở lên). Chạy từ thư mục gốc repo. Thay hai giá trị mẫu trong lệnh Certbot bằng domain và email thực tế.

```sh
docker compose -f docker-compose.yml -f deploy/compose.tls.yml -f deploy/compose.acme.yml up -d --build --wait
docker compose -f docker-compose.yml -f deploy/compose.tls.yml run --rm --no-deps certbot certonly \
  --webroot --webroot-path /var/www/certbot -d shop.example.com --email ops@example.com --agree-tos --non-interactive
docker compose -f docker-compose.yml -f deploy/compose.tls.yml up -d --wait
```

Override ACME phục vụ challenge qua HTTP trong lần cấp đầu. Sau khi cấp, bỏ override ACME để Nginx đọc chứng chỉ từ volume `letsencrypt` và redirect HTTP sang HTTPS. Kiểm tra `https://<domain>/health` và storefront. Khi thay đổi domain, cấp chứng chỉ cho hostname mới trước khi bật cấu hình HTTPS tương ứng. [Hướng dẫn webroot và gia hạn Certbot](https://eff-certbot.readthedocs.io/en/stable/using.html)

VNPay Sandbox cần mã merchant và khóa bí mật riêng trong `.env`. Với VPS HTTPS, `VNPAY_RETURN_URL` trỏ tới `https://<domain>/payment/vnpay/return`, còn IPN đăng ký với VNPay là `https://<domain>/api/payments/vnpay/ipn`. Điền ba biến Cloudinary khi muốn upload PoD thật.

## Log, backup và restore

`docker compose logs -f backend-api` hiển thị Serilog JSON. `/health` kiểm tra kết nối PostgreSQL. Nginx tắt log request ở route SignalR vì URL WebSocket có thể mang token.

Trên VPS, chạy thử backup rồi cài hai dòng trong `scripts/ops/voltech.crontab` vào crontab của tài khoản vận hành. Đổi đường dẫn `/srv/volttech-store` theo thư mục deploy. Backup chạy lúc 02:00 giờ VPS, ghi vào `backups/` mặc định và xóa bản cũ hơn 14 ngày. Job lúc 03:17 gia hạn TLS khi cần rồi reload Nginx. Nếu chỉ chạy HTTP local, bỏ dòng gia hạn.

```sh
sh scripts/ops/backup-postgres.sh
docker compose exec -T postgres-db createdb -U postgres voltech_restore_check
docker compose exec -T postgres-db pg_restore -U postgres --dbname=voltech_restore_check \
  --no-owner --no-privileges --exit-on-error --single-transaction < backups/TEN_FILE.dump
docker compose exec -T postgres-db psql -U postgres -d voltech_restore_check -c 'SELECT count(*) FROM orders;'
```

Dùng database trống để kiểm tra restore trước khi chuyển ứng dụng sang dữ liệu khôi phục. Dump chứa dữ liệu khách hàng và mật khẩu đã hash, nên giữ quyền truy cập giới hạn và lưu bản sao ngoài VPS theo chính sách của dự án.

## CI và E2E

GitHub Actions chạy test backend, Angular Vitest và Jasmine, build image, chờ Compose healthy, kiểm tra SPA và kết nối WebSocket qua Nginx, chạy E2E và thử backup/restore. File TRX được upload trong artifact `order-e2e`. Workflow chưa cấu hình tự deploy lên VPS.

Chạy E2E local trong PowerShell khi PostgreSQL đang chạy. Project E2E được gọi riêng để lệnh test solution thường ngày vẫn chạy mà không cần PostgreSQL. Tạo database E2E một lần. Điền mật khẩu PostgreSQL local vào chuỗi kết nối và giữ ở terminal của bạn.

```powershell
docker compose exec -T postgres-db createdb -U postgres voltech_store_e2e
$env:E2E_CONNECTION = 'Host=127.0.0.1;Port=5433;Database=voltech_store_e2e;Username=postgres;Password=MAT_KHAU_LOCAL'
dotnet test backend/tests/VoltechStore.E2ETests -c Release --logger 'trx;LogFileName=orders.trx' --results-directory TestResults
```

E2E gọi API thật qua TestServer với PostgreSQL thật. Nhà cung cấp VNPay được mô phỏng bằng khóa fixture riêng, ảnh PoD đi qua multipart và được ghi nhận trong DB qua bộ lưu trữ fixture. Kịch bản timeout chỉnh thời gian của đơn thử vượt 17 phút rồi đợi worker thật hoàn kho. Test có thể chạy thêm khoảng một phút để đợi lần quét.
