using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Modules.Common.Domain.Primitives;

namespace Modules.Common.API.Extensions;

public static class EndpointResultsExtensions
{
    public static IResult ToHttpResult(this Result result)
    {
        return result.IsSuccess
            ? TypedResults.NoContent()
            : result.Error.ToProblemDetailsResult();
    }

    public static IResult ToHttpResult<TValue>(
        this Result<TValue> result,
        Func<TValue, IResult>? onSuccess = null)
    {
        if (result.IsSuccess)
        {
            return onSuccess is not null
                ? onSuccess(result.Value)
                : TypedResults.Ok(result.Value);
        }

        return result.Error.ToProblemDetailsResult();
    }

    public static IResult ToProblemDetailsResult(this Error error)
    {
        if (error.Type == ErrorType.Validation && error.ValidationErrors is { Count: > 0 })
        {
            var validationErrorMap = error.ValidationErrors
                .GroupBy(validationError => validationError.Code)
                .ToDictionary(
                    errorGroup => string.IsNullOrWhiteSpace(errorGroup.Key) ? "Validation" : errorGroup.Key,
                    errorGroup => errorGroup.Select(item => item.Description).ToArray());

            var validationProblem = new HttpValidationProblemDetails(validationErrorMap)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
                Detail = error.Description,
                Type = "https://tools.ietf.org/html/rfc7807",
            };

            return TypedResults.Problem(validationProblem);
        }

        var (statusCode, title) = MapStatusCodeAndTitle(error.Type);
        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = error.Description,
            Type = "https://tools.ietf.org/html/rfc7807",
        };
        problemDetails.Extensions["errorCode"] = error.Code;

        return TypedResults.Problem(problemDetails);
    }

    private static (int StatusCode, string Title) MapStatusCodeAndTitle(ErrorType errorType) =>
        errorType switch
        {
            ErrorType.Validation => (StatusCodes.Status400BadRequest, "Validation Error"),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Resource Not Found"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Resource Conflict"),
            ErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            ErrorType.Locked => (StatusCodes.Status423Locked, "Resource Locked"),
            _ => (StatusCodes.Status500InternalServerError, "Server Failure"),
        };
}
