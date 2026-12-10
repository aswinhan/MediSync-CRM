import { useEffect, useState } from 'react';
import {
  CheckCircle2,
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
import { type SalesforceSettingsRecord } from '../../data/profileModels';
import { extractApiErrorMessage } from '../../services/apiClient';
import { moduleApi, type SalesforceEnvironmentConfigDto, type SalesforceSettingsResponse } from '../../services/moduleApi';
import {
  BADGE_VARIANT,
  BUTTON_VARIANT,
} from '../../types/constants';

const ENV_OPTIONS = [
  { value: 'sit', label: 'SIT Sandbox' },
  { value: 'uat', label: 'UAT Sandbox' },
  { value: 'training', label: 'Training' },
  { value: 'prod', label: 'Production' },
] as const;

function mapEnvironmentSettings(
  item: SalesforceEnvironmentConfigDto,
): SalesforceSettingsRecord {
  const activeEnvironment = item.environmentKey.toLowerCase() as SalesforceSettingsRecord['activeEnvironment'];
  return {
    activeEnvironment,
    baseUrl: item.baseUrl,
    tokenUrl: item.tokenUrl,
    apiVersion: item.apiVersion,
    clientId: item.clientId,
    clientSecretMasked: item.clientSecret ? '••••••••••••••••' : '',
    lastVerifiedLabel: item.lastConnectionTestUtc ? new Date(item.lastConnectionTestUtc).toLocaleString() : 'Never',
    isConnected: item.lastConnectionTestSucceeded === true,
    serviceListingsCount: item.activeServiceListingCount,
    lastServiceCatalogSyncLabel: item.lastCatalogSyncUtc ? new Date(item.lastCatalogSyncUtc).toLocaleString() : 'Never',
  };
}

export function SalesforceSettingsPage() {
  const [formState, setFormState] = useState<SalesforceSettingsRecord>({
    activeEnvironment: 'sit',
    baseUrl: '',
    tokenUrl: '',
    apiVersion: '',
    clientId: '',
    clientSecretMasked: '',
    lastVerifiedLabel: 'Never',
    isConnected: false,
    serviceListingsCount: 0,
    lastServiceCatalogSyncLabel: 'Never',
  });
  const [showSecret, setShowSecret] = useState<boolean>(false);
  const [secretInput, setSecretInput] = useState<string>('');
  const [isTestingConnection, setIsTestingConnection] = useState<boolean>(false);
  const [isSavingSettings, setIsSavingSettings] = useState<boolean>(false);
  const [isSyncingCatalog, setIsSyncingCatalog] = useState<boolean>(false);
  const [isLoadingSettings, setIsLoadingSettings] = useState<boolean>(true);
  const [settingsError, setSettingsError] = useState<string>('');
  const [settingsResponse, setSettingsResponse] = useState<SalesforceSettingsResponse | null>(null);
  const [toastMessage, setToastMessage] = useState<string>('');

  useEffect(() => {
    let active = true;
    void moduleApi.getSalesforceSettings()
      .then(({ data }) => {
        if (!active) return;
        setSettingsResponse(data);
        const selected = data.environments.find((item) => item.environmentKey.toLowerCase() === data.activeEnvironmentKey.toLowerCase());
        if (!selected) {
          setSettingsError('The active Salesforce environment was not returned by the settings endpoint.');
          return;
        }
        setFormState(mapEnvironmentSettings(selected));
      })
      .catch((error: unknown) => {
        if (active) setSettingsError(extractApiErrorMessage(error, 'Could not load Salesforce settings.'));
      })
      .finally(() => { if (active) setIsLoadingSettings(false); });
    return () => { active = false; };
  }, []);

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
    const selected = settingsResponse?.environments.find((item) => item.environmentKey.toLowerCase() === nextEnv);
    if (!selected) {
      setSettingsError(`No Salesforce configuration was returned for ${nextEnv.toUpperCase()}.`);
      return;
    }
    setSettingsError('');
    setFormState(mapEnvironmentSettings(selected));
    setSecretInput('');
  }

  async function handleTestConnection() {
    setIsTestingConnection(true);
    setSettingsError('');
    try {
      const result = (await moduleApi.testSalesforceConnection(formState.activeEnvironment)).data;
      setFormState((previous) => ({
        ...previous,
        isConnected: result.succeeded,
        lastVerifiedLabel: `Verified ${new Date().toLocaleString()} (${result.latencyMs} ms)`,
      }));
      if (!result.succeeded) throw new Error(result.errorMessage || 'Salesforce connection test failed.');
      setToastMessage(`OAuth connection verified against ${formState.activeEnvironment.toUpperCase()}.`);
    } catch (error) {
      setSettingsError(extractApiErrorMessage(error, 'Salesforce connection test failed.'));
    } finally {
      setIsTestingConnection(false);
    }
  }

  async function handleSaveConfiguration() {
    setIsSavingSettings(true);
    setSettingsError('');
    try {
      const response = (await moduleApi.updateSalesforceSettings(formState.activeEnvironment, {
        baseUrl: formState.baseUrl,
        tokenUrl: formState.tokenUrl,
        apiVersion: formState.apiVersion,
        clientId: formState.clientId,
        integrationUsername: settingsResponse?.environments.find((item) => item.environmentKey.toLowerCase() === formState.activeEnvironment)?.integrationUsername ?? '',
        isActiveEnvironment: true,
        newClientSecret: secretInput.trim() || null,
      })).data;
      setSettingsResponse(response);
      const selected = response.environments.find((item) => item.environmentKey.toLowerCase() === formState.activeEnvironment);
      if (selected) setFormState(mapEnvironmentSettings(selected));
      setSecretInput('');
      setToastMessage('Saved Salesforce Integration configuration.');
    } catch (error) {
      setSettingsError(extractApiErrorMessage(error, 'Could not save Salesforce settings.'));
    } finally {
      setIsSavingSettings(false);
    }
  }

  async function handleSyncServiceCatalog() {
    setIsSyncingCatalog(true);
    setSettingsError('');
    try {
      const result = (await moduleApi.syncSalesforceCatalog()).data;
      setFormState((previous) => ({
        ...previous,
        serviceListingsCount: result.activeServiceListingCount,
        lastServiceCatalogSyncLabel: new Date(result.syncedAtUtc).toLocaleString(),
      }));
      setToastMessage(`Synchronized ${result.activeServiceListingCount} active Service_Listing__c records.`);
    } catch (error) {
      setSettingsError(extractApiErrorMessage(error, 'Service catalog sync failed.'));
    } finally {
      setIsSyncingCatalog(false);
    }
  }

  return (
    <div className="flex flex-col gap-lg max-w-290">
      {settingsError && <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{settingsError}</p>}
      {isLoadingSettings && <p role="status" className="text-body-sm text-on-surface-muted">Loading Salesforce settings…</p>}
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
            icon={<CheckCircle2 className="size-3.5" aria-hidden="true" />}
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
              className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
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
              className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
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
              className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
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
                value={secretInput || formState.clientSecretMasked}
                onChange={(event) => setSecretInput(event.target.value)}
                className="w-full h-9.5 rounded-md border border-border bg-surface-input pl-3 pr-10 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
              />
              <button
                type="button"
                onClick={() => setShowSecret((prev) => !prev)}
                aria-label={showSecret ? 'Hide secret' : 'Show secret'}
                className="size-8.5 text-on-surface-muted hover:text-on-surface flex items-center justify-center absolute right-1 top-1/2 -translate-y-1/2"
              >
                {showSecret ? (
                  <EyeOff className="size-4" aria-hidden="true" />
                ) : (
                  <Eye className="size-4" aria-hidden="true" />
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
              className="w-full h-9.5 rounded-md border border-border bg-surface-input px-3 mono-id text-label-sm text-on-surface focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
            />
          </div>
        </div>

        <div className="pt-md border-t border-border-subtle flex flex-wrap items-center justify-between gap-md">
          <div className="flex items-center gap-sm">
            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              isLoading={isTestingConnection}
              leftIcon={<Wifi className="size-4 text-tertiary" aria-hidden="true" />}
              onClick={() => void handleTestConnection()}
            >
              Test Connection
            </Button>
            <span className="font-body text-body-sm text-on-surface-muted">
              Last verified: {formState.lastVerifiedLabel}
            </span>
          </div>

          <Button
            variant={BUTTON_VARIANT.PRIMARY}
            isLoading={isSavingSettings}
            leftIcon={<Save className="size-4" aria-hidden="true" />}
            onClick={() => void handleSaveConfiguration()}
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
            Pull active <code className="mono-id">Service_Listing__c</code> direct service codes into the backend catalog.
          </p>
        </div>

        <div className="grid grid-cols-1 gap-md">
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
              <span className="font-body text-body-sm text-on-surface-muted">
                Last synced: {formState.lastServiceCatalogSyncLabel}
              </span>
            </div>

            <Button
              variant={BUTTON_VARIANT.SECONDARY}
              isLoading={isSyncingCatalog}
              leftIcon={<RefreshCw className="size-4 text-primary" aria-hidden="true" />}
              onClick={() => void handleSyncServiceCatalog()}
              className="w-fit"
            >
              Sync Service Catalog (Service_Listing__c)
            </Button>
          </article>
        </div>
      </section>

      {toastMessage && (
        <div
          role="status"
          className="fixed bottom-lg right-lg z-50 rounded-md bg-surface-dark text-on-primary px-md py-sm font-body text-body-sm shadow-overlay"
        >
          {toastMessage}
        </div>
      )}
    </div>
  );
}
