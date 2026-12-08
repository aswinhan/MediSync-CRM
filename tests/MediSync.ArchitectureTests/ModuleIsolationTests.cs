using System.Reflection;
using FluentAssertions;
using Modules.ActivityAudit.Domain;
using Modules.ActivityAudit.Features;
using Modules.ActivityAudit.Infrastructure.Persistence;
using Modules.ActivityAudit.PublicApi.Abstractions;
using Modules.Documents.Domain;
using Modules.Documents.Features;
using Modules.Documents.Infrastructure.Persistence;
using Modules.Documents.PublicApi.Abstractions;
using Modules.IdentityAccess.Domain;
using Modules.IdentityAccess.Features;
using Modules.IdentityAccess.Infrastructure.Persistence;
using Modules.IdentityAccess.PublicApi.Abstractions;
using Modules.Organization.Domain;
using Modules.Organization.Features;
using Modules.Organization.Infrastructure.Persistence;
using Modules.Organization.PublicApi.Abstractions;
using Modules.Practitioner.Domain;
using Modules.Practitioner.Features;
using Modules.Practitioner.Infrastructure.Persistence;
using Modules.Practitioner.PublicApi.Abstractions;
using Modules.SalesforceIntegration.Domain;
using Modules.SalesforceIntegration.Features;
using Modules.SalesforceIntegration.Infrastructure.Persistence;
using Modules.SalesforceIntegration.PublicApi.Abstractions;
using Modules.Submissions.Domain;
using Modules.Submissions.Features;
using Modules.Submissions.Infrastructure.Persistence;
using Modules.Submissions.PublicApi.Abstractions;
using NetArchTest.Rules;
using Xunit;

namespace MediSync.ArchitectureTests;

public sealed class ModuleIsolationTests
{
    private static readonly ModuleAssemblyDescriptor[] Modules =
    [
        new(
            "IdentityAccess",
            IdentityAccessDomainAssembly.Reference,
            typeof(IIdentityAccessModuleApi).Assembly,
            IdentityAccessFeaturesAssembly.Reference,
            typeof(IdentityAccessDbContext).Assembly),
        new(
            "Practitioner",
            PractitionerDomainAssembly.Reference,
            typeof(IPractitionerModuleApi).Assembly,
            PractitionerFeaturesAssembly.Reference,
            typeof(PractitionerDbContext).Assembly),
        new(
            "Organization",
            OrganizationDomainAssembly.Reference,
            typeof(IOrganizationModuleApi).Assembly,
            OrganizationFeaturesAssembly.Reference,
            typeof(OrganizationDbContext).Assembly),
        new(
            "Documents",
            DocumentsDomainAssembly.Reference,
            typeof(IDocumentsModuleApi).Assembly,
            DocumentsFeaturesAssembly.Reference,
            typeof(DocumentsDbContext).Assembly),
        new(
            "Submissions",
            SubmissionsDomainAssembly.Reference,
            typeof(ISubmissionsModuleApi).Assembly,
            SubmissionsFeaturesAssembly.Reference,
            typeof(SubmissionsDbContext).Assembly),
        new(
            "SalesforceIntegration",
            SalesforceIntegrationDomainAssembly.Reference,
            typeof(ISalesforceIntegrationModuleApi).Assembly,
            SalesforceIntegrationFeaturesAssembly.Reference,
            typeof(SalesforceIntegrationDbContext).Assembly),
        new(
            "ActivityAudit",
            ActivityAuditDomainAssembly.Reference,
            typeof(IActivityAuditModuleApi).Assembly,
            ActivityAuditFeaturesAssembly.Reference,
            typeof(ActivityAuditDbContext).Assembly),
    ];

    [Fact]
    public void Modules_Should_Not_Depend_On_Other_Modules_Internal_Layers()
    {
        foreach (var sourceModule in Modules)
        {
            var forbiddenNamespaces = Modules
                .Where(otherModule => otherModule.Name != sourceModule.Name)
                .SelectMany(otherModule => new[]
                {
                    $"Modules.{otherModule.Name}.Domain",
                    $"Modules.{otherModule.Name}.Features",
                    $"Modules.{otherModule.Name}.Infrastructure",
                })
                .ToArray();

            Assembly[] sourceAssemblies =
            [
                sourceModule.DomainAssembly,
                sourceModule.PublicApiAssembly,
                sourceModule.FeaturesAssembly,
                sourceModule.InfrastructureAssembly,
            ];

            var architectureResult = Types.InAssemblies(sourceAssemblies)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenNamespaces)
                .GetResult();

            architectureResult.IsSuccessful.Should().BeTrue(
                $"module {sourceModule.Name} must only reference other modules through *.PublicApi contracts");
        }
    }

    [Fact]
    public void Domain_Assemblies_Should_Not_Depend_On_Outer_Layers()
    {
        var domainAssemblies = Modules.Select(moduleDescriptor => moduleDescriptor.DomainAssembly).ToArray();

        var architectureResult = Types.InAssemblies(domainAssemblies)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore.Http",
                "Microsoft.AspNetCore.Mvc",
                "Microsoft.AspNetCore.Routing",
                "Microsoft.AspNetCore.Builder",
                "Microsoft.AspNetCore.Hosting",
                "Modules.Common.API",
                "Modules.Common.Infrastructure")
            .GetResult();

        architectureResult.IsSuccessful.Should().BeTrue(
            "domain assemblies must remain persistence-agnostic and transport-agnostic");
    }

    [Fact]
    public void PublicApi_Types_Should_Not_Expose_Raw_Object_Properties_Or_Signatures()
    {
        var publicApiAssemblies = Modules.Select(moduleDescriptor => moduleDescriptor.PublicApiAssembly).ToArray();

        var violations = new List<string>();

        foreach (var publicApiAssembly in publicApiAssemblies)
        {
            foreach (var exportedType in publicApiAssembly.GetExportedTypes())
            {
                var propertyViolations = exportedType
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(propertyInfo => ContainsRawObjectType(propertyInfo.PropertyType))
                    .Select(propertyInfo => $"{exportedType.FullName}.{propertyInfo.Name} (Property)");

                violations.AddRange(propertyViolations);

                var fieldViolations = exportedType
                    .GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(fieldInfo => ContainsRawObjectType(fieldInfo.FieldType))
                    .Select(fieldInfo => $"{exportedType.FullName}.{fieldInfo.Name} (Field)");

                violations.AddRange(fieldViolations);

                var methodViolations = exportedType
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(methodInfo =>
                        !methodInfo.IsSpecialName &&
                        methodInfo.GetBaseDefinition().DeclaringType != typeof(object))
                    .Where(methodInfo =>
                        ContainsRawObjectType(methodInfo.ReturnType) ||
                        methodInfo.GetParameters().Any(parameterInfo => ContainsRawObjectType(parameterInfo.ParameterType)))
                    .Select(methodInfo => $"{exportedType.FullName}.{methodInfo.Name} (Method)");

                violations.AddRange(methodViolations);

                var constructorViolations = exportedType
                    .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                    .Where(constructorInfo =>
                        constructorInfo.GetParameters().Any(parameterInfo => ContainsRawObjectType(parameterInfo.ParameterType)))
                    .Select(constructorInfo => $"{exportedType.FullName}.ctor({constructorInfo.GetParameters().Length}) (Constructor)");

                violations.AddRange(constructorViolations);
            }
        }

        violations.Should().BeEmpty(
            "all *.PublicApi contracts and DTOs must use strongly-typed schemas instead of raw object types");
    }

    private static bool ContainsRawObjectType(Type candidateType)
    {
        if (candidateType == typeof(object))
        {
            return true;
        }

        if (candidateType.IsArray && candidateType.GetElementType() is { } elementType)
        {
            return ContainsRawObjectType(elementType);
        }

        if (candidateType.IsGenericType)
        {
            return candidateType.GetGenericArguments().Any(ContainsRawObjectType);
        }

        return false;
    }

    private sealed record ModuleAssemblyDescriptor(
        string Name,
        Assembly DomainAssembly,
        Assembly PublicApiAssembly,
        Assembly FeaturesAssembly,
        Assembly InfrastructureAssembly);
}
