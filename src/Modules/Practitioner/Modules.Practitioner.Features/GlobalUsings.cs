global using Microsoft.AspNetCore.Builder;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.Routing;

global using FluentValidation;

global using Modules.Common.API.Abstractions;
global using Modules.Common.API.Extensions;
global using Modules.Practitioner.Features.Abstractions;
global using Modules.Practitioner.PublicApi.Contracts;
global using Modules.Common.Domain.Primitives;
global using System.Security.Claims;
global using Microsoft.AspNetCore.Mvc;
global using Modules.IdentityAccess.PublicApi.Contracts;
global using Modules.Practitioner.Domain.Constants;
global using System.Reflection;
global using Microsoft.Extensions.DependencyInjection;