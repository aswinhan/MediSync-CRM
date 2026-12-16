// System packages
global using System;
global using System.Diagnostics;
global using System.Net;
global using System.Net.Http.Headers;
global using System.Security.Claims;
global using System.Security.Cryptography;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Serialization;

// Microsoft packages
global using Microsoft.AspNetCore.DataProtection;
global using Microsoft.AspNetCore.Http;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.Design;
global using Microsoft.EntityFrameworkCore.Infrastructure;
global using Microsoft.EntityFrameworkCore.Migrations;
global using Microsoft.Extensions.Caching.Distributed;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Options;

// 3rd-party packages
global using Polly;
global using Polly.Timeout;

// Internal packages
global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.Application.Abstractions.Time;
global using Modules.Common.Domain.Primitives;
global using Modules.Common.Infrastructure.Persistence;
global using Modules.Common.Infrastructure.Persistence.Interceptors;

global using Modules.Documents.PublicApi.Abstractions;
global using Modules.Documents.PublicApi.Contracts;

global using Modules.Organization.PublicApi.Abstractions;
global using Modules.Organization.PublicApi.Contracts;

global using Modules.Practitioner.PublicApi.Abstractions;
global using Modules.Practitioner.PublicApi.Contracts;

global using Modules.SalesforceIntegration.Domain;
global using Modules.SalesforceIntegration.Domain.Entities;
global using Modules.SalesforceIntegration.Domain.Enums;
global using Modules.SalesforceIntegration.Features;
global using Modules.SalesforceIntegration.Features.Abstractions;
global using Modules.SalesforceIntegration.Infrastructure.Abstractions;
global using Modules.SalesforceIntegration.Infrastructure.Configuration;
global using Modules.SalesforceIntegration.Infrastructure.Http;
global using Modules.SalesforceIntegration.Infrastructure.Persistence;
global using Modules.SalesforceIntegration.Infrastructure.Security;
global using Modules.SalesforceIntegration.Infrastructure.Serialization;
global using Modules.SalesforceIntegration.Infrastructure.Services;
global using Modules.SalesforceIntegration.PublicApi.Abstractions;
global using Modules.SalesforceIntegration.PublicApi.Contracts;

global using Modules.Submissions.PublicApi.Abstractions;
global using Modules.Submissions.PublicApi.Contracts;