import { useEffect, useMemo, useState } from 'react';
import { CheckCircle2, CloudUpload, Copy, Download, FileDiff, ShieldAlert } from 'lucide-react';
import { Button, SlideOverDrawer, StatusBadge, TOAST_VARIANT, useToast } from '../../../components/ui';
import { extractApiErrorMessage } from '../../../services/apiClient';
import {
  formatSalesforceDispatchTier,
  moduleApi,
  type SalesforcePreflightResponse,
} from '../../../services/moduleApi';
import { BADGE_VARIANT, BUTTON_SIZE, BUTTON_VARIANT } from '../../../types/constants';
import { downloadTextFile } from '../../../utils/exportHelpers';

export interface PreFlightSyncDrawerProps {
  isOpen: boolean;
  onClose: () => void;
  entityType: 'practitioner' | 'organization';
  entityId: string | null;
  entityDisplayName: string;
  isProfileCompleted: boolean;
  validationIssueCount: number;
  hasPushPermission: boolean;
  pushErrorMessage?: string;
  onPushToSalesforce: () => void;
}

interface PreviewRequest {
  method: string;
  url: string;
  referenceId: string;
  body?: Record<string, unknown>;
}

interface PreviewEnvelope {
  allOrNone?: boolean;
  compositeRequest?: PreviewRequest[];
}

export function PreFlightSyncDrawer({
  isOpen,
  onClose,
  entityType,
  entityId,
  entityDisplayName,
  isProfileCompleted,
  validationIssueCount,
  hasPushPermission,
  pushErrorMessage,
  onPushToSalesforce,
}: PreFlightSyncDrawerProps) {
  const { showToast } = useToast();
  const [preflight, setPreflight] = useState<SalesforcePreflightResponse | null>(null);
  const [isLoading, setIsLoading] = useState(false);
  const [preflightError, setPreflightError] = useState('');
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    if (!isOpen || !entityId || !isProfileCompleted || validationIssueCount > 0) {
      setPreflight(null);
      setPreflightError('');
      setIsLoading(false);
      return;
    }

    let isCurrent = true;
    setIsLoading(true);
    setPreflight(null);
    setPreflightError('');
    void moduleApi.getSalesforcePreflight(entityType, entityId)
      .then(({ data }) => {
        if (isCurrent) setPreflight(data);
      })
      .catch((error: unknown) => {
        if (isCurrent) setPreflightError(extractApiErrorMessage(error, 'Preflight validation failed.'));
      })
      .finally(() => {
        if (isCurrent) setIsLoading(false);
      });
    return () => { isCurrent = false; };
  }, [entityId, entityType, isOpen, isProfileCompleted, validationIssueCount]);

  const preview = useMemo<PreviewEnvelope | null>(() => {
    if (!preflight?.compositeRequestPreviewJson) return null;
    try {
      return JSON.parse(preflight.compositeRequestPreviewJson) as PreviewEnvelope;
    } catch {
      return null;
    }
  }, [preflight?.compositeRequestPreviewJson]);

  const previewJson = useMemo(() => {
    if (preview) {
      return JSON.stringify(preview, null, 2);
    }
    return preflight?.compositeRequestPreviewJson ?? '';
  }, [preview, preflight?.compositeRequestPreviewJson]);
  const validationErrors = preflight?.validationErrors ?? [];
  const hasValidationErrors = validationErrors.length > 0;
  const canPush = Boolean(
    hasPushPermission && entityId && isProfileCompleted && validationIssueCount === 0 &&
    !isLoading && preflight && !preflightError && !hasValidationErrors,
  );
  const validationPassed = validationIssueCount === 0 && isProfileCompleted;

  async function copyPreview() {
    if (!previewJson) return;
    try {
      await navigator.clipboard.writeText(previewJson);
      setCopied(true);
      showToast('Copied full Salesforce compositeRequest JSON payload.', TOAST_VARIANT.SUCCESS);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      setPreflightError('Could not copy the Composite JSON preview. Check clipboard permissions and try again.');
    }
  }

  function downloadPreviewJson() {
    if (!previewJson) return;
    const safeSlug = (entityDisplayName || entityType)
      .toLowerCase()
      .replaceAll(/[^a-z0-9]+/g, '-')
      .replaceAll(/^-|-$/g, '');
    downloadTextFile(
      `medisync-composite-preflight-${safeSlug || entityType}.json`,
      previewJson,
      'application/json;charset=utf-8;',
    );
  }

  return (
    <SlideOverDrawer
      isOpen={isOpen}
      onClose={onClose}
      title="Salesforce Pre-Flight & Push"
      widthClassName="max-w-5xl"
      headerBadge={(
        <StatusBadge
          variant={preflight ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.INFO}
          label={preflight ? `${formatSalesforceDispatchTier(preflight.dispatchTier)} · Production` : 'Production'}
        />
      )}
      footer={(
        <div className="flex w-full items-center justify-between gap-3">
          <Button type="button" variant={BUTTON_VARIANT.SECONDARY} size={BUTTON_SIZE.MD} onClick={onClose}>
            Cancel
          </Button>
          <Button
            type="button"
            variant={BUTTON_VARIANT.PRIMARY}
            size={BUTTON_SIZE.MD}
            disabled={!canPush}
            leftIcon={<CloudUpload className="size-4" aria-hidden="true" />}
            onClick={onPushToSalesforce}
          >
            Push to Production
          </Button>
        </div>
      )}
    >
      <div className="space-y-5">
        <section className="rounded-lg border border-border-subtle p-4">
          <h2 className="font-label text-label-lg">{entityDisplayName || 'Credentialing profile'}</h2>
          <p className="mt-1 text-body-sm text-on-surface-muted">Production Salesforce · mcal.my.salesforce.com</p>
          <div className="mt-4 grid gap-2 sm:grid-cols-3">
            <div className="flex items-center gap-2 text-body-sm">
              {validationPassed ? <CheckCircle2 className="size-4 text-success" /> : <ShieldAlert className="size-4 text-warning" />}
              <span>{validationPassed ? 'Profile complete and valid' : `${validationIssueCount} validation issue(s)`}</span>
            </div>
            <div className="text-body-sm">{preflight ? `${preflight.totalAttachments} PDFs · ${preflight.totalRawPdfBytes.toLocaleString()} bytes` : 'PDF metadata pending'}</div>
            <div className="text-body-sm">{preview?.compositeRequest?.length ?? preflight?.totalSubrequests ?? '—'} subrequests · allOrNone</div>
          </div>
        </section>

        {isLoading && <p role="status" className="text-body-sm">Running pre-flight validation…</p>}
        {!entityId && <p role="alert" className="text-body-sm text-error">Save the profile before opening pre-flight.</p>}
        {!isProfileCompleted && <p role="alert" className="text-body-sm text-error">Complete the profile before opening pre-flight.</p>}
        {pushErrorMessage && (
          <div role="alert" className="rounded-md border border-error/40 bg-error-subtle p-3 text-body-sm text-error">
            <p className="font-medium">Salesforce Sync Error</p>
            <p className="mt-1 whitespace-pre-wrap break-words font-mono text-body-xs">{pushErrorMessage}</p>
          </div>
        )}
        {preflightError && <p role="alert" className="rounded-md bg-error-subtle p-3 text-body-sm text-error">{preflightError}</p>}

        {preflight && (
          <>
            <section className="rounded-lg border border-border-subtle p-4">
              <h2 className="font-label text-label-lg">Validation checklist</h2>
              <ul className="mt-3 space-y-2 text-body-sm">
                <li className="flex items-center gap-2"><CheckCircle2 className="size-4 text-success" /> CVO and PSV completion checks passed</li>
                <li className="flex items-center gap-2"><CheckCircle2 className="size-4 text-success" /> Production environment resolved</li>
                <li className="flex items-center gap-2">
                  {hasValidationErrors
                    ? <ShieldAlert className="size-4 text-error" />
                    : <CheckCircle2 className="size-4 text-success" />}
                  {hasValidationErrors
                    ? `${validationErrors.length} stored PDF file(s) missing on server`
                    : `${preflight.totalAttachments} stored PDF(s) ready · ${preflight.totalRawPdfBytes.toLocaleString()} bytes`}
                </li>
                <li className="flex items-center gap-2"><CheckCircle2 className="size-4 text-success" /> Composite transaction is all-or-none</li>
              </ul>
              {hasValidationErrors && (
                <div role="alert" className="mt-3 rounded-md border border-error/30 bg-error-subtle p-3 space-y-1.5">
                  <p className="font-label text-label-md text-on-error-subtle">Missing PDF Blobs</p>
                  <ul className="list-disc space-y-1 pl-5 text-body-sm text-error">
                    {validationErrors.map((err) => (
                      <li key={err.documentId}>{err.message}</li>
                    ))}
                  </ul>
                </div>
              )}
              {preflight.warnings.length > 0 && (
                <ul className="mt-3 list-disc space-y-1 pl-5 text-body-sm text-warning">
                  {preflight.warnings.map((warning) => <li key={warning}>{warning}</li>)}
                </ul>
              )}
            </section>

            <section className="rounded-lg border border-border-subtle p-4">
              <h2 className="font-label text-label-lg">Composite subrequest breakdown</h2>
              <div className="mt-3 max-h-56 space-y-2 overflow-auto">
                {(preview?.compositeRequest ?? []).map((request) => (
                  <div key={request.referenceId} className="grid grid-cols-[auto_1fr] gap-x-3 rounded bg-surface-subtle p-2 text-body-xs">
                    <span className="font-mono font-semibold">{request.method}</span>
                    <span className="break-all font-mono">{request.referenceId} · {request.url}</span>
                  </div>
                ))}
              </div>
            </section>

            <section className="rounded-lg border border-border-subtle p-4">
              <h2 className="flex items-center gap-2 font-label text-label-lg"><FileDiff className="size-4" /> Complete_ChangeLog__c</h2>
              <pre className="mt-3 max-h-40 overflow-auto whitespace-pre-wrap text-body-xs">{preflight.generatedChangeLogSummary || 'No post-publish changes to report.'}</pre>
            </section>

            <section className="rounded-lg border border-border-subtle p-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <h2 className="font-label text-label-lg">Complete Composite JSON payload (v59.0)</h2>
                <div className="flex items-center gap-2">
                  <Button type="button" variant={BUTTON_VARIANT.SECONDARY} size={BUTTON_SIZE.SM} disabled={!previewJson} leftIcon={<Copy className="size-4" />} onClick={() => void copyPreview()}>
                    {copied ? 'Copied JSON' : 'Copy JSON'}
                  </Button>
                  <Button type="button" variant={BUTTON_VARIANT.SECONDARY} size={BUTTON_SIZE.SM} disabled={!previewJson} leftIcon={<Download className="size-4" />} onClick={downloadPreviewJson}>
                    Download JSON
                  </Button>
                </div>
              </div>
              <pre className="mt-3 max-h-96 overflow-auto rounded-lg border border-border bg-secondary p-3 font-mono text-body-xs text-slate-100">{previewJson}</pre>
              <p className="mt-2 text-body-xs text-on-surface-muted">PDF content is represented by byte-length metadata here; the server attaches Base64 only when dispatching.</p>
            </section>
          </>
        )}
      </div>
    </SlideOverDrawer>
  );
}
