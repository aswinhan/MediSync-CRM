using System.Reflection;
using FluentValidation;
using MediatR;
using Modules.Common.Domain.Primitives;

namespace Modules.Common.Application.Behaviors;

public sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
        {
            return await next(cancellationToken);
        }

        var validationContext = new ValidationContext<TRequest>(request);
        var validationResults = await Task.WhenAll(
            validators.Select(validator => validator.ValidateAsync(validationContext, cancellationToken)));

        var validationFailures = validationResults
            .SelectMany(validationResult => validationResult.Errors)
            .Where(validationFailure => validationFailure is not null)
            .Select(validationFailure => Error.Validation(
                validationFailure.ErrorCode,
                validationFailure.ErrorMessage))
            .Distinct()
            .ToArray();

        if (validationFailures.Length == 0)
        {
            return await next(cancellationToken);
        }

        var aggregateError = Error.Validation(
            "Validation.Failed",
            "One or more validation errors occurred.",
            validationFailures);

        return CreateValidationFailureResult(aggregateError);
    }

    private static TResponse CreateValidationFailureResult(Error validationError)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)Result.Failure(validationError);
        }

        var valueType = typeof(TResponse).GetGenericArguments()[0];
        var failureMethod = typeof(Result)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(methodInfo =>
                methodInfo.Name == nameof(Result.Failure) &&
                methodInfo.IsGenericMethodDefinition &&
                methodInfo.GetParameters().Length == 1)
            .MakeGenericMethod(valueType);

        var typedResult = failureMethod.Invoke(null, [validationError]) as TResponse;
        return typedResult ?? throw new InvalidOperationException(
            $"Unable to construct validation failure result for {typeof(TResponse).FullName}.");
    }
}
