using FluentValidation;
using Modules.Common.Domain.Primitives;

namespace Modules.IdentityAccess.Features.Validation;

internal static class EndpointRequestValidation
{
    public static async Task<Error?> ValidateAsync<TRequest>(
        IValidator<TRequest> validator,
        TRequest request,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (validationResult.IsValid)
        {
            return null;
        }

        var errors = validationResult.Errors
            .Select(failure => Error.Validation(failure.PropertyName, failure.ErrorMessage))
            .ToArray();

        return Error.Validation(
            "Validation.Failed",
            "One or more validation errors occurred.",
            errors);
    }
}
