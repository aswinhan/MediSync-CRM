using Modules.SalesforceIntegration.Domain;
using Modules.SalesforceIntegration.Infrastructure.Configuration;
using Modules.SalesforceIntegration.Infrastructure.Http;
using Modules.SalesforceIntegration.Infrastructure.Serialization;
using Modules.SalesforceIntegration.Infrastructure.Services;
using Modules.SalesforceIntegration.PublicApi.Contracts;

namespace MediSync.UnitTests;

[TestClass]
public sealed class SalesforceCompositeEngineTests
{
    [TestMethod]
    public void BuildOrderedSubrequests_Should_Populate_FirstPublishLocationId_And_Omit_ContentDocumentId_For_CredFiles_And_PsvFiles()
    {
        var cvoAttachments = new[]
        {
            CreateAttachment("Certificate of Liability", "a20cs00000MftThAAJ_Certificate_of_Liability.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.CertificateOfLiability),
            CreateAttachment("Current Malpractice Insurance Coverage", "a20cs00000MftThAAJ_Malpractice_Insurance.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.CurrentMalpracticeInsuranceCoverage),
            CreateAttachment("Five year work history", "a20cs00000MftThAAJ_Five_Year_Work_History.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.FiveYearWorkHistory),
            CreateAttachment("LARA License", "a20cs00000MftThAAJ_License_Social_Worker.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.LaraLicense, "license_Social_Worker"),
            CreateAttachment("Certification", "a20cs00000MftThAAJ_Board_Certification.pdf", DocumentCategoryCode.CvoApplication, UcDocumentTypeCode.Certification, "certification_0"),
        };

        var psvAttachments = new[]
        {
            CreateAttachment(
                "Ichat Background Check",
                "a20cs00000MftThAAJ_PSV_1.pdf",
                DocumentCategoryCode.PsvVerification,
                UcDocumentTypeCode.IchatBackgroundCheck,
                "psv-ichat"),
            CreateAttachment(
                "LARA License",
                "a20cs00000MftThAAJ_PSV_2.pdf",
                DocumentCategoryCode.PsvVerification,
                UcDocumentTypeCode.LaraLicense,
                "psv-laraLicense"),
        }
        .Concat(Enumerable.Range(3, 7)
            .Select(index => CreateAttachment(
                "Workforce Background Check",
                $"a20cs00000MftThAAJ_PSV_{index}.pdf",
                DocumentCategoryCode.PsvVerification,
                UcDocumentTypeCode.WorkforceBackgroundCheck)))
        .ToArray();

        var allAttachments = cvoAttachments.Concat(psvAttachments).ToArray();
        var resolvedTypes = allAttachments.ToDictionary(
            doc => doc.DocumentId,
            doc => SalesforceCompositeEngine.ResolveSalesforceDocumentType(doc, null));

        var profilePayload = new SalesforceCredentialingProfileSObject
        {
            Attributes = new SalesforceSObjectTypeDescriptor { Type = "Credentialing_Profile__c" },
            TaxId = 384922043,
            PractitionerNpi = "1124391891",
        };
        profilePayload.AdditionalFields["First_Name__c"] = JsonSerializer.SerializeToElement("Ebony");
        profilePayload.AdditionalFields["Complete_ChangeLog__c"] = JsonSerializer.SerializeToElement("INITIAL: Ready");

        var childOps = new List<(string ReferenceId, string ObjectApiName, SalesforceSObjectPayload Payload)>
        {
            ("PLC1", "Practitioner_Licenses_Certifications__c", new SalesforceLicenseCertificationSObject
            {
                CredentialingProfileFk = "@{thisCredentialingProfile.Id}",
                LicenseCertificationType = "License",
                FileUploaded = true,
            }),
        };

        var planWithNewPsv = new SalesforceExecutionPlan(
            SalesforceSyncEntityType.Practitioner,
            Guid.NewGuid(),
            "Ebony Reynolds",
            SalesforceEnvironmentCode.Production,
            "a20cs00000MftThAAJ",
            ExistingPsvId: null,
            ExistingProfileContentDocumentIdsByType: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["License"] = "069LEGACYDOC004",
            },
            ExistingPsvContentDocumentIdsByType: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            SalesforceDispatchTierCode.StandardComposite,
            profilePayload,
            childOps,
            new SalesforcePrimarySourceVerificationSObject
            {
                CredentialingProfileFk = "@{thisCredentialingProfile.Id}",
                Cvo = true,
                PsvStatus = "Complete",
            },
            allAttachments,
            TotalSubrequests: 19,
            TotalRawPdfBytes: 14 * 256,
            EstimatedCollectionsBatches: 0,
            WillUseMultipartPdfUpload: false,
            IsPostPublishAmendment: false,
            GeneratedChangeLogSummary: "INITIAL: Ready",
            Warnings: [],
            ValidationErrors: [],
            ResolvedUcDocumentTypes: resolvedTypes);

        var subrequests = SalesforceCompositeEngine.BuildOrderedSubrequests(planWithNewPsv, includeAttachments: true);

        subrequests.Select(s => s.ReferenceId).Should().Equal(
            "thisCredentialingProfile",
            "updateCredentialingProfile",
            "PLC1",
            "credFile1", "credFile2", "credFile3", "credFile4", "credFile5",
            "newPSVRecord",
            "updatePSVRecord",
            "psvFile1", "psvFile2", "psvFile3", "psvFile4", "psvFile5", "psvFile6", "psvFile7", "psvFile8", "psvFile9");

        var credFile4 = subrequests.Single(s => s.ReferenceId == "credFile4")
            .Body.Should().BeOfType<SalesforceContentVersionSObject>().Subject;
        credFile4.ContentDocumentId.Should().BeNull();
        credFile4.FirstPublishLocationId.Should().Be("@{thisCredentialingProfile.Id}");
        credFile4.LinkedEntityId.Should().Be("@{thisCredentialingProfile.Id}");
        credFile4.AssociatedProvider.Should().Be("@{thisCredentialingProfile.Provider_Name__c}");
        credFile4.UcDocumentType.Should().Be("License");
        credFile4.Title.Should().Be("a20cs00000MftThAAJ_License_Social_Worker.pdf");
        credFile4.PathOnClient.Should().Be("a20cs00000MftThAAJ_License_Social_Worker.pdf");

        var credFile5 = subrequests.Single(s => s.ReferenceId == "credFile5")
            .Body.Should().BeOfType<SalesforceContentVersionSObject>().Subject;
        credFile5.UcDocumentType.Should().Be("Certification");

        var psvFile1 = subrequests.Single(s => s.ReferenceId == "psvFile1")
            .Body.Should().BeOfType<SalesforceContentVersionSObject>().Subject;
        psvFile1.UcDocumentType.Should().Be("Criminal Background Check");

        var psvFile2 = subrequests.Single(s => s.ReferenceId == "psvFile2")
            .Body.Should().BeOfType<SalesforceContentVersionSObject>().Subject;
        psvFile2.UcDocumentType.Should().Be("LARA License Verification");

        foreach (var psvIndex in Enumerable.Range(1, 9))
        {
            var psvFile = subrequests.Single(s => s.ReferenceId == $"psvFile{psvIndex}")
                .Body.Should().BeOfType<SalesforceContentVersionSObject>().Subject;
            psvFile.ContentDocumentId.Should().BeNull();
            psvFile.FirstPublishLocationId.Should().Be("@{newPSVRecord.id}");
            psvFile.LinkedEntityId.Should().Be("@{newPSVRecord.id}");
            psvFile.AssociatedProvider.Should().Be("@{thisCredentialingProfile.Provider_Name__c}");
        }

        // Verify preview JSON omits collateSubrequests when false and serializes Complete_ChangeLog__c last
        var previewJson = SalesforceCompositeEngine.BuildPreviewJson(planWithNewPsv);
        using var parsedPreview = JsonDocument.Parse(previewJson);
        parsedPreview.RootElement.TryGetProperty("collateSubrequests", out _).Should().BeFalse();

        var previewCred4Body = parsedPreview.RootElement.GetProperty("compositeRequest")
            .EnumerateArray()
            .Single(req => req.GetProperty("referenceId").GetString() == "credFile4")
            .GetProperty("body");
        previewCred4Body.TryGetProperty("ContentDocumentId", out _).Should().BeFalse();
        previewCred4Body.GetProperty("FirstPublishLocationId").GetString().Should().Be("@{thisCredentialingProfile.Id}");

        var patchProps = parsedPreview.RootElement.GetProperty("compositeRequest")[1]
            .GetProperty("body")
            .EnumerateObject()
            .Select(p => p.Name)
            .ToList();
        patchProps[^1].Should().Be("Complete_ChangeLog__c");

        // Verify existing PSV ID also sets FirstPublishLocationId for psvFile1..psvFile9
        var planWithExistingPsv = planWithNewPsv with
        {
            ExistingPsvId = "a26cs000005uvQXAAY",
            ExistingPsvContentDocumentIdsByType = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Ichat Background Check"] = "069LEGACYPSV001",
            },
        };
        var existingPsvSubrequests = SalesforceCompositeEngine.BuildOrderedSubrequests(planWithExistingPsv, includeAttachments: true);
        existingPsvSubrequests.Should().NotContain(s => s.ReferenceId == "newPSVRecord");

        var existingPsvFile9 = existingPsvSubrequests.Single(s => s.ReferenceId == "psvFile9")
            .Body.Should().BeOfType<SalesforceContentVersionSObject>().Subject;
        existingPsvFile9.ContentDocumentId.Should().BeNull();
        existingPsvFile9.FirstPublishLocationId.Should().Be("a26cs000005uvQXAAY");
        existingPsvFile9.LinkedEntityId.Should().Be("a26cs000005uvQXAAY");
    }

    [TestMethod]
    public void ParseCompositeResponse_Should_Preserve_CredFile4_Apex_QueryException_Details_And_Location()
    {
        const string compositeJson = """
            {
              "compositeResponse": [
                {
                  "body": [{ "errorCode": "PROCESSING_HALTED", "message": "The transaction was rolled back since another operation in the same transaction failed." }],
                  "httpHeaders": {},
                  "httpStatusCode": 400,
                  "referenceId": "credFile1"
                },
                {
                  "body": [
                    {
                      "message": "ContentVersionTrigger: execution of BeforeInsert\n\ncaused by: System.QueryException: Implementation restriction: ContentDocumentLink requires a filter by a single Id on ContentDocumentId or LinkedEntityId using the equals operator or multiple Id's using the IN operator.\n\nClass.ContentVersionTriggerHandler.replaceCV: line 34, column 1\nTrigger.ContentVersionTrigger: line 2, column 1",
                      "errorCode": "CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY",
                      "fields": []
                    }
                  ],
                  "httpHeaders": {},
                  "httpStatusCode": 400,
                  "referenceId": "credFile4"
                }
              ]
            }
            """;

        var outcome = SalesforceCompositeEngine.ParseCompositeResponse(
            new SalesforceRawHttpResult(400, compositeJson, false),
            "a20cs00000MftThAAJ");

        outcome.OverallSuccess.Should().BeFalse();
        outcome.AllOrNoneRolledBack.Should().BeTrue();
        outcome.FailedSubrequestReferenceId.Should().Be("credFile4");
        outcome.ErrorCode.Should().Be("CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY");
        outcome.ErrorMessage.Should().Contain("credFile4");
        outcome.ErrorMessage.Should().Contain("CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY");
        outcome.ErrorMessage.Should().Contain("System.QueryException");
        outcome.ErrorMessage.Should().Contain("Class.ContentVersionTriggerHandler.replaceCV: line 34, column 1");

        var apexLocation = SalesforceCompositeEngine.ExtractApexLocation(outcome.ErrorMessage);
        apexLocation.Should().Be("Class.ContentVersionTriggerHandler.replaceCV: line 34, column 1 <- Trigger.ContentVersionTrigger: line 2, column 1");
    }

    [TestMethod]
    public void ParseCompositeResponse_Should_Extract_TopLevel_Error_Array_Details()
    {
        const string topLevelErrorJson = """
            [
              {
                "message": "Unexpected property 'collateSubrequests'",
                "errorCode": "JSON_PARSER_ERROR"
              }
            ]
            """;

        var outcome = SalesforceCompositeEngine.ParseCompositeResponse(
            new SalesforceRawHttpResult(400, topLevelErrorJson, false),
            "a20cs00000MftThAAJ");

        outcome.OverallSuccess.Should().BeFalse();
        outcome.ErrorCode.Should().Be("JSON_PARSER_ERROR");
        outcome.ErrorMessage.Should().Contain("JSON_PARSER_ERROR");
        outcome.ErrorMessage.Should().Contain("collateSubrequests");
    }

    [TestMethod]
    public void ResolveSalesforceDocumentType_Should_Cover_All_Psv_And_Profile_Types_And_Honor_Overrides()
    {
        var defaultOptions = new SalesforceOptions();
        foreach (var enumCode in Enum.GetValues<UcDocumentTypeCode>())
        {
            defaultOptions.DocumentTypeMappings.ContainsKey(enumCode.ToString())
                .Should().BeTrue($"DocumentTypeMappings should include default mapping for '{enumCode}'.");
        }

        var psvIchatAttachment = CreateAttachment(
            "Ichat Background Check",
            "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
            DocumentCategoryCode.PsvVerification,
            UcDocumentTypeCode.IchatBackgroundCheck);

        SalesforceCompositeEngine.ResolveSalesforceDocumentType(psvIchatAttachment, defaultOptions)
            .Should().Be("Criminal Background Check");

        var psvLaraAttachment = CreateAttachment(
            "LARA License",
            "a20cs00000MftThAAJ_PSV_LARA.pdf",
            DocumentCategoryCode.PsvVerification,
            UcDocumentTypeCode.LaraLicense,
            "psv-laraLicense");
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(psvLaraAttachment, null)
            .Should().Be("LARA License Verification");
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(psvLaraAttachment, defaultOptions)
            .Should().Be("LARA License Verification");

        var cvoLaraAttachment = CreateAttachment(
            "LARA License",
            "a20cs00000MftThAAJ_License_Social_Worker.pdf",
            DocumentCategoryCode.CvoApplication,
            UcDocumentTypeCode.LaraLicense,
            "license-0");
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(cvoLaraAttachment, defaultOptions)
            .Should().Be("License");

        var cvoNursingAttachment = CreateAttachment(
            "Nursing Certification",
            "a20cs00000MftThAAJ_Nursing_Certification_RN.pdf",
            DocumentCategoryCode.CvoApplication,
            UcDocumentTypeCode.NursingCertification);
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(cvoNursingAttachment, defaultOptions)
            .Should().Be("Nursing");

        // Simulates appsettings.json having all defaults + dotnet user-secrets overriding only the enum key (even case-only change)
        var enumOverrideOptions = new SalesforceOptions();
        enumOverrideOptions.DocumentTypeMappings["IchatBackgroundCheck"] = "ICHAT Background Check";
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(psvIchatAttachment, enumOverrideOptions)
            .Should().Be("ICHAT Background Check");

        // Simulates overriding via API name key when UcDocumentType enum is omitted
        var apiNameOnlyAttachment = new HydratedBase64DocumentDto(
            Guid.NewGuid(),
            "Ichat Background Check",
            "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
            "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
            Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nTEST\n%%EOF")),
            256,
            DocumentCategoryCode.PsvVerification,
            UcDocumentType: null);
        var apiOverrideOptions = new SalesforceOptions();
        apiOverrideOptions.DocumentTypeMappings["Ichat Background Check"] = "Background Check - ICHAT";
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(apiNameOnlyAttachment, apiOverrideOptions)
            .Should().Be("Background Check - ICHAT");

        // Category-qualified override takes precedence over global override
        var categoryOverrideOptions = new SalesforceOptions();
        categoryOverrideOptions.DocumentTypeMappings["IchatBackgroundCheck"] = "Global ICHAT";
        categoryOverrideOptions.DocumentTypeMappings["PsvVerification:Ichat Background Check"] = "PSV ICHAT";
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(psvIchatAttachment, categoryOverrideOptions)
            .Should().Be("PSV ICHAT");

        // PSV sub-slot ChildItemKey override (e.g. Degree Verification) takes precedence
        var degreeAttachment = CreateAttachment(
            "Official Transcript from Accredited School",
            "a20cs00000MftThAAJ_Degree_Verification.pdf",
            DocumentCategoryCode.PsvVerification,
            UcDocumentTypeCode.OfficialTranscriptFromAccreditedSchool,
            "psv-degreeVerification");
        var childSlotOverrideOptions = new SalesforceOptions();
        childSlotOverrideOptions.DocumentTypeMappings["PsvVerification:psv-degreeVerification"] = "Degree Verification";
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(degreeAttachment, childSlotOverrideOptions)
            .Should().Be("Degree Verification");
    }

    [TestMethod]
    public void ResolveSalesforceDocumentType_Should_Validate_Against_Active_Org_Picklist_And_Fallback_Safely()
    {
        var activeOrgPicklist = new[]
        {
            "Criminal Background Check",
            "LARA License Verification",
            "License",
            "Certification",
            "Nursing",
            "Workforce Background Check",
        };

        var psvIchatAttachment = CreateAttachment(
            "Ichat Background Check",
            "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
            DocumentCategoryCode.PsvVerification,
            UcDocumentTypeCode.IchatBackgroundCheck);

        // Stale override not in org picklist falls back to exact default ("Criminal Background Check")
        var staleOverrideOptions = new SalesforceOptions();
        staleOverrideOptions.DocumentTypeMappings["IchatBackgroundCheck"] = "Ichat Background Check";
        var resolved = SalesforceCompositeEngine.ResolveSalesforceDocumentType(
            psvIchatAttachment,
            staleOverrideOptions,
            activeOrgPicklist,
            out var fallbackWarning);
        resolved.Should().Be("Criminal Background Check");
        fallbackWarning.Should().Contain("falling back to 'Criminal Background Check'");

        // Case-insensitive match normalizes to exact org casing
        var lowercaseOverrideOptions = new SalesforceOptions();
        lowercaseOverrideOptions.DocumentTypeMappings["WorkforceBackgroundCheck"] = "workforce background check";
        var workforceAttachment = CreateAttachment(
            "Workforce Background Check",
            "a20cs00000MftThAAJ_Workforce.pdf",
            DocumentCategoryCode.PsvVerification,
            UcDocumentTypeCode.WorkforceBackgroundCheck);
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(
            workforceAttachment,
            lowercaseOverrideOptions,
            activeOrgPicklist,
            out var caseWarning)
            .Should().Be("Workforce Background Check");
        caseWarning.Should().BeNull();

        // If "LARA License Verification" is absent from org picklist, PSV LARA falls back to "License"
        var psvLaraAttachment = CreateAttachment(
            "LARA License",
            "a20cs00000MftThAAJ_PSV_LARA.pdf",
            DocumentCategoryCode.PsvVerification,
            UcDocumentTypeCode.LaraLicense,
            "psv-laraLicense");
        var restrictedPicklistWithoutLaraVerification = new[] { "License", "Certification" };
        SalesforceCompositeEngine.ResolveSalesforceDocumentType(
            psvLaraAttachment,
            new SalesforceOptions(),
            restrictedPicklistWithoutLaraVerification,
            out var laraFallbackWarning)
            .Should().Be("License");
        laraFallbackWarning.Should().Contain("falling back to 'License'");
    }

    [TestMethod]
    public void ParseCompositeResponse_Should_Preserve_PsvFile1_RestrictedPicklist_Details()
    {
        const string compositeJson = """
            {
              "compositeResponse": [
                {
                  "body": [{ "errorCode": "PROCESSING_HALTED", "message": "The transaction was rolled back since another operation in the same transaction failed." }],
                  "httpHeaders": {},
                  "httpStatusCode": 400,
                  "referenceId": "thisCredentialingProfile"
                },
                {
                  "body": [
                    {
                      "message": "UC Document Type: bad value for restricted picklist field: Ichat Background Check",
                      "errorCode": "INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST",
                      "fields": ["UC_Document_Type__c"]
                    }
                  ],
                  "httpHeaders": {},
                  "httpStatusCode": 400,
                  "referenceId": "psvFile1"
                }
              ]
            }
            """;

        var sentSubrequests = new List<SalesforceCompositeSubrequest>
        {
            new()
            {
                Method = "POST",
                Url = "/services/data/v59.0/sobjects/ContentVersion",
                ReferenceId = "psvFile1",
                Body = new SalesforceContentVersionSObject
                {
                    FirstPublishLocationId = "@{newPSVRecord.id}",
                    LinkedEntityId = "@{newPSVRecord.id}",
                    UcDocumentType = "Ichat Background Check",
                    Title = "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
                    PathOnClient = "a20cs00000MftThAAJ_Ichat_Background_Check.pdf",
                    VersionData = "JVBERi0xLjc=",
                },
            },
        };

        var outcome = SalesforceCompositeEngine.ParseCompositeResponse(
            new SalesforceRawHttpResult(400, compositeJson, false),
            "a20cs00000MftThAAJ",
            sentSubrequests);

        outcome.OverallSuccess.Should().BeFalse();
        outcome.AllOrNoneRolledBack.Should().BeTrue();
        outcome.FailedSubrequestReferenceId.Should().Be("psvFile1");
        outcome.ErrorCode.Should().Be("INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST");
        outcome.FailedFields.Should().ContainSingle().Which.Should().Be("UC_Document_Type__c");
        outcome.RejectedValue.Should().Be("Ichat Background Check");
        outcome.ErrorMessage.Should().Be(
            "Subrequest 'psvFile1' · INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST · field UC_Document_Type__c · rejected value 'Ichat Background Check': UC Document Type: bad value for restricted picklist field: Ichat Background Check");
    }

    private static HydratedBase64DocumentDto CreateAttachment(
        string ucDocTypeApiName,
        string fileName,
        DocumentCategoryCode category,
        UcDocumentTypeCode ucDocType,
        string? childItemKey = null) =>
        new(
            Guid.NewGuid(),
            ucDocTypeApiName,
            fileName,
            fileName,
            Convert.ToBase64String(Encoding.ASCII.GetBytes("%PDF-1.7\nTEST\n%%EOF")),
            256,
            category,
            UcDocumentType: ucDocType,
            ChildItemKey: childItemKey);
}
