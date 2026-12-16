// System packages
global using System.Reflection;
global using System.Text.Json;

// Microsoft packages
global using Microsoft.AspNetCore.Authorization;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.OpenApi;

// 3rd-party packages
global using Swashbuckle.AspNetCore.SwaggerGen;

// Internal packages
global using MediSync.Host.Extensions;
global using MediSync.Host.OpenApi;
global using MediSync.Host.Seeding;

global using Modules.ActivityAudit.Features;
global using Modules.ActivityAudit.Infrastructure;
global using Modules.ActivityAudit.Infrastructure.Persistence;

global using Modules.Common.API.Exceptions;
global using Modules.Common.API.Extensions;
global using Modules.Common.API.Middleware;
global using Modules.Common.API.Serialization;
global using Modules.Common.Application.DependencyInjection;
global using Modules.Common.Infrastructure.DependencyInjection;

global using Modules.Documents.Features;
global using Modules.Documents.Infrastructure;
global using Modules.Documents.Infrastructure.Persistence;

global using Modules.IdentityAccess.Features;
global using Modules.IdentityAccess.Infrastructure;
global using Modules.IdentityAccess.Infrastructure.Persistence;
global using Modules.IdentityAccess.Infrastructure.Seeding;

global using Modules.Organization.Features;
global using Modules.Organization.Infrastructure;
global using Modules.Organization.Infrastructure.Persistence;

global using Modules.Practitioner.Features;
global using Modules.Practitioner.Infrastructure;
global using Modules.Practitioner.Infrastructure.Persistence;

global using Modules.SalesforceIntegration.Domain.Entities;
global using Modules.SalesforceIntegration.Features;
global using Modules.SalesforceIntegration.Infrastructure;
global using Modules.SalesforceIntegration.Infrastructure.Persistence;

global using Modules.Submissions.Features;
global using Modules.Submissions.Infrastructure;
global using Modules.Submissions.Infrastructure.Persistence;