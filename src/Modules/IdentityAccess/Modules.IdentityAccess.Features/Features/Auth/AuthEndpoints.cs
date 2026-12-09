using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.API.Abstractions;
using Modules.Common.API.Extensions;
using Modules.IdentityAccess.Features.Abstractions;
using Modules.IdentityAccess.Features.Validation;
using Modules.IdentityAccess.PublicApi.Contracts;

namespace Modules.IdentityAccess.Features.Features.Auth;

public sealed class LoginEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/auth/login",
                async (
                    [FromBody] LoginRequest request,
                    IValidator<LoginRequest> validator,
                    IIdentityAuthWorkflowService authWorkflowService,
                    CancellationToken cancellationToken) =>
                {
                    var validationError = await EndpointRequestValidation.ValidateAsync(
                        validator,
                        request,
                        cancellationToken);
                    if (validationError is not null)
                    {
                        return validationError.ToProblemDetailsResult();
                    }

                    var loginResult = await authWorkflowService.LoginWithPasswordAsync(request, cancellationToken);
                    return loginResult.ToHttpResult();
                })
            .AllowAnonymous()
            .WithName(nameof(LoginEndpoint))
            .WithTags("Auth");
    }
}

public sealed class RegisterEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/auth/register",
                async (
                    [FromBody] RegisterRequest request,
                    IValidator<RegisterRequest> validator,
                    IIdentityAuthWorkflowService authWorkflowService,
                    CancellationToken cancellationToken) =>
                {
                    var validationError = await EndpointRequestValidation.ValidateAsync(
                        validator,
                        request,
                        cancellationToken);
                    if (validationError is not null)
                    {
                        return validationError.ToProblemDetailsResult();
                    }

                    var registerResult = await authWorkflowService.RegisterAsync(request, cancellationToken);
                    return registerResult.ToHttpResult();
                })
            .AllowAnonymous()
            .WithName(nameof(RegisterEndpoint))
            .WithTags("Auth");
    }
}

public sealed class LogoutEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/auth/logout",
                async (
                    IIdentityAuthWorkflowService authWorkflowService,
                    CancellationToken cancellationToken) =>
                {
                    var logoutResult = await authWorkflowService.LogoutAsync(cancellationToken);
                    return logoutResult.ToHttpResult();
                })
            .RequireAuthorization()
            .WithName(nameof(LogoutEndpoint))
            .WithTags("Auth");
    }
}

public sealed class CurrentSessionEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapGet(
                "/auth/me",
                async (
                    ClaimsPrincipal userPrincipal,
                    IIdentityAuthWorkflowService authWorkflowService,
                    CancellationToken cancellationToken) =>
                {
                    var userIdClaim = userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (!Guid.TryParse(userIdClaim, out var userId))
                    {
                        return Results.Unauthorized();
                    }

                    var sessionResult = await authWorkflowService.GetCurrentSessionAsync(userId, cancellationToken);
                    return sessionResult.ToHttpResult();
                })
            .RequireAuthorization()
            .WithName(nameof(CurrentSessionEndpoint))
            .WithTags("Auth");
    }
}
