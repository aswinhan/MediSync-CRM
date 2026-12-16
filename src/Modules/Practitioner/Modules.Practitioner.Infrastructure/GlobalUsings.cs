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

global using Modules.Practitioner.Domain.Entities;
global using Modules.Practitioner.Domain.Enums;
global using Modules.Practitioner.Domain.ValueObjects;
global using Modules.Practitioner.Features;
global using Modules.Practitioner.Features.Abstractions;
global using Modules.Practitioner.Infrastructure.Abstractions;
global using Modules.Practitioner.Infrastructure.Persistence;
global using Modules.Practitioner.Infrastructure.Security;
global using Modules.Practitioner.Infrastructure.Services;
global using Modules.Practitioner.PublicApi.Abstractions;
global using Modules.Practitioner.PublicApi.Contracts;