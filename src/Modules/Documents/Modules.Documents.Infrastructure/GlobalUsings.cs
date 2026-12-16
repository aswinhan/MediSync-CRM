// System packages
global using System;
global using System.Collections.Concurrent;
global using System.Globalization;
global using System.Security.Cryptography;

// Microsoft packages
global using Microsoft.AspNetCore.DataProtection;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.Design;
global using Microsoft.EntityFrameworkCore.Infrastructure;
global using Microsoft.EntityFrameworkCore.Migrations;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.DependencyInjection.Extensions;
global using Microsoft.Extensions.Hosting;

// 3rd-party packages
global using Azure;
global using Azure.Storage.Blobs;

// Internal packages
global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.Application.Abstractions.Time;
global using Modules.Common.Domain.Primitives;
global using Modules.Common.Infrastructure.Persistence;
global using Modules.Common.Infrastructure.Persistence.Interceptors;

global using Modules.Documents.Domain.Entities;
global using Modules.Documents.Domain.Enums;
global using Modules.Documents.Domain.Services;
global using Modules.Documents.Features;
global using Modules.Documents.Features.Abstractions;
global using Modules.Documents.Infrastructure.Abstractions;
global using Modules.Documents.Infrastructure.Persistence;
global using Modules.Documents.Infrastructure.Services;
global using Modules.Documents.Infrastructure.Storage;
global using Modules.Documents.PublicApi.Abstractions;
global using Modules.Documents.PublicApi.Contracts;

global using Modules.Organization.PublicApi.Abstractions;

global using Modules.Practitioner.PublicApi.Abstractions;