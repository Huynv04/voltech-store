\if :{?category_id}
\else
\set category_id 1
\endif

SELECT count(*) AS total_products,
       count(*) FILTER (WHERE slug LIKE 'benchmark-seed-%') AS benchmark_products
FROM products;

-- Cùng điều kiện với API khi searchTerm=ThinkPad&categoryId=1&minPrice=100.
EXPLAIN (ANALYZE, BUFFERS)
SELECT count(*)
FROM products
WHERE NOT is_deleted AND is_active AND category_id = :category_id AND catalog_price >= 100
  AND (name ILIKE '%ThinkPad%' OR sku ILIKE '%ThinkPad%');

EXPLAIN (ANALYZE, BUFFERS)
SELECT p.*, i.id AS image_id, i.image_url AS gallery_image_url, i.display_order
FROM (
    SELECT id, category_id, name, slug, sku, price, discount_price, stock_quantity,
           is_active, description, image_url, created_at
    FROM products
    WHERE NOT is_deleted AND is_active AND category_id = :category_id AND catalog_price >= 100
      AND (name ILIKE '%ThinkPad%' OR sku ILIKE '%ThinkPad%')
    ORDER BY created_at DESC, id DESC
    LIMIT 20
) AS p
LEFT JOIN product_images AS i ON p.id = i.product_id
ORDER BY p.created_at DESC, p.id DESC;

-- Kiểm tra thêm bộ lọc chọn lọc theo khoảng giá, sắp xếp theo giá bán hiệu lực.
EXPLAIN (ANALYZE, BUFFERS)
SELECT id, catalog_price
FROM products
WHERE NOT is_deleted AND is_active AND category_id = :category_id
  AND catalog_price BETWEEN 15000000 AND 15100000
ORDER BY catalog_price, id DESC
LIMIT 20;
