using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;
using Modules.Common.Domain.Primitives;

namespace Modules.Common.Application.Behaviors;

public sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        logger.LogInformation("Executing MediatR request {RequestName}", requestName);

        var response = await next(cancellationToken);

        stopwatch.Stop();

        if (response.IsSuccess)
        {
            logger.LogInformation(
                "Completed MediatR request {RequestName} in {ElapsedMilliseconds} ms",
                requestName,
                stopwatch.ElapsedMilliseconds);
        }
        else
        {
            logger.LogWarning(
                "MediatR request {RequestName} failed with {ErrorCode} in {ElapsedMilliseconds} ms",
                requestName,
                response.Error.Code,
                stopwatch.ElapsedMilliseconds);
        }

        return response;
    }
}
