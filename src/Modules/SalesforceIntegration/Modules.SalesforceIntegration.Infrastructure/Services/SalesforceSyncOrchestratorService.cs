namespace Modules.SalesforceIntegration.Infrastructure.Services;

public sealed class SalesforceSyncOrchestratorService(
    SalesforceMetadataService metadataService,
    SalesforceCompositeEngine compositeEngine,
    ISubmissionsModuleApi submissionsModuleApi,
    IPractitionerModuleApi practitionerModuleApi,
    IOrganizationModuleApi organizationModuleApi,
    IDocumentsModuleApi documentsModuleApi,
    IAuditModuleApi auditModuleApi,
    IDateTimeProvider dateTimeProvider)
    : ISalesforceIntegrationModuleApi, ISalesforceIntegrationReadService, ISalesforceSyncWorkflowService, ISalesforceSettingsWorkflowService
{
    public Task<Result<SalesforceIntegrationModuleStatusResponse>> GetStatusAsync(
        CancellationToken cancellationToken) =>
        ReadModuleStatusAsync(cancellationToken);

    public Task<Result<SalesforceIntegrationModuleStatusResponse>> ReadModuleStatusAsync(
        CancellationToken cancellationToken)
    {
        var response = new SalesforceIntegrationModuleStatusResponse(
            "SalesforceIntegration",
            SalesforceIntegrationDbContext.SchemaName,
            true,
            dateTimeProvider.UtcNow);

        return Task.FromResult(Result.Success(response));
    }

    public Task<Result<SalesforceEnvironmentOverviewDto>> GetEnvironmentConfigurationAsync(
        CancellationToken cancellationToken) =>
        metadataService.GetEnvironmentConfigurationAsync(cancellationToken);

    public Task<Result<SalesforceEnvironmentOverviewDto>> SwitchEnvironmentAsync(
        SalesforceEnvironmentCode targetEnvironment,
        string actorEmail,
        CancellationToken cancellationToken) =>
        metadataService.SwitchEnvironmentAsync(targetEnvironment, actorEmail, cancellationToken);

    public Task<Result<SalesforceSettingsResponse>> GetSettingsAsync(
        CancellationToken cancellationToken) =>
        metadataService.GetSettingsAsync(cancellationToken);

    public Task<Result<SalesforceSettingsResponse>> UpdateSettingsAsync(
        string environmentKey,
        UpdateSalesforceEnvironmentSettingsRequest request,
        SalesforceActorContext actorContext,
        CancellationToken cancellationToken) =>
        metadataService.UpdateSettingsAsync(
            environmentKey,
            request,
            actorContext.ActorUserId,
            actorContext.ActorEmail,
            actorContext.ActorRoleSnapshot,
            actorContext.ClientIp,
            actorContext.CorrelationId,
            cancellationToken);

    public Task<Result<SalesforceConnectionTestResultDto>> TestConnectionAsync(
        string environmentKey,
        CancellationToken cancellationToken) =>
        metadataService.TestConnectionAsync(environmentKey, cancellationToken);

    public Task<Result<SalesforceCatalogSyncResultDto>> SyncCatalogAsync(
        SalesforceActorContext actorContext,
        CancellationToken cancellationToken) =>
        metadataService.SyncCatalogAsync(
            actorContext.ActorUserId,
            actorContext.ActorEmail,
            actorContext.ActorRoleSnapshot,
            actorContext.ClientIp,
            actorContext.CorrelationId,
            cancellationToken);

    public Task<Result<SalesforcePushPreflightResponse>> EvaluatePreFlightAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken) =>
        PreflightPushAsync(entityType, entityId, environment, cancellationToken);

    public Task<Result<SalesforcePushResponse>> PushPractitionerAsync(
        Guid practitionerId,
        SalesforcePushRequest request,
        SalesforcePushActorDto actor,
        CancellationToken cancellationToken) =>
        PushAsync(
            SalesforceSyncEntityType.Practitioner,
            practitionerId,
            request,
            new SalesforceActorContext(
                actor.ActorUserId,
                actor.ActorEmail,
                actor.ActorRoleSnapshot,
                actor.ClientIp,
                actor.CorrelationId),
            cancellationToken);

    public Task<Result<SalesforcePushResponse>> PushOrganizationAsync(
        Guid organizationId,
        SalesforcePushRequest request,
        SalesforcePushActorDto actor,
        CancellationToken cancellationToken) =>
        PushAsync(
            SalesforceSyncEntityType.Organization,
            organizationId,
            request,
            new SalesforceActorContext(
                actor.ActorUserId,
                actor.ActorEmail,
                actor.ActorRoleSnapshot,
                actor.ClientIp,
                actor.CorrelationId),
            cancellationToken);

    public Task<Result<IReadOnlyList<SalesforceServiceListingItemDto>>> GetServiceListingsAsync(
        bool forceRefresh,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken) =>
        metadataService.GetServiceListingsAsync(forceRefresh, environment, cancellationToken);

    public Task<Result<IReadOnlyList<SalesforceAccountSiteItemDto>>> GetAccountSitesAsync(
        string salesforceProfileId,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken) =>
        metadataService.GetAccountSitesAsync(salesforceProfileId, environment, cancellationToken);

    public async Task<Result<SalesforcePushPreflightResponse>> PreflightPushAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforceEnvironmentCode? environment,
        CancellationToken cancellationToken)
    {
        var targetEnvironment = await metadataService.ResolveActiveEnvironmentAsync(environment, cancellationToken);
        var planResult = await compositeEngine.BuildExecutionPlanAsync(
            entityType,
            entityId,
            targetEnvironment,
            cancellationToken);

        if (planResult.IsFailure)
        {
            return planResult.Error;
        }

        var plan = planResult.Value;
        return Result.Success(new SalesforcePushPreflightResponse(
            plan.EntityType,
            plan.EntityId,
            plan.EntityDisplayName,
            plan.Environment,
            plan.DispatchTier,
            plan.TotalSubrequests,
            plan.Attachments.Count,
            plan.TotalRawPdfBytes,
            plan.EstimatedCollectionsBatches,
            plan.WillUseMultipartPdfUpload,
            plan.IsPostPublishAmendment,
            plan.GeneratedChangeLogSummary,
            plan.Warnings,
            SalesforceCompositeEngine.BuildPreviewJson(plan),
            plan.ValidationErrors));
    }

    public async Task<Result<SalesforcePushResponse>> PushAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        SalesforcePushRequest request,
        SalesforceActorContext actorContext,
        CancellationToken cancellationToken)
    {
        var targetEnvironment = await metadataService.ResolveActiveEnvironmentAsync(
            request.TargetEnvironment,
            cancellationToken);

        var planResult = await compositeEngine.BuildExecutionPlanAsync(
            entityType,
            entityId,
            targetEnvironment,
            cancellationToken);

        if (planResult.IsFailure)
        {
            return planResult.Error;
        }

        var plan = planResult.Value;
        if (plan.ValidationErrors is { Count: > 0 })
        {
            return SalesforceCompositeEngine.BuildMissingBlobValidationError(plan.ValidationErrors);
        }
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? $"push-{entityType.ToString().ToLowerInvariant()}-{entityId:N}-{targetEnvironment}-{Guid.NewGuid():N}"
            : request.IdempotencyKey.Trim();

        var enqueueResult = await submissionsModuleApi.EnqueueOrGetByIdempotencyKeyAsync(
            new CreateSubmissionJobRequest(
                idempotencyKey,
                actorContext.CorrelationId,
                (SubmissionEntityTypeCode)entityType,
                entityId,
                targetEnvironment.ToString(),
                plan.ExistingSalesforceProfileId,
                (SubmissionDispatchTierCode)plan.DispatchTier,
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                new SubmissionRequestSummaryDto(
                    entityType.ToString(),
                    entityId,
                    plan.EntityDisplayName,
                    targetEnvironment.ToString(),
                    plan.ExistingSalesforceProfileId,
                    plan.DispatchTier.ToString(),
                    plan.TotalSubrequests,
                    plan.Attachments.Count,
                    plan.TotalRawPdfBytes,
                    plan.IsPostPublishAmendment,
                    plan.GeneratedChangeLogSummary,
                    [])),
            cancellationToken);

        if (enqueueResult.IsFailure)
        {
            return enqueueResult.Error;
        }

        var job = enqueueResult.Value;
        if (job.Status == SubmissionJobStatusCode.Succeeded && job.SalesforceResponse is not null)
        {
            return Result.Success(new SalesforcePushResponse(
                job.Id,
                job.Status.ToString(),
                plan.DispatchTier,
                targetEnvironment,
                job.SalesforceProfileId,
                plan.TotalSubrequests,
                job.SalesforceResponse.AllOrNoneRolledBack,
                job.SalesforceResponse.FailedSubrequestReferenceId,
                job.ErrorCode,
                job.ErrorMessage,
                job.SalesforceResponse.CreatedRecords.Select(created => new SalesforceCreatedRecordDto(
                    created.ReferenceId,
                    created.SalesforceId,
                    created.ObjectApiName,
                    created.HttpStatusCode)).ToArray()));
        }

        await submissionsModuleApi.MarkInProgressAsync(job.Id, cancellationToken);

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.SalesforceIntegration,
                AuditActionCode.PushQueued,
                entityType.ToString(),
                entityId,
                plan.EntityDisplayName,
                $"Queued Salesforce {plan.DispatchTier} push to '{targetEnvironment}' ({plan.TotalSubrequests} subrequests)"),
            cancellationToken);

        var dispatchResult = await compositeEngine.DispatchAsync(plan, cancellationToken);
        if (dispatchResult.IsFailure)
        {
            await submissionsModuleApi.RecordOutcomeAsync(
                job.Id,
                new RecordSubmissionOutcomeRequest(
                    SubmissionJobStatusCode.Failed,
                    plan.ExistingSalesforceProfileId,
                    dispatchResult.Error.Code,
                    dispatchResult.Error.Description,
                    new SubmissionSalesforceResponseDto(
                        502,
                        false,
                        false,
                        null,
                        dispatchResult.Error.Code,
                        dispatchResult.Error.Description,
                        null,
                        [])),
                cancellationToken);

            return dispatchResult.Error;
        }

        var outcome = dispatchResult.Value;
        var finalJobStatus = outcome.OverallSuccess
            ? SubmissionJobStatusCode.Succeeded
            : outcome.AllOrNoneRolledBack
                ? SubmissionJobStatusCode.RolledBack
                : SubmissionJobStatusCode.Failed;

        var persistedErrorCode = ClampLength(outcome.ErrorCode, 128);
        var persistedErrorMessage = ClampLength(outcome.ErrorMessage, 2000);

        await submissionsModuleApi.RecordOutcomeAsync(
            job.Id,
            new RecordSubmissionOutcomeRequest(
                finalJobStatus,
                outcome.SalesforceProfileId,
                persistedErrorCode,
                persistedErrorMessage,
                new SubmissionSalesforceResponseDto(
                    outcome.HttpStatusCode,
                    outcome.OverallSuccess,
                    outcome.AllOrNoneRolledBack,
                    outcome.FailedSubrequestReferenceId,
                    persistedErrorCode,
                    persistedErrorMessage,
                    outcome.RawResponseExcerpt,
                    outcome.CreatedRecords.Select(created => new SubmissionCreatedRecordDto(
                        created.ReferenceId,
                        created.SalesforceId,
                        created.ObjectApiName,
                        created.HttpStatusCode)).ToArray())),
            cancellationToken);

        await UpdateLocalEntitySyncStatusAsync(
            entityType,
            entityId,
            outcome.OverallSuccess,
            outcome.SalesforceProfileId,
            cancellationToken);

        if (outcome.OverallSuccess &&
            outcome.DocumentToContentVersionIdMap is { Count: > 0 })
        {
            await documentsModuleApi.MarkDocumentsSyncedAsync(
                outcome.DocumentToContentVersionIdMap,
                cancellationToken);
        }

        var auditReason = outcome.OverallSuccess
            ? $"Synced to Salesforce '{targetEnvironment}' as {outcome.SalesforceProfileId}"
            : ClampLength($"Salesforce sync failed ({outcome.ErrorCode}): {outcome.ErrorMessage}", 1000)!;

        await auditModuleApi.RecordEventAsync(
            new RecordAuditEventRequest(
                actorContext.ActorUserId,
                actorContext.ActorEmail,
                actorContext.ActorRoleSnapshot,
                actorContext.ClientIp,
                actorContext.CorrelationId,
                AuditCategoryCode.SalesforceIntegration,
                outcome.OverallSuccess ? AuditActionCode.PushSucceeded : AuditActionCode.PushFailed,
                entityType.ToString(),
                entityId,
                plan.EntityDisplayName,
                auditReason),
            cancellationToken);

        return Result.Success(new SalesforcePushResponse(
            job.Id,
            finalJobStatus.ToString(),
            plan.DispatchTier,
            targetEnvironment,
            outcome.SalesforceProfileId,
            plan.TotalSubrequests,
            outcome.AllOrNoneRolledBack,
            outcome.FailedSubrequestReferenceId,
            outcome.ErrorCode,
            outcome.ErrorMessage,
            outcome.CreatedRecords,
            outcome.DocumentToContentVersionIdMap,
            outcome.FailedFields,
            outcome.RejectedValue));
    }

    public Task<Result<SalesforcePullResponse>> PullCredentialingProfileAsync(
        SalesforceSyncEntityType entityType,
        string salesforceProfileId,
        SalesforceEnvironmentCode? environment,
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        string clientIp,
        string correlationId,
        CancellationToken cancellationToken) =>
        PullCredentialingProfileAsync(
            entityType,
            salesforceProfileId,
            environment,
            actorUserId,
            actorEmail,
            actorRoleSnapshot,
            clientIp,
            correlationId,
            cancellationToken,
            localProfileId: null);

    public Task<Result<SalesforcePullResponse>> PullCredentialingProfileAsync(
        SalesforceSyncEntityType entityType,
        string salesforceProfileId,
        SalesforceEnvironmentCode? environment,
        Guid actorUserId,
        string actorEmail,
        string actorRoleSnapshot,
        string clientIp,
        string correlationId,
        CancellationToken cancellationToken,
        Guid? localProfileId) =>
        metadataService.PullCredentialingProfileAsync(
            entityType,
            salesforceProfileId,
            environment,
            actorUserId,
            actorEmail,
            actorRoleSnapshot,
            clientIp,
            correlationId,
            cancellationToken,
            localProfileId);

    private async Task UpdateLocalEntitySyncStatusAsync(
        SalesforceSyncEntityType entityType,
        Guid entityId,
        bool isSuccess,
        string? salesforceProfileId,
        CancellationToken cancellationToken)
    {
        if (entityType == SalesforceSyncEntityType.Practitioner)
        {
            await practitionerModuleApi.UpdateSyncOutcomeAsync(
                entityId,
                new ApplySalesforceSyncResultRequest(
                    isSuccess ? PractitionerSyncStatusCode.Synced : PractitionerSyncStatusCode.SyncFailed,
                    salesforceProfileId,
                    isSuccess),
                cancellationToken);
        }
        else
        {
            await organizationModuleApi.UpdateSyncOutcomeAsync(
                entityId,
                new ApplyOrganizationSyncResultRequest(
                    isSuccess ? OrganizationSyncStatusCode.Synced : OrganizationSyncStatusCode.SyncFailed,
                    salesforceProfileId,
                    isSuccess),
                cancellationToken);
        }
    }

    private static string? ClampLength(string? value, int maxLength) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLength
            ? value
            : value[..maxLength];
}
