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

public sealed class VerifyMfaEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/auth/mfa/verify",
                async (
                    [FromBody] MfaVerifyRequest request,
                    IValidator<MfaVerifyRequest> validator,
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

                    var verifyResult = await authWorkflowService.VerifyMfaChallengeAsync(request, cancellationToken);
                    return verifyResult.ToHttpResult();
                })
            .AllowAnonymous()
            .WithName(nameof(VerifyMfaEndpoint))
            .WithTags("Auth");
    }
}

public sealed class MfaSetupEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/auth/mfa/setup",
                async (
                    ClaimsPrincipal userPrincipal,
                    [FromBody] MfaConfirmRequest? confirmRequest,
                    IIdentityAuthWorkflowService authWorkflowService,
                    CancellationToken cancellationToken) =>
                {
                    var userIdClaim = userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (!Guid.TryParse(userIdClaim, out var userId))
                    {
                        return Results.Unauthorized();
                    }

                    if (confirmRequest is not null && !string.IsNullOrWhiteSpace(confirmRequest.Code))
                    {
                        var confirmResult = await authWorkflowService.ConfirmMfaEnrollmentAsync(
                            userId,
                            confirmRequest,
                            cancellationToken);
                        return confirmResult.ToHttpResult();
                    }

                    var setupResult = await authWorkflowService.BeginMfaEnrollmentAsync(userId, cancellationToken);
                    return setupResult.ToHttpResult();
                })
            .RequireAuthorization()
            .WithName(nameof(MfaSetupEndpoint))
            .WithTags("Auth");
    }
}

public sealed class PasskeyOptionsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/auth/passkey/options",
                async (
                    [FromBody] PasskeyOptionsRequest request,
                    IIdentityAuthWorkflowService authWorkflowService,
                    CancellationToken cancellationToken) =>
                {
                    var optionsResult = await authWorkflowService.CreatePasskeyRequestOptionsAsync(
                        request,
                        cancellationToken);
                    return optionsResult.ToHttpResult();
                })
            .AllowAnonymous()
            .WithName(nameof(PasskeyOptionsEndpoint))
            .WithTags("Auth");
    }
}

public sealed class PasskeyVerifyEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        routeBuilder.MapPost(
                "/auth/passkey/verify",
                async (
                    [FromBody] PasskeyVerifyRequest request,
                    IValidator<PasskeyVerifyRequest> validator,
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

                    var verifyResult = await authWorkflowService.VerifyPasskeyAssertionAsync(request, cancellationToken);
                    return verifyResult.ToHttpResult();
                })
            .AllowAnonymous()
            .WithName(nameof(PasskeyVerifyEndpoint))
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
