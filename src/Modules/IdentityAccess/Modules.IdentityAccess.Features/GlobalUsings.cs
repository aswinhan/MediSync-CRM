global using System.Security.Claims;

global using Microsoft.AspNetCore.Builder;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.Mvc;
global using Microsoft.AspNetCore.Routing;

global using FluentValidation;

global using Modules.Common.API.Abstractions;
global using Modules.Common.API.Extensions;
global using Modules.Common.Domain.Primitives;
global using Modules.IdentityAccess.Domain.Constants;
global using Modules.IdentityAccess.Features.Abstractions;
global using Modules.IdentityAccess.Features.Validation;
global using Modules.IdentityAccess.PublicApi.Contracts;
global using Modules.IdentityAccess.PublicApi.Abstractions;
global using System.Reflection;
global using Microsoft.Extensions.DependencyInjection;