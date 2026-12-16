// System packages
global using System.Reflection;
global using System.Security.Claims;

// Microsoft packages
global using Microsoft.AspNetCore.Builder;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.Mvc;
global using Microsoft.AspNetCore.Routing;
global using Microsoft.Extensions.DependencyInjection;

// 3rd-party packages
global using FluentValidation;

// Internal packages
global using Modules.Common.API.Abstractions;
global using Modules.Common.API.Extensions;
global using Modules.Common.Domain.Primitives;

global using Modules.IdentityAccess.PublicApi.Contracts;

global using Modules.Organization.Domain.Constants;
global using Modules.Organization.Features.Abstractions;
global using Modules.Organization.PublicApi.Abstractions;
global using Modules.Organization.PublicApi.Contracts;