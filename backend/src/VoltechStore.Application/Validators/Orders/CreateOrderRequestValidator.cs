using FluentValidation;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Application.Validators.Orders;

public sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderRequestValidator()
    {
        RuleFor(x => x.ReceiverName == null ? null : x.ReceiverName.Trim())
            .NotEmpty().Length(2, 150).WithMessage("Tên người nhận phải có từ 2 đến 150 ký tự.")
            .OverridePropertyName(nameof(CreateOrderRequest.ReceiverName));
        RuleFor(x => x.ReceiverPhone == null ? null : x.ReceiverPhone.Trim())
            .NotEmpty().Matches(@"\A0[35789][0-9]{8}\z").WithMessage("Số điện thoại người nhận không hợp lệ.")
            .OverridePropertyName(nameof(CreateOrderRequest.ReceiverPhone));
        RuleFor(x => x.ShippingAddress == null ? null : x.ShippingAddress.Trim())
            .NotEmpty().Length(10, 500).WithMessage("Địa chỉ giao hàng phải có từ 10 đến 500 ký tự.")
            .OverridePropertyName(nameof(CreateOrderRequest.ShippingAddress));
        RuleFor(x => x.OrderNote).MaximumLength(500);
        RuleFor(x => x.PaymentMethod).Must(method => method is nameof(PaymentMethod.COD) or nameof(PaymentMethod.VNPay))
            .WithMessage("Phương thức thanh toán phải là COD hoặc VNPay.");
    }
}
