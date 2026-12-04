# Seed và benchmark Catalog

Backend chỉ tự migrate và seed khi chạy trong môi trường `Development`. Chọn chế độ bằng `SeedData__Mode`.

| Chế độ | Dữ liệu trên DB trống |
|---|---|
| `Demo` (mặc định) | 20 sản phẩm và ba tài khoản mẫu Admin, Shipper, Customer |
| `Benchmark` | 100.000 sản phẩm Bogus và ba tài khoản mẫu. Tên/SKU, giá, tồn kho và danh mục có phân bố lặp lại để đo nhiều lần. |
| `None` | Chạy migrations và bỏ qua seed |

Seeder bổ sung các dòng mẫu còn thiếu khi khởi động lại. Chế độ Benchmark dùng DB riêng để giữ tập dữ liệu đúng 100.000 sản phẩm và tránh trộn dữ liệu dùng thử.

## Chạy Benchmark Mode

Chạy các lệnh từ thư mục gốc repo. Tạo database một lần và điền mật khẩu PostgreSQL local vào chuỗi kết nối trong terminal. Connection string này chỉ áp dụng cho phiên PowerShell hiện tại.

```powershell
docker compose up -d postgres-db
docker compose exec postgres-db createdb -U postgres voltech_store_benchmark

$env:SeedData__Mode = 'Benchmark'
$env:ConnectionStrings__DefaultConnection = 'Host=localhost;Port=5433;Database=voltech_store_benchmark;Username=postgres;Password=MAT_KHAU_LOCAL'
dotnet run --project backend/src/VoltechStore.Api -c Release --launch-profile http
```

Chờ `http://localhost:5238/health` trả `Healthy`. Lần khởi động đầu tạo schema, nạp dữ liệu và chạy `ANALYZE`. Muốn chạy Demo lại, mở terminal mới và chạy backend như thường lệ để dùng cấu hình DB dev.

## Kiểm tra PostgreSQL

```powershell
Get-Content -Raw scripts/benchmark/catalog-search.sql |
  docker compose exec -T postgres-db psql -U postgres -d voltech_store_benchmark -v ON_ERROR_STOP=1
```

Script kiểm tra số lượng sản phẩm và chạy `EXPLAIN (ANALYZE, BUFFERS)` cho truy vấn đếm, lấy trang, và lọc theo giá bán. Catalog tìm tên/SKU bằng `ILIKE` với GIN trigram indexes. Index `ix_products_catalog_filter` hỗ trợ lọc theo danh mục và giá bán hiệu lực `COALESCE(discount_price, price)`.

## Đo HTTP p95

Cài k6 và chạy trong terminal thứ hai:

```powershell
k6 run scripts/benchmark/catalog-search.js
```

Mặc định script warm-up 10 request và đo 30 request/giây trong 30 giây cho `/api/products?searchTerm=ThinkPad&categoryId=1&minPrice=100`. Script kiểm tra trang có sản phẩm, không có request lỗi hoặc iteration bị bỏ và p95 dưới 200 ms. Có thể điều chỉnh `BASE_URL`, `CATEGORY_ID`, `SEARCH_TERM`, `SEARCH_RATE` và `SEARCH_DURATION` qua `-e NAME=VALUE`.

## Kết quả kiểm chứng

Lần đo local dùng API build Release, PostgreSQL 16 trong Docker và k6 1.3.0. PostgreSQL có đúng 100.000 sản phẩm Benchmark. API, PostgreSQL và k6 chạy trên cùng máy.

| Chỉ số | Kết quả |
|---|---:|
| Request đo sau warm-up | 900 |
| HTTP p95 | 41,22 ms |
| HTTP p99 | 51,43 ms |
| Request lỗi / iteration bị bỏ | 0 / 0 |
| PostgreSQL đếm kết quả | 9,130 ms |
| PostgreSQL lấy trang 20 sản phẩm kèm ảnh | 10,339 ms |

PostgreSQL dùng `ix_products_catalog_filter` để thu hẹp danh mục và khoảng giá rồi kiểm tra điều kiện tên/SKU. Kết quả HTTP đạt ngưỡng 200 ms cho truy vấn và mức tải đã đo.

## Chạy cả tìm kiếm và tranh mua cùng lúc

Dùng PowerShell 7, Docker và k6 trên máy local. Với database benchmark đã tạo ở trên và hai biến môi trường đã đặt, chạy riêng API Release ở cổng `5249` để tránh nhầm với API dev.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project backend/src/VoltechStore.Api -c Release --no-launch-profile --urls http://127.0.0.1:5249
```

Sau khi API báo đang lắng nghe, chạy lệnh sau từ thư mục gốc ở terminal thứ hai.

```powershell
./scripts/benchmark/run-performance.ps1 -ReportPath docs/performance-results.md
```

Nếu k6 chưa có trong PATH, truyền `-K6` với đường dẫn `k6.exe`. Runner xác nhận đủ 100.000 sản phẩm seed và kiểm tra API đọc được fixture vừa thêm vào database benchmark. Runner đo truy vấn catalog trong 30 giây ở mức 30 request/giây sau warm-up, sau đó tạo 20 khách và 20 giỏ qua API.

Mỗi khách gửi đúng một checkout COD tại cùng mốc thời gian. k6 yêu cầu đúng một HTTP `201`, 19 HTTP `409` với lỗi hết hàng, và độ trễ phát request lớn nhất dưới 250 ms so với mốc chung. Runner đối chiếu PostgreSQL để xác nhận một đơn đã bán một sản phẩm, tồn kho fixture còn 0 và không có sản phẩm âm kho. Mỗi lần chạy tạo fixture và tài khoản riêng trong database benchmark. Giữ dữ liệu ở đó để đối chiếu kết quả.
