using FluentValidation;
using VoltechStore.Application.DTOs.Users;

namespace VoltechStore.Application.Validators.Users;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => x.FullName is not null || x.PhoneNumber is not null)
            .WithMessage("Cần cung cấp họ tên hoặc số điện thoại.");

        RuleFor(x => x.FullName!.Trim())
            .Length(2, 100).WithMessage("Họ và tên phải có từ 2 đến 100 ký tự.")
            .When(x => x.FullName is not null);

        RuleFor(x => x.PhoneNumber!.Trim())
            .Matches(@"\A0[35789][0-9]{8}\z").WithMessage("Số điện thoại Việt Nam không hợp lệ.")
            .When(x => x.PhoneNumber is not null);
    }
}
