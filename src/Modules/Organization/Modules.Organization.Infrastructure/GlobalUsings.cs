// System packages
global using System;
global using System.Security.Cryptography;
global using System.Text;
global using System.Text.Json;

// Microsoft packages
global using Microsoft.AspNetCore.DataProtection;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.ChangeTracking;
global using Microsoft.EntityFrameworkCore.Design;
global using Microsoft.EntityFrameworkCore.Infrastructure;
global using Microsoft.EntityFrameworkCore.Migrations;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.DependencyInjection.Extensions;

// 3rd-party packages
global using FluentValidation;

// Internal packages
global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.Application.Abstractions.Time;
global using Modules.Common.Domain.Primitives;
global using Modules.Common.Infrastructure.Persistence;
global using Modules.Common.Infrastructure.Persistence.Interceptors;

global using Modules.Documents.PublicApi.Abstractions;
global using Modules.Documents.PublicApi.Contracts;

global using Modules.Organization.Domain.Entities;
global using Modules.Organization.Domain.Enums;
global using Modules.Organization.Domain.ValueObjects;
global using Modules.Organization.Features;
global using Modules.Organization.Features.Abstractions;
global using Modules.Organization.Infrastructure.Abstractions;
global using Modules.Organization.Infrastructure.Persistence;
global using Modules.Organization.Infrastructure.Security;
global using Modules.Organization.Infrastructure.Services;
global using Modules.Organization.PublicApi.Abstractions;
global using Modules.Organization.PublicApi.Contracts;