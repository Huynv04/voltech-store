using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoltechStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OptimizeCatalogSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_products_catalog_filter",
                table: "products");

            migrationBuilder.AddColumn<decimal>(
                name: "catalog_price",
                table: "products",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                computedColumnSql: "COALESCE(discount_price, price)",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "ix_products_catalog_filter",
                table: "products",
                columns: new[] { "category_id", "catalog_price" },
                filter: "is_deleted = false AND is_active = true");

            migrationBuilder.CreateIndex(
                name: "ix_products_sku_trgm",
                table: "products",
                column: "sku",
                filter: "is_deleted = false")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_products_catalog_filter",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_sku_trgm",
                table: "products");

            migrationBuilder.DropColumn(
                name: "catalog_price",
                table: "products");

            migrationBuilder.CreateIndex(
                name: "ix_products_catalog_filter",
                table: "products",
                columns: new[] { "category_id", "price" },
                filter: "is_deleted = false AND is_active = true");
        }
    }
}
