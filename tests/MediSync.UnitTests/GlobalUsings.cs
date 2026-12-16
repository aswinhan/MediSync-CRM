// System packages
global using System.Net;
global using System.Security.Claims;
global using System.Text;
global using System.Text.Json;

// Microsoft packages
global using Microsoft.AspNetCore.Authentication;
global using Microsoft.AspNetCore.Authentication.Cookies;
global using Microsoft.AspNetCore.Authorization;
global using Microsoft.AspNetCore.DataProtection;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.Identity;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.Extensions.Caching.Distributed;
global using Microsoft.Extensions.Caching.Memory;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Hosting;
global using Microsoft.Extensions.Options;
global using Microsoft.VisualStudio.TestTools.UnitTesting;

// 3rd-party packages
global using FluentAssertions;
global using FluentValidation;
global using MediatR;
global using NSubstitute;
global using Polly.Timeout;

// Internal packages
global using Modules.ActivityAudit.Domain.Enums;
global using Modules.ActivityAudit.Features.Abstractions;
global using Modules.ActivityAudit.Infrastructure.Abstractions;
global using Modules.ActivityAudit.Infrastructure.Diffing;
global using Modules.ActivityAudit.Infrastructure.Persistence;
global using Modules.ActivityAudit.Infrastructure.Services;
global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.Application.Abstractions.Time;
global using Modules.Common.Domain.Primitives;
global using Modules.Common.Infrastructure.Time;

global using Modules.Documents.Domain.Enums;
global using Modules.Documents.Domain.Services;
global using Modules.Documents.Features.Abstractions;
global using Modules.Documents.Infrastructure.Persistence;
global using Modules.Documents.Infrastructure.Services;
global using Modules.Documents.Infrastructure.Storage;
global using Modules.Documents.PublicApi.Abstractions;
global using Modules.Documents.PublicApi.Contracts;

global using Modules.IdentityAccess.Domain.Constants;
global using Modules.IdentityAccess.Domain.Entities;
global using Modules.IdentityAccess.Features.Abstractions;
global using Modules.IdentityAccess.Infrastructure.Authorization;
global using Modules.IdentityAccess.Infrastructure.Persistence;
global using Modules.IdentityAccess.Infrastructure.Security;
global using Modules.IdentityAccess.Infrastructure.Seeding;
global using Modules.IdentityAccess.Infrastructure.Services;
global using Modules.IdentityAccess.PublicApi.Contracts;
global using Modules.IdentityAccess.PublicApi.Events;

global using Modules.Organization.Domain.Entities;
global using Modules.Organization.Domain.Enums;
global using Modules.Organization.Domain.ValueObjects;
global using Modules.Organization.Features.Abstractions;
global using Modules.Organization.Features.Validation;
global using Modules.Organization.Infrastructure.Persistence;
global using Modules.Organization.Infrastructure.Security;
global using Modules.Organization.Infrastructure.Services;
global using Modules.Organization.PublicApi.Abstractions;
global using Modules.Organization.PublicApi.Contracts;

global using Modules.Practitioner.Domain.Entities;
global using Modules.Practitioner.Domain.Enums;
global using Modules.Practitioner.Domain.ValueObjects;
global using Modules.Practitioner.Features.Abstractions;
global using Modules.Practitioner.Features.Validation;
global using Modules.Practitioner.Infrastructure.Persistence;
global using Modules.Practitioner.Infrastructure.Security;
global using Modules.Practitioner.Infrastructure.Services;
global using Modules.Practitioner.PublicApi.Abstractions;
global using Modules.Practitioner.PublicApi.Contracts;

global using Modules.SalesforceIntegration.Infrastructure.Configuration;
global using Modules.SalesforceIntegration.Infrastructure.Http;
global using Modules.SalesforceIntegration.Infrastructure.Persistence;
global using Modules.SalesforceIntegration.Infrastructure.Security;
global using Modules.SalesforceIntegration.Infrastructure.Serialization;
global using Modules.SalesforceIntegration.Infrastructure.Services;
global using Modules.SalesforceIntegration.PublicApi.Contracts;