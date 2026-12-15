using MediSync.Host.Extensions;
using MediSync.Host.OpenApi;
using Modules.ActivityAudit.Features;
using Modules.ActivityAudit.Infrastructure;
using Modules.Common.API.Exceptions;
using Modules.Common.API.Extensions;
using Modules.Common.API.Middleware;
using Modules.Common.API.Serialization;
using Modules.Common.Application.DependencyInjection;
using Modules.Common.Infrastructure.DependencyInjection;
using Modules.Documents.Features;
using Modules.Documents.Infrastructure;
using Modules.IdentityAccess.Features;
using Modules.IdentityAccess.Infrastructure;
using Modules.Organization.Features;
using Modules.Organization.Infrastructure;
using Modules.Practitioner.Features;
using Modules.Practitioner.Infrastructure;
using Modules.SalesforceIntegration.Features;
using Modules.SalesforceIntegration.Infrastructure;
using Modules.Submissions.Features;
using Modules.Submissions.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("medisync-redis")))
{
    builder.AddRedisDistributedCache("medisync-redis");
}

if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("credentialing-documents")))
{
    builder.AddAzureBlobContainerClient("credentialing-documents");
}

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
    options.SerializerOptions.Converters.Add(new UtcDateTimeOffsetJsonConverter());
});

builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
{
    options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
    options.JsonSerializerOptions.Converters.Add(new UtcDateTimeOffsetJsonConverter());
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "MediSync — Enterprise Provider Credentialing & PSV CRM API",
        Version = "v1",
        Description = "MediSync — Enterprise Provider Credentialing & PSV CRM platform API for MDHHS CVO/PSV operations and Salesforce v59.0 sync.",
    });
    options.OperationFilter<CsrfHeaderOperationFilter>();
});

builder.Services.AddCommonApplication();
builder.Services.AddCommonInfrastructure();

builder.Services.AddIdentityAccessModule(builder.Configuration);
builder.Services.AddPractitionerModule(builder.Configuration);
builder.Services.AddOrganizationModule(builder.Configuration);
builder.Services.AddDocumentsModule(builder.Configuration);
builder.Services.AddSubmissionsModule(builder.Configuration);
builder.Services.AddSalesforceIntegrationModule(builder.Configuration);
builder.Services.AddActivityAuditModule(builder.Configuration);

Assembly[] featureAssemblies =
[
    IdentityAccessFeaturesAssembly.Reference,
    PractitionerFeaturesAssembly.Reference,
    OrganizationFeaturesAssembly.Reference,
    DocumentsFeaturesAssembly.Reference,
    SubmissionsFeaturesAssembly.Reference,
    SalesforceIntegrationFeaturesAssembly.Reference,
    ActivityAuditFeaturesAssembly.Reference,
];

Assembly[] mediatRAssemblies =
[
    ..featureAssemblies,
    typeof(IdentityAccessModuleExtensions).Assembly,
];

builder.Services.AddMediatR(configuration =>
{
    configuration.RegisterServicesFromAssemblies(mediatRAssemblies);
});

builder.Services.AddApiEndpointsFromAssemblies(featureAssemblies);

var application = builder.Build();

application.UseMiddleware<OpenApi303RewriteMiddleware>();
application.UseExceptionHandler();
application.UseHttpsRedirection();

application.UseAuthentication();
application.UseAuthorization();
application.UseMiddleware<ApiCsrfValidationMiddleware>();

if (application.Environment.IsDevelopment())
{
    application.MapOpenApi();
    application.UseSwagger();
    application.UseSwaggerUI();
}

await application.InitializeDatabasesAsync();

var apiRouteGroup = application.MapGroup("/api/v1");
application.MapRegisteredApiEndpoints(apiRouteGroup);

application.MapDefaultEndpoints();

application.Run();

public partial class Program
{
}
