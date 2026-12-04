param(
    [string]$K6 = 'k6',
    [ValidateRange(1024, 65535)][int]$ApiPort = 5249,
    [string]$ReportPath = 'performance-results.md'
)

$ErrorActionPreference = 'Stop'
$report = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportPath)
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$base = "http://127.0.0.1:$ApiPort"
$runId = [Guid]::NewGuid().ToString('N')
$slug = "k6-order-$runId"
$sku = "K6-ORDER-$runId"
$database = 'voltech_store_benchmark'
$searchSummary = [IO.Path]::GetTempFileName()
$orderSummary = [IO.Path]::GetTempFileName()

function Invoke-BenchmarkSql([string]$Query) {
    $result = docker compose exec -T postgres-db psql -U postgres -d $database -X -qAt -v ON_ERROR_STOP=1 -c $Query
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark PostgreSQL query failed.' }
    return ([string]($result | Select-Object -Last 1)).Trim()
}

Push-Location $root
try {
    Get-Command $K6 -ErrorAction Stop | Out-Null
    $count = Invoke-BenchmarkSql "SELECT count(*) FROM products WHERE sku LIKE 'VT-BENCH-%';"
    if ($count -ne '100000') { throw "Expected 100000 seeded products in $database, found $count." }

    # Send an unguessable marker through the DB and verify it through the API before the load test.
    $productId = Invoke-BenchmarkSql @"
INSERT INTO products (category_id, name, slug, sku, price, stock_quantity, is_active, is_deleted, description, image_url, created_at, updated_at)
SELECT id, 'K6 checkout fixture', '$slug', '$sku', 100000, 1, true, false, '', '', now(), now()
FROM categories WHERE slug = 'laptop' RETURNING id;
"@
    if ($productId -notmatch '^[0-9]+$') { throw 'Could not create the stock-one benchmark fixture.' }
    $fixture = Invoke-RestMethod "$base/api/products/$productId"
    if ($fixture.slug -ne $slug -or $fixture.stockQuantity -ne 1) {
        throw "API on port $ApiPort does not use the expected benchmark database."
    }
    $categoryId = Invoke-BenchmarkSql "SELECT id FROM categories WHERE slug = 'laptop';"

    & $K6 run --summary-export $searchSummary -e "BASE_URL=$base" -e "CATEGORY_ID=$categoryId" `
        -e SEARCH_TERM=ThinkPad -e SEARCH_RATE=30 -e SEARCH_DURATION=30s scripts/benchmark/catalog-search.js
    $searchExit = $LASTEXITCODE
    & $K6 run --summary-export $orderSummary -e "BASE_URL=$base" -e "PRODUCT_ID=$productId" -e "RUN_ID=$runId" scripts/benchmark/order-concurrency.js
    $orderExit = $LASTEXITCODE

    $stock, $orders, $units, $negative = (Invoke-BenchmarkSql @"
SELECT p.stock_quantity, count(DISTINCT d.order_id), coalesce(sum(d.quantity), 0),
       (SELECT count(*) FROM products WHERE stock_quantity < 0)
FROM products p LEFT JOIN order_details d ON d.product_id = p.id
WHERE p.id = $productId AND p.slug = '$slug'
GROUP BY p.id;
"@) -split '\|'
    $databasePass = $stock -eq '0' -and $orders -eq '1' -and $units -eq '1' -and $negative -eq '0'
    $search = Get-Content -Raw $searchSummary | ConvertFrom-Json
    $checkout = Get-Content -Raw $orderSummary | ConvertFrom-Json
    $p95 = $search.metrics.'http_req_duration{phase:measured}'.'p(95)'
    $verdict = if ($searchExit -eq 0 -and $orderExit -eq 0 -and $databasePass) { 'PASS' } else { 'FAIL' }

    @"
# Kết quả k6 VoltechStore

Ngày chạy $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz')). API $base. PostgreSQL $database.

| Chỉ số | Kết quả | Điều kiện |
|---|---:|---:|
| Sản phẩm seed benchmark | $count | 100000 |
| HTTP p95 tìm ThinkPad, category=$categoryId, minPrice=100 (ms) | $p95 | < 200 |
| Request tìm kiếm đo sau warm-up | $($search.metrics.iterations.count) | Khoảng 900 |
| Tỷ lệ request tìm kiếm lỗi | $($search.metrics.'http_req_failed{phase:measured}'.value) | 0 |
| Iteration tìm kiếm bị bỏ | $($search.metrics.dropped_iterations.count ?? 0) | 0 |
| Checkout thực hiện | $($checkout.metrics.iterations.count) | 20 |
| HTTP 201 | $($checkout.metrics.checkout_created.count) | 1 |
| HTTP 409 Hết hàng | $($checkout.metrics.checkout_out_of_stock.count) | 19 |
| Phản hồi bất thường | $($checkout.metrics.checkout_unexpected.count) | 0 |
| Trễ lớn nhất so với mốc bắn chung (ms) | $($checkout.metrics.checkout_launch_offset_ms.max) | < 250 |
| Tồn kho fixture sau checkout | $stock | 0 |
| Số đơn mua fixture trong DB | $orders | 1 |
| Tổng số lượng bán của fixture trong DB | $units | 1 |
| Số sản phẩm âm kho trong DB | $negative | 0 |

Mã thoát k6 tìm kiếm $searchExit và checkout $orderExit. Kết luận **$verdict**.
Fixture $productId có tồn ban đầu 1. Tài khoản, fixture và đơn test được giữ trong DB benchmark để đối chiếu.
"@ | Set-Content -LiteralPath $report -Encoding utf8
    Write-Host "Report: $report"
    if ($verdict -ne 'PASS') { throw 'One or more performance checks failed.' }
}
finally {
    Pop-Location
    Remove-Item -LiteralPath $searchSummary, $orderSummary -ErrorAction SilentlyContinue
}
