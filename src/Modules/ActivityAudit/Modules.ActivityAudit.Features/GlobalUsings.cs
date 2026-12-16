// System packages
global using System.Reflection;
global using System.Security.Claims;
global using System.Text.Json;

// Microsoft packages
global using Microsoft.AspNetCore.Authorization;
global using Microsoft.AspNetCore.Builder;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.Mvc;
global using Microsoft.AspNetCore.Routing;
global using Microsoft.Extensions.DependencyInjection;

// 3rd-party packages
global using FluentValidation;
global using MediatR;

// Internal packages
global using Modules.ActivityAudit.Features.Abstractions;
global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.API.Abstractions;
global using Modules.Common.API.Extensions;
global using Modules.Common.Domain.Primitives;

global using Modules.IdentityAccess.PublicApi.Contracts;
global using Modules.IdentityAccess.PublicApi.Events;