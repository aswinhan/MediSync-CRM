// System packages
global using System.Net;
global using System.Net.Http.Json;
global using System.Security.Claims;
global using System.Text;
global using System.Text.Encodings.Web;
global using System.Text.Json;

// Microsoft packages
global using Microsoft.AspNetCore.Antiforgery;
global using Microsoft.AspNetCore.Authentication;
global using Microsoft.AspNetCore.Builder;
global using Microsoft.AspNetCore.DataProtection;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.TestHost;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.Infrastructure;
global using Microsoft.EntityFrameworkCore.Migrations;
global using Microsoft.Extensions.Caching.Distributed;
global using Microsoft.Extensions.Caching.Memory;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.DependencyInjection.Extensions;
global using Microsoft.Extensions.Hosting;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Options;
global using Microsoft.VisualStudio.TestTools.UnitTesting;

// 3rd-party packages
global using FluentAssertions;
global using FluentValidation;
global using NSubstitute;
global using WireMock.RequestBuilders;
global using WireMock.ResponseBuilders;
global using WireMock.Server;

// Internal packages
global using MediSync.Host.OpenApi;
global using MediSync.Host.Seeding;

global using Modules.ActivityAudit.Domain.Enums;
global using Modules.ActivityAudit.Features;
global using Modules.ActivityAudit.Features.Abstractions;
global using Modules.ActivityAudit.Infrastructure;
global using Modules.ActivityAudit.Infrastructure.Abstractions;
global using Modules.ActivityAudit.Infrastructure.Diffing;
global using Modules.ActivityAudit.Infrastructure.Persistence;
global using Modules.ActivityAudit.Infrastructure.Services;
global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.API.Extensions;
global using Modules.Common.API.Middleware;
global using Modules.Common.Application.Abstractions.Time;
global using Modules.Common.Application.DependencyInjection;
global using Modules.Common.Domain.Primitives;
global using Modules.Common.Infrastructure.DependencyInjection;
global using Modules.Common.Infrastructure.Time;

global using Modules.Documents.Features;
global using Modules.Documents.Features.Abstractions;
global using Modules.Documents.Infrastructure;
global using Modules.Documents.Infrastructure.Persistence;
global using Modules.Documents.Infrastructure.Services;
global using Modules.Documents.PublicApi.Abstractions;
global using Modules.Documents.PublicApi.Contracts;

global using Modules.IdentityAccess.Domain.Constants;
global using Modules.IdentityAccess.Domain.Entities;
global using Modules.IdentityAccess.Features;
global using Modules.IdentityAccess.Infrastructure;
global using Modules.IdentityAccess.Infrastructure.Persistence;
global using Modules.IdentityAccess.Infrastructure.Seeding;

global using Modules.Organization.Features;
global using Modules.Organization.Features.Abstractions;
global using Modules.Organization.Infrastructure;
global using Modules.Organization.Infrastructure.Persistence;
global using Modules.Organization.Infrastructure.Security;
global using Modules.Organization.Infrastructure.Services;
global using Modules.Organization.PublicApi.Abstractions;
global using Modules.Organization.PublicApi.Contracts;

global using Modules.Practitioner.Features;
global using Modules.Practitioner.Features.Abstractions;
global using Modules.Practitioner.Infrastructure;
global using Modules.Practitioner.Infrastructure.Persistence;
global using Modules.Practitioner.Infrastructure.Security;
global using Modules.Practitioner.Infrastructure.Services;
global using Modules.Practitioner.PublicApi.Abstractions;
global using Modules.Practitioner.PublicApi.Contracts;

global using Modules.SalesforceIntegration.Domain;
global using Modules.SalesforceIntegration.Features;
global using Modules.SalesforceIntegration.Features.Abstractions;
global using Modules.SalesforceIntegration.Infrastructure;
global using Modules.SalesforceIntegration.Infrastructure.Configuration;
global using Modules.SalesforceIntegration.Infrastructure.Http;
global using Modules.SalesforceIntegration.Infrastructure.Persistence;
global using Modules.SalesforceIntegration.Infrastructure.Security;
global using Modules.SalesforceIntegration.Infrastructure.Services;
global using Modules.SalesforceIntegration.PublicApi.Contracts;

global using Modules.Submissions.Domain.Enums;
global using Modules.Submissions.Features;
global using Modules.Submissions.Infrastructure;
global using Modules.Submissions.Infrastructure.Persistence;
global using Modules.Submissions.Infrastructure.Services;
global using Modules.Submissions.PublicApi.Abstractions;
global using Modules.Submissions.PublicApi.Contracts;