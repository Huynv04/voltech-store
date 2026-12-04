# Kết quả k6 VoltechStore

Ngày chạy 2026-12-04 13:36:10 +07:00. API http://127.0.0.1:5249. PostgreSQL voltech_store_benchmark.

| Chỉ số | Kết quả | Điều kiện |
|---|---:|---:|
| Sản phẩm seed benchmark | 100000 | 100000 |
| HTTP p95 tìm ThinkPad, category=1, minPrice=100 (ms) | 27.8179 | < 200 |
| Request tìm kiếm đo sau warm-up | 901 | Khoảng 900 |
| Tỷ lệ request tìm kiếm lỗi | 0 | 0 |
| Iteration tìm kiếm bị bỏ | 0 | 0 |
| Checkout thực hiện | 20 | 20 |
| HTTP 201 | 1 | 1 |
| HTTP 409 Hết hàng | 19 | 19 |
| Phản hồi bất thường | 0 | 0 |
| Trễ lớn nhất so với mốc bắn chung (ms) | 3 | < 250 |
| Tồn kho fixture sau checkout | 0 | 0 |
| Số đơn mua fixture trong DB | 1 | 1 |
| Tổng số lượng bán của fixture trong DB | 1 | 1 |
| Số sản phẩm âm kho trong DB | 0 | 0 |

Mã thoát k6 tìm kiếm 0 và checkout 0. Kết luận **PASS**.
Fixture 100002 có tồn ban đầu 1. Tài khoản, fixture và đơn test được giữ trong DB benchmark để đối chiếu.
