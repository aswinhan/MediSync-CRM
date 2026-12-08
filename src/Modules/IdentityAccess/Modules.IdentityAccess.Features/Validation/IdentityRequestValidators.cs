using FluentValidation;
using Modules.IdentityAccess.Domain.Constants;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Features.Validation;

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(request => request.Password)
            .NotEmpty()
            .MaximumLength(200);
    }
}

internal sealed class MfaVerifyRequestValidator : AbstractValidator<MfaVerifyRequest>
{
    public MfaVerifyRequestValidator()
    {
        RuleFor(request => request.ChallengeToken)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(request => request.Code)
            .NotEmpty()
            .Matches("^[0-9]{6}$")
            .WithMessage("MFA verification code must be 6 digits.");
    }
}

internal sealed class PasskeyVerifyRequestValidator : AbstractValidator<PasskeyVerifyRequest>
{
    public PasskeyVerifyRequestValidator()
    {
        RuleFor(request => request.CredentialJson)
            .NotEmpty();
    }
}

internal sealed class UpdateRolePermissionsRequestValidator : AbstractValidator<UpdateRolePermissionsRequest>
{
    public UpdateRolePermissionsRequestValidator()
    {
        RuleFor(request => request.PermissionCodes)
            .NotNull();

        RuleForEach(request => request.PermissionCodes)
            .NotEmpty()
            .Must(code => Permissions.AllCodes.Contains(code.Trim()))
            .WithMessage("Permission code '{PropertyValue}' is not a registered MediSync permission.");
    }
}

internal sealed class CreateRbacUserRequestValidator : AbstractValidator<CreateRbacUserRequest>
{
    public CreateRbacUserRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(request => request.FullName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(request => request.RoleName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(request => request.TemporaryPassword)
            .NotEmpty()
            .MinimumLength(12)
            .MaximumLength(200);
    }
}
