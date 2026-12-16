// System packages
global using System;
global using System.Security.Claims;
global using System.Security.Cryptography;
global using System.Text.Json;

// Microsoft packages
global using Microsoft.AspNetCore.Antiforgery;
global using Microsoft.AspNetCore.Authentication;
global using Microsoft.AspNetCore.Authentication.Cookies;
global using Microsoft.AspNetCore.Builder;
global using Microsoft.AspNetCore.Authorization;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.Identity;
global using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.Design;
global using Microsoft.EntityFrameworkCore.Infrastructure;
global using Microsoft.EntityFrameworkCore.Metadata.Builders;
global using Microsoft.EntityFrameworkCore.Migrations;
global using Microsoft.Extensions.Caching.Distributed;
global using Microsoft.Extensions.Caching.Memory;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.DependencyInjection.Extensions;
global using Microsoft.Extensions.Options;

// 3rd-party packages
global using MediatR;

// Internal packages
global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.Application.Abstractions.Time;
global using Modules.Common.Domain.Primitives;
global using Modules.Common.Infrastructure.Persistence;
global using Modules.Common.Infrastructure.Persistence.Interceptors;

global using Modules.IdentityAccess.Domain.Constants;
global using Modules.IdentityAccess.Domain.Entities;
global using Modules.IdentityAccess.Features;
global using Modules.IdentityAccess.Features.Abstractions;
global using Modules.IdentityAccess.Infrastructure.Abstractions;
global using Modules.IdentityAccess.Infrastructure.Authorization;
global using Modules.IdentityAccess.Infrastructure.Persistence;
global using Modules.IdentityAccess.Infrastructure.Security;
global using Modules.IdentityAccess.Infrastructure.Seeding;
global using Modules.IdentityAccess.Infrastructure.Services;
global using Modules.IdentityAccess.PublicApi.Abstractions;
global using Modules.IdentityAccess.PublicApi.Contracts;
global using Modules.IdentityAccess.PublicApi.Events;