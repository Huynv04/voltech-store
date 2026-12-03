using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Cart;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Application.Services;

public sealed class CartService(IAppDbContext db)
{
    public async Task<CartDto> GetAsync(int userId, CancellationToken ct)
    {
        var cart = await db.Carts.AsNoTracking().Include(c => c.Items)
            .SingleOrDefaultAsync(c => c.UserId == userId, ct);
        return await BuildCartAsync(cart, ct);
    }

    public Task<CartDto> AddAsync(int userId, AddCartItemRequest request, CancellationToken ct)
        => ChangeAsync(userId, async cart =>
        {
            var product = await FindAvailableProductAsync(request.ProductId, ct);
            var item = cart.Items.SingleOrDefault(i => i.ProductId == request.ProductId);
            var newQuantity = (long)(item?.Quantity ?? 0) + request.Quantity;
            EnsureStock(product, newQuantity);

            if (item is null)
                cart.Items.Add(new CartItem { ProductId = request.ProductId, Quantity = (int)newQuantity });
            else
                item.Quantity = (int)newQuantity;
        }, ct);

    public Task<CartDto> UpdateAsync(int userId, int productId, UpdateCartItemRequest request, CancellationToken ct)
        => ChangeAsync(userId, async cart =>
        {
            var item = FindItem(cart, productId);
            var product = await FindAvailableProductAsync(productId, ct);
            EnsureStock(product, request.Quantity);
            item.Quantity = request.Quantity;
        }, ct);

    public Task<CartDto> RemoveAsync(int userId, int productId, CancellationToken ct)
        => ChangeAsync(userId, cart =>
        {
            var item = FindItem(cart, productId);
            cart.Items.Remove(item);
            db.CartItems.Remove(item);
            return Task.CompletedTask;
        }, ct);

    public Task<CartDto> MergeAsync(int userId, MergeCartRequest request, CancellationToken ct)
    {
        if (request.Items.Any(i => i is null))
            throw new ArgumentException("Danh sách gộp giỏ chứa sản phẩm không hợp lệ.");

        var guestQuantities = request.Items.GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(i => (long)i.Quantity));

        return ChangeAsync(userId, async cart =>
        {
            if (guestQuantities.Count == 0)
                return;

            var productIds = guestQuantities.Keys.ToArray();
            var stockByProduct = await db.Products.AsNoTracking()
                .Where(p => productIds.Contains(p.Id) && p.IsActive && p.StockQuantity > 0)
                .Select(p => new { p.Id, p.StockQuantity })
                .ToDictionaryAsync(p => p.Id, p => p.StockQuantity, ct);
            var existingItems = cart.Items.ToDictionary(i => i.ProductId);

            foreach (var (productId, quantity) in guestQuantities)
            {
                if (!stockByProduct.TryGetValue(productId, out var stock))
                    continue;

                existingItems.TryGetValue(productId, out var item);
                var mergedQuantity = (int)Math.Min((item?.Quantity ?? 0) + quantity, stock);
                if (item is null)
                    cart.Items.Add(new CartItem { ProductId = productId, Quantity = mergedQuantity });
                else
                    item.Quantity = mergedQuantity;
            }
        }, ct);
    }

    private async Task<CartDto> ChangeAsync(int userId, Func<Cart, Task> change, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Khóa theo tài khoản để tuần tự hóa cả lần tạo giỏ đầu tiên lẫn các cập nhật.
        if (!await db.LockCartOwnerAsync(userId, ct))
            throw new UnauthorizedAccessException("Không tìm thấy tài khoản.");

        var existingCart = await db.Carts.Include(c => c.Items).SingleOrDefaultAsync(c => c.UserId == userId, ct);
        var cart = existingCart ?? new Cart { UserId = userId };
        await change(cart);

        if (existingCart is not null || cart.Items.Count > 0)
        {
            if (existingCart is null)
                db.Carts.Add(cart);

            cart.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        var result = await BuildCartAsync(cart, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    private async Task<CartDto> BuildCartAsync(Cart? cart, CancellationToken ct)
    {
        if (cart is null || cart.Items.Count == 0)
            return new CartDto([], 0, 0);

        var productIds = cart.Items.Select(i => i.ProductId).ToArray();
        var products = await db.Products.IgnoreQueryFilters().AsNoTracking()
            .Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var items = new List<CartItemDto>(cart.Items.Count);
        foreach (var item in cart.Items.OrderBy(i => i.Id))
        {
            if (!products.TryGetValue(item.ProductId, out var product))
                continue;

            var availableStock = product.IsActive && !product.IsDeleted ? product.StockQuantity : 0;
            var canFulfill = availableStock >= item.Quantity;
            var lineTotal = canFulfill ? product.EffectivePrice * item.Quantity : 0;
            items.Add(new CartItemDto(item.ProductId, product.Name, product.Slug, product.ImageUrl,
                item.Quantity, availableStock, product.EffectivePrice, canFulfill, lineTotal));
        }

        return new CartDto(items, items.Sum(i => (long)i.Quantity), items.Sum(i => i.LineTotal));
    }

    private async Task<Product> FindAvailableProductAsync(int productId, CancellationToken ct)
        => await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == productId && p.IsActive, ct)
            ?? throw new KeyNotFoundException("Sản phẩm không khả dụng.");

    private static CartItem FindItem(Cart cart, int productId)
        => cart.Items.SingleOrDefault(i => i.ProductId == productId)
            ?? throw new KeyNotFoundException("Không tìm thấy sản phẩm trong giỏ của bạn.");

    private static void EnsureStock(Product product, long quantity)
    {
        if (quantity > product.StockQuantity)
            throw new ConflictException($"Số lượng vượt quá tồn kho khả dụng ({product.StockQuantity}).");
    }
}
