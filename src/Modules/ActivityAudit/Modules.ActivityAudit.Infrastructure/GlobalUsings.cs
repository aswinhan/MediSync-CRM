// System packages
global using System;
global using System.Collections.Generic;
global using System.Data;
global using System.Globalization;
global using System.Text;
global using System.Text.Json;

// Microsoft packages
global using Microsoft.Data.SqlClient;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.ChangeTracking;
global using Microsoft.EntityFrameworkCore.Design;
global using Microsoft.EntityFrameworkCore.Infrastructure;
global using Microsoft.EntityFrameworkCore.Migrations;
global using Microsoft.Extensions.Caching.Distributed;
global using Microsoft.Extensions.Caching.Memory;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.DependencyInjection.Extensions;
global using Microsoft.Extensions.Hosting;

// 3rd-party packages

// Internal packages
global using Modules.ActivityAudit.Domain.Entities;
global using Modules.ActivityAudit.Domain.Enums;
global using Modules.ActivityAudit.Domain.Services;
global using Modules.ActivityAudit.Domain.ValueObjects;

global using Modules.ActivityAudit.Features;
global using Modules.ActivityAudit.Features.Abstractions;

global using Modules.ActivityAudit.Infrastructure.Abstractions;
global using Modules.ActivityAudit.Infrastructure.Diffing;
global using Modules.ActivityAudit.Infrastructure.Persistence;
global using Modules.ActivityAudit.Infrastructure.Services;

global using Modules.ActivityAudit.PublicApi.Abstractions;
global using Modules.ActivityAudit.PublicApi.Contracts;

global using Modules.Common.Application.Abstractions.Time;
global using Modules.Common.Domain.Primitives;
global using Modules.Common.Infrastructure.Persistence;
global using Modules.Common.Infrastructure.Persistence.Interceptors;