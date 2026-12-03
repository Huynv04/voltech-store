using FluentValidation;
using VoltechStore.Application.DTOs.Catalog;

namespace VoltechStore.Application.Validators.Catalog;

public sealed class SaveCategoryRequestValidator : AbstractValidator<SaveCategoryRequest>
{
    public SaveCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(64).Matches(@"\A[A-Z0-9-]+\z");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(1000).PrecisionScale(18, 2, true);
        RuleFor(x => x.StockQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountPrice!.Value)
            .GreaterThan(0).LessThan(x => x.Price).PrecisionScale(18, 2, true)
            .When(x => x.DiscountPrice.HasValue);
    }
}
