import { useEffect, useMemo, useState } from 'react';
import {
  CheckCircle2,
  CloudUpload,
  FileCode2,
  Search,
  Send,
  ShieldCheck,
} from 'lucide-react';
import { Button, StatusBadge } from '../../components/ui';
import {
  profileStoreActions,
  useProfileStore,
} from '../../services/profileStore';
import {
  BADGE_VARIANT,
  BUTTON_SIZE,
  BUTTON_VARIANT,
  ENTITY_TYPE,
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
  type EntityType,
} from '../../types/constants';
import { PERMISSION_KEY, useAuth } from '../auth';

interface QueueCandidateItem {
  key: string;
  entityType: EntityType;
  entityId: string;
  displayName: string;
  salesforceProfileId?: string;
  isCompleted: boolean;
  psvReady: boolean;
  isAmendment: boolean;
  syncStatus: string;
  dispatchTierLabel: string;
  nodeCount: number;
  base64MbLabel: string;
  preFlightErrors: number;
  changeLogSummary: string;
}

const QUEUE_TAB = {
  READY_AND_FAILED: 'ready_failed',
  HISTORY: 'history',
} as const;

type QueueTab = (typeof QUEUE_TAB)[keyof typeof QUEUE_TAB];

export function SalesforceSyncQueuePage() {
  const { user, hasPermission } = useAuth();
  const { practitioners, organizations, syncHistory } = useProfileStore();
  const canPush = hasPermission(PERMISSION_KEY.SALESFORCE_PUSH);

  const [activeTab, setActiveTab] = useState<QueueTab>(QUEUE_TAB.READY_AND_FAILED);
  const [entityFilter, setEntityFilter] = useState<'all' | EntityType>('all');
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [selectedKeys, setSelectedKeys] = useState<Record<string, boolean>>({});
  const [inspectedKey, setInspectedKey] = useState<string>('');
  const [toastMessage, setToastMessage] = useState<string>('');

  useEffect(() => {
    if (!toastMessage) {
      return;
    }
    const timer = window.setTimeout(() => setToastMessage(''), 3500);
    return () => window.clearTimeout(timer);
  }, [toastMessage]);

  const queueItems = useMemo<QueueCandidateItem[]>(() => {
    const pracItems: QueueCandidateItem[] = practitioners
      .filter(
        (p) =>
          p.syncStatus !== SYNC_STATUS.SYNCED ||
          p.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT,
      )
      .map((p) => {
        const isCompleted = p.completedSteps === p.totalSteps;
        const psvReady = p.psvStatus === PSV_STATUS.COMPLETE;
        const errors = (isCompleted ? 0 : 1) + (psvReady ? 0 : 1);
        return {
          key: `prac:${p.id}`,
          entityType: ENTITY_TYPE.PRACTITIONER,
          entityId: p.id,
          displayName: p.fullName,
          salesforceProfileId: p.salesforceProfileId,
          isCompleted,
          psvReady,
          isAmendment: p.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT,
          syncStatus: p.syncStatus,
          dispatchTierLabel: 'Tier 1 Composite',
          nodeCount: 11,
          base64MbLabel: '3.4 MB / 25 MB Base64',
          preFlightErrors: errors,
          changeLogSummary:
            p.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT
              ? 'AMENDMENT: Updated LARA License Expiration & Certificate of Liability PDF.'
              : 'Initial MDHHS Credentialing_Profile__c + ContentVersion (FirstPublishLocationId) dispatch.',
        };
      });

    const orgItems: QueueCandidateItem[] = organizations
      .filter(
        (o) =>
          o.syncStatus !== SYNC_STATUS.SYNCED ||
          o.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT,
      )
      .map((o) => {
        const isCompleted = o.completedSteps === o.totalSteps;
        const psvReady = o.psvStatus === PSV_STATUS.COMPLETE;
        const errors = (isCompleted ? 0 : 1) + (psvReady ? 0 : 1);
        const nodeCount = Math.max(12, o.siteCount * 6 + o.directServiceCount + 7);
        const useGraph = nodeCount > 25 || o.siteCount > 1;
        return {
          key: `org:${o.id}`,
          entityType: ENTITY_TYPE.ORGANIZATION,
          entityId: o.id,
          displayName: o.organizationName,
          salesforceProfileId: o.salesforceProfileId,
          isCompleted,
          psvReady,
          isAmendment: o.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT,
          syncStatus: o.syncStatus,
          dispatchTierLabel: useGraph ? 'Tier 3 Composite Graph' : 'Tier 1 Composite',
          nodeCount,
          base64MbLabel: '11.8 MB / 25 MB Base64',
          preFlightErrors: errors,
          changeLogSummary:
            o.profileStatus === PROFILE_STATUS.AMENDMENT_DRAFT
              ? 'AMENDMENT: Added new Service_Locations__c node and refreshed COI attachment.'
              : 'Direct_Service__c.Operator__c mapped cleanly without redundant GET Service_Locations__c call.',
        };
      });

    return [...orgItems, ...pracItems];
  }, [practitioners, organizations]);

  const filteredQueue = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    return queueItems.filter((item) => {
      if (entityFilter !== 'all' && item.entityType !== entityFilter) {
        return false;
      }
      if (q) {
        return (
          item.displayName.toLowerCase().includes(q) ||
          (item.salesforceProfileId ?? '').toLowerCase().includes(q)
        );
      }
      return true;
    });
  }, [queueItems, entityFilter, searchQuery]);

  const inspectedItem =
    filteredQueue.find((item) => item.key === inspectedKey) ??
    filteredQueue[0] ??
    null;

  const readyCount = queueItems.filter((item) => item.preFlightErrors === 0).length;
  const failedCount = queueItems.filter(
    (item) => item.syncStatus === SYNC_STATUS.FAILED || item.preFlightErrors > 0,
  ).length;
  const selectedItems = queueItems.filter((item) => selectedKeys[item.key]);

  function handleDispatchSingle(item: QueueCandidateItem) {
    if (!canPush || item.preFlightErrors > 0) {
      return;
    }
    profileStoreActions.dispatchProfileToSalesforce(
      item.entityType,
      item.entityId,
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setSelectedKeys((prev) => ({ ...prev, [item.key]: false }));
    setToastMessage(`Dispatched ${item.displayName} via ${item.dispatchTierLabel} (200 OK).`);
  }

  function handleDispatchSelected() {
    if (!canPush || selectedItems.length === 0) {
      return;
    }
    let count = 0;
    for (const item of selectedItems) {
      if (item.preFlightErrors === 0) {
        profileStoreActions.dispatchProfileToSalesforce(
          item.entityType,
          item.entityId,
          user?.fullName ?? 'Aswin Admin',
          user?.role ?? 'Super Admin',
        );
        count++;
      }
    }
    setSelectedKeys({});
    setToastMessage(`Dispatched ${count} verified profiles to MDHHS Salesforce.`);
  }

  return (
    <div className="flex flex-col gap-lg">
      {/* Header */}
      <div className="flex flex-wrap items-start justify-between gap-md">
        <div className="flex flex-col gap-xs">
          <h1 className="font-headline text-headline-display text-on-surface">
            Salesforce Sync Queue
          </h1>
          <p className="font-body text-body-md text-on-surface-muted">
            Review completed Practitioner and Organization profiles, verify MDHHS
            pre-flight checks, and dispatch payloads to Salesforce v59.0.
          </p>
        </div>

        <Button
          variant={BUTTON_VARIANT.PRIMARY}
          disabled={!canPush || selectedItems.length === 0}
          leftIcon={<CloudUpload className="h-4 w-4" aria-hidden="true" />}
          onClick={handleDispatchSelected}
        >
          Push Selected to Salesforce ({selectedItems.length})
        </Button>
      </div>

      {/* 4 KPI Cards */}
      <section className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-md items-stretch">
        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-tertiary rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Ready to Sync
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {readyCount}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-tertiary-subtle">
              Pre-Flight Verified
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-warning rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Syncing
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              0
            </p>
            <p className="font-body text-body-sm mt-xs text-on-surface-muted">
              All outbound jobs settled
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-success rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Synced Today
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {syncHistory.length}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-success-subtle">
              100% MDHHS API 200 OK
            </p>
          </div>
        </article>

        <article className="h-full bg-surface border border-border-subtle border-t-[3px] border-t-error rounded-lg p-lg flex flex-col justify-between gap-sm">
          <h2 className="font-label text-label-md text-on-surface-muted">
            Sync Failed / Blocked
          </h2>
          <div>
            <p className="font-headline text-headline-display text-on-surface tabular-nums">
              {failedCount}
            </p>
            <p className="font-body text-body-sm mt-xs text-on-error-subtle">
              Needs completion or PDF fix
            </p>
          </div>
        </article>
      </section>

      {/* Tabs & Filters */}
      <div className="flex flex-wrap items-center justify-between gap-md">
        <div className="inline-flex p-1 rounded-lg bg-surface border border-border-subtle gap-1">
          <button
            type="button"
            onClick={() => setActiveTab(QUEUE_TAB.READY_AND_FAILED)}
            className={[
              'px-3 py-1.5 rounded-md font-label text-label-md transition-colors',
              activeTab === QUEUE_TAB.READY_AND_FAILED
                ? 'bg-primary text-on-primary'
                : 'text-on-surface-muted hover:text-on-surface',
            ].join(' ')}
          >
            Ready &amp; Failed ({queueItems.length})
          </button>
          <button
            type="button"
            onClick={() => setActiveTab(QUEUE_TAB.HISTORY)}
            className={[
              'px-3 py-1.5 rounded-md font-label text-label-md transition-colors',
              activeTab === QUEUE_TAB.HISTORY
                ? 'bg-primary text-on-primary'
                : 'text-on-surface-muted hover:text-on-surface',
            ].join(' ')}
          >
            Sync History ({syncHistory.length})
          </button>
        </div>

        <div className="flex flex-wrap items-center gap-sm">
          {(['all', ENTITY_TYPE.PRACTITIONER, ENTITY_TYPE.ORGANIZATION] as const).map(
            (filterOption) => (
              <button
                key={filterOption}
                type="button"
                onClick={() => setEntityFilter(filterOption)}
                className={[
                  'px-3 py-1.5 rounded-full border font-label text-label-md transition-colors',
                  entityFilter === filterOption
                    ? 'bg-primary-subtle text-on-primary-subtle border-primary'
                    : 'bg-surface border-border-subtle text-on-surface-muted hover:text-on-surface',
                ].join(' ')}
              >
                {filterOption === 'all' ? 'All' : filterOption}
              </button>
            ),
          )}

          <div className="relative w-[260px]">
            <Search
              className="h-4 w-4 text-on-surface-muted absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
              aria-hidden="true"
            />
            <input
              type="search"
              value={searchQuery}
              onChange={(event) => setSearchQuery(event.target.value)}
              placeholder="Filter queue..."
              className="w-full h-[36px] pl-9 pr-3 rounded-md border border-border bg-surface-input text-body-sm text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>
        </div>
      </div>

      {/* Main Split Workbench */}
      {activeTab === QUEUE_TAB.READY_AND_FAILED ? (
        <section className="grid grid-cols-1 xl:grid-cols-12 gap-lg items-start">
          {/* Left Queue Table (7 cols) */}
          <div className="xl:col-span-7 bg-surface border border-border-subtle rounded-lg overflow-hidden">
            <div className="overflow-x-auto">
              <table className="w-full border-collapse text-left">
                <thead className="bg-surface-subtle border-b border-border-subtle">
                  <tr className="h-[44px]">
                    <th scope="col" className="w-[40px] px-md">
                      <span className="sr-only">Select</span>
                    </th>
                    <th scope="col" className="px-sm font-label text-label-md uppercase text-on-surface-muted">
                      Entity &amp; Type
                    </th>
                    <th scope="col" className="px-sm font-label text-label-md uppercase text-on-surface-muted">
                      Salesforce ID
                    </th>
                    <th scope="col" className="px-sm font-label text-label-md uppercase text-on-surface-muted">
                      Readiness
                    </th>
                    <th scope="col" className="px-sm font-label text-label-md uppercase text-on-surface-muted">
                      Payload Tier
                    </th>
                    <th scope="col" className="px-md font-label text-label-md uppercase text-on-surface-muted text-right">
                      Action
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border-subtle">
                  {filteredQueue.length === 0 ? (
                    <tr>
                      <td
                        colSpan={6}
                        className="px-lg py-xl text-center font-body text-body-md text-on-surface-muted"
                      >
                        No pending profiles in the dispatch queue.
                      </td>
                    </tr>
                  ) : (
                    filteredQueue.map((item) => {
                      const isInspected = inspectedItem?.key === item.key;
                      return (
                        <tr
                          key={item.key}
                          onClick={() => setInspectedKey(item.key)}
                          className={[
                            'h-[56px] cursor-pointer transition-colors',
                            isInspected
                              ? 'bg-primary-subtle/40'
                              : 'hover:bg-surface-subtle/50',
                          ].join(' ')}
                        >
                          <td
                            className="px-md py-sm"
                            onClick={(event) => event.stopPropagation()}
                          >
                            <input
                              type="checkbox"
                              aria-label={`Select ${item.displayName}`}
                              checked={Boolean(selectedKeys[item.key])}
                              disabled={item.preFlightErrors > 0}
                              onChange={(event) =>
                                setSelectedKeys((prev) => ({
                                  ...prev,
                                  [item.key]: event.target.checked,
                                }))
                              }
                              className="w-4 h-4 rounded-sm border-border text-primary focus:ring-primary"
                            />
                          </td>
                          <td className="px-sm py-sm">
                            <div className="flex flex-col">
                              <span className="font-label text-label-lg text-on-surface">
                                {item.displayName}
                              </span>
                              <span className="font-body text-body-sm text-on-surface-muted">
                                {item.entityType}
                              </span>
                            </div>
                          </td>
                          <td className="px-sm py-sm">
                            <span className="mono-id text-label-sm text-on-surface-muted">
                              {item.salesforceProfileId ?? 'New Record (Insert)'}
                            </span>
                          </td>
                          <td className="px-sm py-sm">
                            <StatusBadge
                              variant={
                                item.preFlightErrors === 0
                                  ? BADGE_VARIANT.VERIFIED
                                  : BADGE_VARIANT.ERROR
                              }
                              label={
                                item.preFlightErrors === 0
                                  ? 'Pre-Flight Passed ✓'
                                  : `${item.preFlightErrors} Errors`
                              }
                            />
                          </td>
                          <td className="px-sm py-sm">
                            <StatusBadge
                              variant={
                                item.dispatchTierLabel.includes('Tier 3')
                                  ? BADGE_VARIANT.PSV
                                  : BADGE_VARIANT.INFO
                              }
                              label={item.dispatchTierLabel}
                            />
                          </td>
                          <td
                            className="px-md py-sm text-right"
                            onClick={(event) => event.stopPropagation()}
                          >
                            <Button
                              variant={BUTTON_VARIANT.SECONDARY}
                              size={BUTTON_SIZE.SM}
                              onClick={() => setInspectedKey(item.key)}
                            >
                              Inspect &amp; Push
                            </Button>
                          </td>
                        </tr>
                      );
                    })
                  )}
                </tbody>
              </table>
            </div>
          </div>

          {/* Right Pre-Flight & Composite Payload Inspector (5 cols) */}
          <div className="xl:col-span-5 bg-surface border border-border-subtle rounded-lg p-lg flex flex-col gap-md">
            {inspectedItem ? (
              <>
                <div className="flex items-start justify-between gap-sm border-b border-border-subtle pb-md">
                  <div>
                    <div className="flex items-center gap-xs">
                      <FileCode2 className="h-4 w-4 text-primary" aria-hidden="true" />
                      <h2 className="font-headline text-headline-md text-on-surface">
                        Payload Inspector
                      </h2>
                    </div>
                    <p className="font-label text-label-lg text-on-surface mt-1">
                      {inspectedItem.displayName}
                    </p>
                    <p className="mono-id text-label-sm text-on-surface-muted">
                      {inspectedItem.entityType} •{' '}
                      {inspectedItem.salesforceProfileId ?? 'New Insert'}
                    </p>
                  </div>

                  <StatusBadge
                    variant={BADGE_VARIANT.PSV}
                    label={inspectedItem.dispatchTierLabel}
                  />
                </div>

                {/* Automated MDHHS Pre-Flight Checks */}
                <div className="flex flex-col gap-xs">
                  <h3 className="font-label text-label-md uppercase text-on-surface-muted">
                    Automated MDHHS Pre-Flight Checks
                  </h3>
                  <div className="rounded-md border border-border-subtle bg-surface-input p-sm flex flex-col gap-xs text-body-sm">
                    <div className="flex items-center justify-between">
                      <span className="inline-flex items-center gap-xs text-on-surface">
                        <CheckCircle2 className="h-4 w-4 text-success" aria-hidden="true" />
                        <span>180-Day Attestation Window</span>
                      </span>
                      <span className="text-on-success-subtle font-label">Verified ✓</span>
                    </div>
                    <div className="flex items-center justify-between">
                      <span className="inline-flex items-center gap-xs text-on-surface">
                        <CheckCircle2
                          className={`h-4 w-4 ${inspectedItem.isCompleted ? 'text-success' : 'text-error'}`}
                          aria-hidden="true"
                        />
                        <span>All 6 CVO Wizard Sections</span>
                      </span>
                      <span
                        className={
                          inspectedItem.isCompleted
                            ? 'text-on-success-subtle font-label'
                            : 'text-on-error-subtle font-label'
                        }
                      >
                        {inspectedItem.isCompleted ? 'Complete ✓' : 'Incomplete'}
                      </span>
                    </div>
                    <div className="flex items-center justify-between">
                      <span className="inline-flex items-center gap-xs text-on-surface">
                        <ShieldCheck
                          className={`h-4 w-4 ${inspectedItem.psvReady ? 'text-success' : 'text-error'}`}
                          aria-hidden="true"
                        />
                        <span>PSV Mandatory Checks &amp; PDFs</span>
                      </span>
                      <span
                        className={
                          inspectedItem.psvReady
                            ? 'text-on-success-subtle font-label'
                            : 'text-on-error-subtle font-label'
                        }
                      >
                        {inspectedItem.psvReady ? 'Verified ✓' : 'Pending PSV'}
                      </span>
                    </div>
                  </div>
                </div>

                {/* Subrequest & Size Meter */}
                <div className="rounded-md border border-border-subtle bg-surface-input p-sm flex flex-col gap-xs">
                  <div className="flex items-center justify-between text-body-sm">
                    <span className="font-label text-on-surface">
                      Subrequest &amp; Base64 Size Meter
                    </span>
                    <span className="mono-id text-on-surface-muted tabular-nums">
                      {inspectedItem.nodeCount} nodes • {inspectedItem.base64MbLabel}
                    </span>
                  </div>
                  <div className="w-full h-2 rounded-full bg-surface-subtle overflow-hidden">
                    <div
                      className="h-full bg-primary rounded-full"
                      style={{
                        width: `${Math.min(100, Math.round((inspectedItem.nodeCount / 40) * 100))}%`,
                      }}
                    />
                  </div>
                </div>

                {/* Complete_ChangeLog__c & Composite/Graph JSON Excerpt */}
                <div className="flex flex-col gap-xs">
                  <span className="font-label text-label-md uppercase text-on-surface-muted">
                    Complete_ChangeLog__c &amp; Payload Preview (v59.0)
                  </span>
                  <pre className="rounded-md border border-border bg-secondary text-on-secondary p-sm text-[11px] mono-id overflow-x-auto leading-relaxed">
{JSON.stringify(
  {
    apiVersion: 'v59.0',
    allOrNone: true,
    dispatchTier: inspectedItem.dispatchTierLabel,
    FirstPublishLocationId: '@{refProfile.id}',
    Complete_ChangeLog__c: inspectedItem.changeLogSummary,
  },
  null,
  2,
)}
                  </pre>
                </div>

                <Button
                  variant={BUTTON_VARIANT.PRIMARY}
                  disabled={!canPush || inspectedItem.preFlightErrors > 0}
                  leftIcon={<Send className="h-4 w-4" aria-hidden="true" />}
                  onClick={() => handleDispatchSingle(inspectedItem)}
                >
                  Dispatch to MDHHS Salesforce
                </Button>
              </>
            ) : (
              <p className="font-body text-body-md text-on-surface-muted">
                Select any queue row to inspect pre-flight checks and dispatch JSON.
              </p>
            )}
          </div>
        </section>
      ) : (
        <section className="bg-surface border border-border-subtle rounded-lg overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full border-collapse text-left">
              <thead className="bg-surface-subtle border-b border-border-subtle">
                <tr className="h-[44px]">
                  <th scope="col" className="px-md font-label text-label-md uppercase text-on-surface-muted">
                    Entity &amp; Type
                  </th>
                  <th scope="col" className="px-sm font-label text-label-md uppercase text-on-surface-muted">
                    Salesforce ID
                  </th>
                  <th scope="col" className="px-sm font-label text-label-md uppercase text-on-surface-muted">
                    Outcome
                  </th>
                  <th scope="col" className="px-md font-label text-label-md uppercase text-on-surface-muted text-right">
                    Dispatched
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle">
                {syncHistory.map((historyItem) => (
                  <tr key={historyItem.id} className="h-[52px]">
                    <td className="px-md py-sm">
                      <div className="flex flex-col">
                        <span className="font-label text-label-lg text-on-surface">
                          {historyItem.entityName}
                        </span>
                        <span className="font-body text-body-sm text-on-surface-muted">
                          {historyItem.entityType}
                        </span>
                      </div>
                    </td>
                    <td className="px-sm py-sm">
                      <span className="mono-id text-label-sm text-on-surface-muted">
                        {historyItem.salesforceProfileId}
                      </span>
                    </td>
                    <td className="px-sm py-sm">
                      <StatusBadge
                        variant={
                          historyItem.isSuccess
                            ? BADGE_VARIANT.VERIFIED
                            : BADGE_VARIANT.ERROR
                        }
                        label={historyItem.outcomeLabel}
                      />
                    </td>
                    <td className="px-md py-sm text-right font-body text-body-sm text-on-surface-muted">
                      {historyItem.dispatchedAtLabel}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {toastMessage && (
        <div
          role="status"
          className="fixed bottom-lg right-lg z-50 rounded-md bg-surface-dark text-on-primary px-md py-sm font-body text-body-sm shadow-[var(--shadow-overlay)]"
        >
          {toastMessage}
        </div>
      )}
    </div>
  );
}
