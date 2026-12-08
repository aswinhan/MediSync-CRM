import { useEffect, useState } from 'react';
import {
  CheckCircle2,
  CloudDownload,
  Eye,
  EyeOff,
  RefreshCw,
  Save,
  Wifi,
} from 'lucide-react';
import {
  Button,
  CustomSelect,
  StatusBadge,
} from '../../components/ui';
import { type SalesforceSettingsRecord } from '../../data/mockProfiles';
import {
  profileStoreActions,
  useProfileStore,
} from '../../services/profileStore';
import {
  BADGE_VARIANT,
  BUTTON_VARIANT,
} from '../../types/constants';
import { useAuth } from '../auth';

const ENV_OPTIONS = [
  { value: 'sit', label: 'SIT Sandbox' },
  { value: 'uat', label: 'UAT Sandbox' },
  { value: 'training', label: 'Training' },
  { value: 'prod', label: 'Production' },
] as const;

const ENV_URL_DEFAULTS: Record<
  SalesforceSettingsRecord['activeEnvironment'],
  { baseUrl: string; tokenUrl: string }
> = {
  sit: {
    baseUrl: 'https://mdhhs--sit.sandbox.my.salesforce.com',
    tokenUrl: 'https://mdhhs--sit.sandbox.my.salesforce.com/services/oauth2/token',
  },
  uat: {
    baseUrl: 'https://mdhhs--uat.sandbox.my.salesforce.com',
    tokenUrl: 'https://mdhhs--uat.sandbox.my.salesforce.com/services/oauth2/token',
  },
  training: {
    baseUrl: 'https://mdhhs--training.sandbox.my.salesforce.com',
    tokenUrl: 'https://mdhhs--training.sandbox.my.salesforce.com/services/oauth2/token',
  },
  prod: {
    baseUrl: 'https://mdhhs.my.salesforce.com',
    tokenUrl: 'https://mdhhs.my.salesforce.com/services/oauth2/token',
  },
};

export function SalesforceSettingsPage() {
  const { user } = useAuth();
  const { salesforceSettings } = useProfileStore();

  const [formState, setFormState] = useState<SalesforceSettingsRecord>({
    ...salesforceSettings,
  });
  const [showSecret, setShowSecret] = useState<boolean>(false);
  const [isTestingConnection, setIsTestingConnection] = useState<boolean>(false);
  const [toastMessage, setToastMessage] = useState<string>('');

  useEffect(() => {
    setFormState({ ...salesforceSettings });
  }, [salesforceSettings]);

  useEffect(() => {
    if (!toastMessage) {
      return;
    }
    const timer = window.setTimeout(() => setToastMessage(''), 3500);
    return () => window.clearTimeout(timer);
  }, [toastMessage]);

  function handleEnvironmentChange(
    nextEnv: SalesforceSettingsRecord['activeEnvironment'],
  ) {
    const defaults = ENV_URL_DEFAULTS[nextEnv];
    setFormState((prev) => ({
      ...prev,
      activeEnvironment: nextEnv,
      baseUrl: defaults.baseUrl,
      tokenUrl: defaults.tokenUrl,
    }));
  }

  function handleTestConnection() {
    setIsTestingConnection(true);
    window.setTimeout(() => {
      const nextState: SalesforceSettingsRecord = {
        ...formState,
        isConnected: true,
        lastVerifiedLabel: `Verified today at ${new Date().toLocaleTimeString([], {
          hour: '2-digit',
          minute: '2-digit',
        })}`,
      };
      setFormState(nextState);
      profileStoreActions.saveSalesforceSettings(
        nextState,
        user?.fullName ?? 'Aswin Admin',
        user?.role ?? 'Super Admin',
      );
      setIsTestingConnection(false);
      setToastMessage(
        `OAuth 2.0 client_credentials verified against ${nextState.activeEnvironment.toUpperCase()} (${nextState.apiVersion}).`,
      );
    }, 350);
  }

  function handleSaveConfiguration() {
    profileStoreActions.saveSalesforceSettings(
      formState,
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setToastMessage('Saved Salesforce Integration configuration.');
  }

  function handleSyncServiceCatalog() {
    profileStoreActions.syncOrganizationServiceCatalog(
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setToastMessage('Refreshed 42 active Service_Listing__c records.');
  }

  function handleSyncRecordTypesAndSites() {
    profileStoreActions.syncAccountSitesCatalog(
      user?.fullName ?? 'Aswin Admin',
      user?.role ?? 'Super Admin',
    );
    setToastMessage('Synchronized RecordTypes & 128 Account_Site__c records.');
  }

  return (
    <div className="flex flex-col gap-lg max-w-[1160px]">
      {/* Page Header */}
      <div className="flex flex-col gap-xs">
        <h1 className="font-headline text-headline-display text-on-surface">
          Salesforce Integration Settings
        </h1>
        <p className="font-body text-body-md text-on-surface-muted">
          Configure MDHHS Salesforce endpoint credentials, OAuth 2.0{' '}
          <code className="mono-id">client_credentials</code> parameters, and
          master reference catalogs.
        </p>
      </div>

      {/* Environment & OAuth Configuration Card */}
      <section className="bg-surface border border-border-subtle rounded-lg p-lg flex flex-col gap-md">
        <div className="flex flex-wrap items-start justify-between gap-md border-b border-border-subtle pb-md">
          <div>
            <h2 className="font-headline text-headline-md text-on-surface">
              Target Environment &amp; Endpoint Credentials
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted mt-0.5">
              Select the active MDHHS Salesforce environment and manage OAuth 2.0 client credentials.
            </p>
          </div>

          <StatusBadge
            variant={
              formState.isConnected
                ? BADGE_VARIANT.VERIFIED
                : BADGE_VARIANT.ERROR
            }
            label={
              formState.isConnected
                ? 'Connected • Token Valid'
                : 'Disconnected'
            }
            icon={<CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />}
          />
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-md">
          <CustomSelect
            label="Target Environment"
            searchable={false}
            options={ENV_OPTIONS}
            value={formState.activeEnvironment}
            onChange={(nextEnv) =>
              handleEnvironmentChange(
                nextEnv as SalesforceSettingsRecord['activeEnvironment'],
              )
            }
          />

          <div className="flex flex-col gap-xs">
            <label
              htmlFor="sf-api-version"
              className="font-label text-label-lg text-on-surface"
            >
              API Version
            </label>
            <input
              id="sf-api-version"
              type="text"
              value={formState.apiVersion}
              onChange={(event) =>
                setFormState((prev) => ({
                  ...prev,
                  apiVersion: event.target.value,
                }))
              }
              className="w-full h-[38px] rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-col gap-xs">
            <label
              htmlFor="sf-client-id"
              className="font-label text-label-lg text-on-surface"
            >
              OAuth Client ID
            </label>
            <input
              id="sf-client-id"
              type="text"
              value={formState.clientId}
              onChange={(event) =>
                setFormState((prev) => ({
                  ...prev,
                  clientId: event.target.value,
                }))
              }
              className="w-full h-[38px] rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-col gap-xs lg:col-span-2">
            <label
              htmlFor="sf-base-url"
              className="font-label text-label-lg text-on-surface"
            >
              Salesforce Base URL
            </label>
            <input
              id="sf-base-url"
              type="url"
              value={formState.baseUrl}
              onChange={(event) =>
                setFormState((prev) => ({
                  ...prev,
                  baseUrl: event.target.value,
                }))
              }
              className="w-full h-[38px] rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <div className="flex flex-col gap-xs">
            <label
              htmlFor="sf-client-secret"
              className="font-label text-label-lg text-on-surface"
            >
              Client Secret (Key Vault / User-Secrets)
            </label>
            <div className="relative">
              <input
                id="sf-client-secret"
                type={showSecret ? 'text' : 'password'}
                value={formState.clientSecretMasked}
                onChange={(event) =>
                  setFormState((prev) => ({
                    ...prev,
                    clientSecretMasked: event.target.value,
                  }))
                }
                className="w-full h-[38px] rounded-md border border-border bg-surface-input pl-3 pr-10 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
              />
              <button
                type="button"
                onClick={() => setShowSecret((prev) => !prev)}
                aria-label={showSecret ? 'Hide secret' : 'Show secret'}
                className="w-[34px] h-[34px] text-on-surface-muted hover:text-on-surface flex items-center justify-center absolute right-1 top-1/2 -translate-y-1/2"
              >
                {showSecret ? (
                  <EyeOff className="h-4 w-4" aria-hidden="true" />
                ) : (
                  <Eye className="h-4 w-4" aria-hidden="true" />
                )}
              </button>
            </div>
          </div>

          <div className="flex flex-col gap-xs lg:col-span-3">
            <label
              htmlFor="sf-token-url"
              className="font-label text-label-lg text-on-surface"
            >
              OAuth 2.0 Token URL (<code className="mono-id">grant_type=client_credentials</code>)
            </label>
            <input
              id="sf-token-url"
              type="url"
              value={formState.tokenUrl}
              onChange={(event) =>
                setFormState((prev) => ({
                  ...prev,
                  tokenUrl: event.target.value,
                }))
              }
              className="w-full h-[38px] rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>
        </div>

        <div className="pt-md border-t border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div className="flex items-center gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              isLoading={isTestingConnection}
              leftIcon={<Wifi className="h-4 w-4 text-tertiary" aria-hidden="true" />}
              onClick={handleTestConnection}
            >
              Test Connection
            </Button>
            <span className="font-body text-body-sm text-on-surface-muted">
              Last verified: {formState.lastVerifiedLabel}
            </span>
          </div>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            leftIcon={<Save className="h-4 w-4" aria-hidden="true" />}
            onClick={handleSaveConfiguration}
          >
            Save Configuration
          </Button>
        </div>
      </section>

      {/* MDHHS Reference Catalog Sync Card */}
      <section className="bg-surface border border-border-subtle rounded-lg p-lg flex flex-col gap-md">
        <div>
          <h2 className="font-headline text-headline-md text-on-surface">
            MDHHS Reference Catalog Sync
          </h2>
          <p className="font-body text-body-sm text-on-surface-muted mt-0.5">
            Pull master picklists, active <code className="mono-id">Service_Listing__c</code> direct service codes, and <code className="mono-id">RecordType</code> / <code className="mono-id">Account_Site__c</code> mappings into Redis cache.
          </p>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-md">
          <article className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col justify-between gap-md">
            <div className="flex flex-col gap-xs">
              <div className="flex items-center justify-between gap-sm">
                <h3 className="font-headline text-headline-md text-on-surface">
                  Sync Service Catalog (Service_Listing__c)
                </h3>
                <StatusBadge
                  variant={BADGE_VARIANT.VERIFIED}
                  label={`${formState.serviceListingsCount} Active Services`}
                  isTabular
                />
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                Refreshes active behavioral health direct service listings for Organization Step 2 picklists.
              </p>
              <span className="font-body text-[12px] text-on-surface-muted">
                Last synced: {formState.lastServiceCatalogSyncLabel}
              </span>
            </div>

            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              leftIcon={<RefreshCw className="h-4 w-4 text-primary" aria-hidden="true" />}
              onClick={handleSyncServiceCatalog}
              className="w-fit"
            >
              Sync Service Catalog (Service_Listing__c)
            </Button>
          </article>

          <article className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col justify-between gap-md">
            <div className="flex flex-col gap-xs">
              <div className="flex items-center justify-between gap-sm">
                <h3 className="font-headline text-headline-md text-on-surface">
                  Sync RecordTypes &amp; Account Sites
                </h3>
                <StatusBadge
                  variant={BADGE_VARIANT.INFO}
                  label={`${formState.accountSitesCount} Sites Mapped`}
                  isTabular
                />
              </div>
              <p className="font-body text-body-sm text-on-surface-muted">
                Synchronizes dynamic <code className="mono-id">RecordType</code> IDs and valid <code className="mono-id">Account_Site__c</code> service locations.
              </p>
              <span className="font-body text-[12px] text-on-surface-muted">
                Last synced: {formState.lastAccountSitesSyncLabel}
              </span>
            </div>

            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              leftIcon={<CloudDownload className="h-4 w-4 text-tertiary" aria-hidden="true" />}
              onClick={handleSyncRecordTypesAndSites}
              className="w-fit"
            >
              Sync RecordTypes &amp; Account Sites
            </Button>
          </article>
        </div>
      </section>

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
