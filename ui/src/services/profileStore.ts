import { useSyncExternalStore } from 'react';
import {
  ACCREDITATION_BODY,
  AUDIT_ACTION_TYPE,
  EXPIRATION_RISK,
  SEED_AUDIT_EVENTS,
  SEED_ORGANIZATIONS,
  SEED_PRACTITIONERS,
  type AuditTrailEventRecord,
  type OrganizationProfileRecord,
  type PractitionerProfileRecord,
} from '../data/mockProfiles';
import {
  ENTITY_TYPE,
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
  type EntityType,
  type UserRole,
} from '../types/constants';

const PROFILE_STORE_STORAGE_KEY = 'medisync.crm.profiles.v1';
const PRACTITIONER_DRAFTS_STORAGE_KEY = 'medisync.crm.practitioner.drafts.v1';
const ORGANIZATION_DRAFTS_STORAGE_KEY = 'medisync.crm.organization.drafts.v1';

export interface ProfileStoreSnapshot {
  practitioners: PractitionerProfileRecord[];
  organizations: OrganizationProfileRecord[];
  auditEvents: AuditTrailEventRecord[];
  lastCatalogSyncLabel: string | null;
}

type StoreListener = () => void;

const listeners = new Set<StoreListener>();

function createInitialSnapshot(): ProfileStoreSnapshot {
  return {
    practitioners: [...SEED_PRACTITIONERS],
    organizations: [...SEED_ORGANIZATIONS],
    auditEvents: [...SEED_AUDIT_EVENTS],
    lastCatalogSyncLabel: null,
  };
}

function readSnapshotFromStorage(): ProfileStoreSnapshot {
  try {
    const serialized = window.localStorage.getItem(PROFILE_STORE_STORAGE_KEY);
    if (!serialized) {
      return createInitialSnapshot();
    }
    const parsed = JSON.parse(serialized) as Partial<ProfileStoreSnapshot>;
    if (
      Array.isArray(parsed.practitioners) &&
      Array.isArray(parsed.organizations) &&
      Array.isArray(parsed.auditEvents)
    ) {
      return {
        practitioners: parsed.practitioners,
        organizations: parsed.organizations,
        auditEvents: parsed.auditEvents,
        lastCatalogSyncLabel:
          typeof parsed.lastCatalogSyncLabel === 'string'
            ? parsed.lastCatalogSyncLabel
            : null,
      };
    }
    return createInitialSnapshot();
  } catch {
    return createInitialSnapshot();
  }
}

let currentSnapshot: ProfileStoreSnapshot = readSnapshotFromStorage();

function commitSnapshot(nextSnapshot: ProfileStoreSnapshot): void {
  currentSnapshot = nextSnapshot;
  try {
    window.localStorage.setItem(
      PROFILE_STORE_STORAGE_KEY,
      JSON.stringify(nextSnapshot),
    );
  } catch {
    // Ignore storage quota / private mode failures.
  }
  for (const listener of listeners) {
    listener();
  }
}

function subscribe(listener: StoreListener): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

function getSnapshot(): ProfileStoreSnapshot {
  return currentSnapshot;
}

function createAuditRecord(
  partial: Omit<AuditTrailEventRecord, 'id' | 'timestampIso' | 'timestampRelative'>,
  relativeMeta: string,
): AuditTrailEventRecord {
  const now = new Date();
  return {
    id: `audit-${now.getTime()}-${Math.floor(Math.random() * 1000)}`,
    timestampIso: now.toISOString(),
    timestampRelative: `Just now • ${relativeMeta}`,
    ...partial,
  };
}

export const profileStoreActions = {
  upsertPractitioner(
    record: PractitionerProfileRecord,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const exists = currentSnapshot.practitioners.some(
      (item) => item.id === record.id,
    );
    const nextPractitioners = exists
      ? currentSnapshot.practitioners.map((item) =>
          item.id === record.id ? record : item,
        )
      : [record, ...currentSnapshot.practitioners];

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: exists ? AUDIT_ACTION_TYPE.UPDATE : AUDIT_ACTION_TYPE.CREATE,
        entityType: ENTITY_TYPE.PRACTITIONER,
        entityId: record.id,
        entityLabel: record.fullName,
        summary: `${actorName} ${exists ? 'updated' : 'created'} Practitioner profile ${record.fullName}`,
        dotTone: 'primary',
      },
      `Step ${record.completedSteps}/${record.totalSteps}`,
    );

    commitSnapshot({
      ...currentSnapshot,
      practitioners: nextPractitioners,
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  deletePractitioner(
    practitionerId: string,
    deletionReason: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.practitioners.find(
      (item) => item.id === practitionerId,
    );
    if (!target) {
      return;
    }

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.DELETE,
        entityType: ENTITY_TYPE.PRACTITIONER,
        entityId: target.id,
        entityLabel: target.fullName,
        summary: `${actorName} permanently deleted Practitioner ${target.fullName}`,
        reason: deletionReason,
        dotTone: 'error',
      },
      'Admin Delete • HIPAA Logged',
    );

    commitSnapshot({
      ...currentSnapshot,
      practitioners: currentSnapshot.practitioners.filter(
        (item) => item.id !== practitionerId,
      ),
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  pushPractitionerToSalesforce(
    practitionerId: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.practitioners.find(
      (item) => item.id === practitionerId,
    );
    if (!target) {
      return;
    }

    const generatedSalesforceId =
      target.salesforceProfileId ??
      `a20BZ00000${Math.floor(100000 + Math.random() * 899999)}YAU`;

    const updatedPractitioner: PractitionerProfileRecord = {
      ...target,
      profileStatus: PROFILE_STATUS.PUBLISHED,
      syncStatus: SYNC_STATUS.SYNCED,
      salesforceProfileId: generatedSalesforceId,
      lastSyncedLabel: 'Synced • Just now',
      updatedAgoLabel: 'Just now',
    };

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.SALESFORCE_PUSH,
        entityType: ENTITY_TYPE.PRACTITIONER,
        entityId: target.id,
        entityLabel: target.fullName,
        summary: `${actorName} pushed ${target.fullName} to MDHHS Salesforce`,
        dotTone: 'success',
      },
      `Composite API 200 • ${generatedSalesforceId}`,
    );

    commitSnapshot({
      ...currentSnapshot,
      practitioners: currentSnapshot.practitioners.map((item) =>
        item.id === practitionerId ? updatedPractitioner : item,
      ),
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  upsertOrganization(
    record: OrganizationProfileRecord,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const exists = currentSnapshot.organizations.some(
      (item) => item.id === record.id,
    );
    const nextOrganizations = exists
      ? currentSnapshot.organizations.map((item) =>
          item.id === record.id ? record : item,
        )
      : [record, ...currentSnapshot.organizations];

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: exists ? AUDIT_ACTION_TYPE.UPDATE : AUDIT_ACTION_TYPE.CREATE,
        entityType: ENTITY_TYPE.ORGANIZATION,
        entityId: record.id,
        entityLabel: record.organizationName,
        summary: `${actorName} ${exists ? 'updated' : 'created'} Organization profile ${record.organizationName}`,
        dotTone: 'primary',
      },
      `Step ${record.completedSteps}/${record.totalSteps}`,
    );

    commitSnapshot({
      ...currentSnapshot,
      organizations: nextOrganizations,
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  deleteOrganization(
    organizationId: string,
    deletionReason: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.organizations.find(
      (item) => item.id === organizationId,
    );
    if (!target) {
      return;
    }

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.DELETE,
        entityType: ENTITY_TYPE.ORGANIZATION,
        entityId: target.id,
        entityLabel: target.organizationName,
        summary: `${actorName} permanently deleted Organization ${target.organizationName}`,
        reason: deletionReason,
        dotTone: 'error',
      },
      'Admin Delete • HIPAA Logged',
    );

    commitSnapshot({
      ...currentSnapshot,
      organizations: currentSnapshot.organizations.filter(
        (item) => item.id !== organizationId,
      ),
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  pushOrganizationToSalesforce(
    organizationId: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.organizations.find(
      (item) => item.id === organizationId,
    );
    if (!target) {
      return;
    }

    const generatedSalesforceId =
      target.salesforceProfileId ??
      `a20BZ00000${Math.floor(100000 + Math.random() * 899999)}Org`;

    const updatedOrganization: OrganizationProfileRecord = {
      ...target,
      profileStatus: PROFILE_STATUS.PUBLISHED,
      syncStatus: SYNC_STATUS.SYNCED,
      salesforceProfileId: generatedSalesforceId,
      lastSyncedLabel: 'Synced • Just now',
      updatedAgoLabel: 'Just now',
    };

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.SALESFORCE_PUSH,
        entityType: ENTITY_TYPE.ORGANIZATION,
        entityId: target.id,
        entityLabel: target.organizationName,
        summary: `${actorName} pushed ${target.organizationName} to MDHHS Salesforce`,
        dotTone: 'success',
      },
      `Graph API 200 • ${generatedSalesforceId}`,
    );

    commitSnapshot({
      ...currentSnapshot,
      organizations: currentSnapshot.organizations.map((item) =>
        item.id === organizationId ? updatedOrganization : item,
      ),
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  pullFromSalesforceById(
    salesforceId: string,
    entityType: EntityType,
    actorName: string,
    actorRole: UserRole,
  ): { recordId: string; displayName: string; alreadyExisted: boolean } {
    const cleanSfId = salesforceId.trim() || 'a20BZ000001sPulled1';

    if (entityType === ENTITY_TYPE.PRACTITIONER) {
      const existing = currentSnapshot.practitioners.find(
        (item) => item.salesforceProfileId?.toLowerCase() === cleanSfId.toLowerCase(),
      );
      if (existing) {
        const refreshed: PractitionerProfileRecord = {
          ...existing,
          lastSyncedLabel: 'Pulled • Just now',
          updatedAgoLabel: 'Just now',
        };
        const auditEntry = createAuditRecord(
          {
            actorName,
            actorRole,
            actionType: AUDIT_ACTION_TYPE.SALESFORCE_PULL,
            entityType: ENTITY_TYPE.PRACTITIONER,
            entityId: existing.id,
            entityLabel: existing.fullName,
            summary: `${actorName} refreshed ${existing.fullName} from Salesforce (${cleanSfId})`,
            dotTone: 'tertiary',
          },
          'SF Pull 200',
        );
        commitSnapshot({
          ...currentSnapshot,
          practitioners: currentSnapshot.practitioners.map((item) =>
            item.id === existing.id ? refreshed : item,
          ),
          auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
        });
        return {
          recordId: existing.id,
          displayName: existing.fullName,
          alreadyExisted: true,
        };
      }

      const importedId = `prac-sf-${cleanSfId.toLowerCase()}`;
      const importedRecord: PractitionerProfileRecord = {
        id: importedId,
        fullName: `Dr. Camille Brooks (${cleanSfId.slice(-4)})`,
        email: 'cbrooks@midmichigancmh.org',
        npi: '1548293017',
        taxIdClear: '382-91-4402',
        taxIdMasked: '•••-••-4402',
        specialty: 'Adult Psych',
        credentialTitle: 'MD',
        laraLicenseNumber: '4301128490',
        laraExpirationDate: '2028-05-31',
        expirationRisk: EXPIRATION_RISK.NONE,
        completedSteps: 6,
        totalSteps: 6,
        profileStatus: PROFILE_STATUS.IN_REVIEW,
        psvStatus: PSV_STATUS.COMPLETE,
        syncStatus: SYNC_STATUS.SYNCED,
        salesforceProfileId: cleanSfId,
        lastSyncedLabel: 'Pulled • Just now',
        updatedAgoLabel: 'Just now',
      };

      const auditEntry = createAuditRecord(
        {
          actorName,
          actorRole,
          actionType: AUDIT_ACTION_TYPE.SALESFORCE_PULL,
          entityType: ENTITY_TYPE.PRACTITIONER,
          entityId: importedRecord.id,
          entityLabel: importedRecord.fullName,
          summary: `${actorName} imported Practitioner ${importedRecord.fullName} from Salesforce (${cleanSfId})`,
          dotTone: 'tertiary',
        },
        'SF Pull 200',
      );

      commitSnapshot({
        ...currentSnapshot,
        practitioners: [importedRecord, ...currentSnapshot.practitioners],
        auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
      });

      return {
        recordId: importedRecord.id,
        displayName: importedRecord.fullName,
        alreadyExisted: false,
      };
    }

    const existingOrg = currentSnapshot.organizations.find(
      (item) => item.salesforceProfileId?.toLowerCase() === cleanSfId.toLowerCase(),
    );
    if (existingOrg) {
      const refreshedOrg: OrganizationProfileRecord = {
        ...existingOrg,
        lastSyncedLabel: 'Pulled • Just now',
        updatedAgoLabel: 'Just now',
      };
      const auditEntry = createAuditRecord(
        {
          actorName,
          actorRole,
          actionType: AUDIT_ACTION_TYPE.SALESFORCE_PULL,
          entityType: ENTITY_TYPE.ORGANIZATION,
          entityId: existingOrg.id,
          entityLabel: existingOrg.organizationName,
          summary: `${actorName} refreshed ${existingOrg.organizationName} from Salesforce (${cleanSfId})`,
          dotTone: 'tertiary',
        },
        'SF Pull 200',
      );
      commitSnapshot({
        ...currentSnapshot,
        organizations: currentSnapshot.organizations.map((item) =>
          item.id === existingOrg.id ? refreshedOrg : item,
        ),
        auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
      });
      return {
        recordId: existingOrg.id,
        displayName: existingOrg.organizationName,
        alreadyExisted: true,
      };
    }

    const importedOrgId = `org-sf-${cleanSfId.toLowerCase()}`;
    const importedOrg: OrganizationProfileRecord = {
      id: importedOrgId,
      organizationName: `Mid-Michigan Behavioral Partners (${cleanSfId.slice(-4)})`,
      primaryContactName: 'Rachel Foster',
      primaryContactTitle: 'Compliance Officer',
      cityCounty: 'Mount Pleasant / Isabella',
      einClear: '38-6492018',
      einMasked: '••-•••2018',
      orgNpi: '1829405712',
      siteCount: 2,
      directServiceCount: 6,
      siteNamesSummary: 'Mount Pleasant Main, Alma Clinic',
      isLicensedFacility: true,
      accreditationBody: ACCREDITATION_BODY.CARF,
      accreditationBadgeLabel: 'CARF • Active',
      requiredDocsActiveCount: 6,
      requiredDocsTotalCount: 6,
      requiredDocsSummary: '6/6 Active',
      expirationRisk: EXPIRATION_RISK.NONE,
      completedSteps: 6,
      totalSteps: 6,
      profileStatus: PROFILE_STATUS.IN_REVIEW,
      psvStatus: PSV_STATUS.COMPLETE,
      syncStatus: SYNC_STATUS.SYNCED,
      salesforceProfileId: cleanSfId,
      lastSyncedLabel: 'Pulled • Just now',
      updatedAgoLabel: 'Just now',
    };

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.SALESFORCE_PULL,
        entityType: ENTITY_TYPE.ORGANIZATION,
        entityId: importedOrg.id,
        entityLabel: importedOrg.organizationName,
        summary: `${actorName} imported Organization ${importedOrg.organizationName} from Salesforce (${cleanSfId})`,
        dotTone: 'tertiary',
      },
      'SF Pull 200',
    );

    commitSnapshot({
      ...currentSnapshot,
      organizations: [importedOrg, ...currentSnapshot.organizations],
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });

    return {
      recordId: importedOrg.id,
      displayName: importedOrg.organizationName,
      alreadyExisted: false,
    };
  },

  syncOrganizationServiceCatalog(actorName: string, actorRole: UserRole): void {
    const syncLabel = `Catalog synced at ${new Date().toLocaleTimeString([], {
      hour: '2-digit',
      minute: '2-digit',
    })}`;
    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.CATALOG_SYNC,
        entityType: 'System',
        entityId: 'Service_Listing__c',
        entityLabel: 'MDHHS Service Catalog',
        summary: `${actorName} refreshed Salesforce Service_Listing__c catalog (42 active services)`,
        dotTone: 'tertiary',
      },
      'Service_Listing__c',
    );

    commitSnapshot({
      ...currentSnapshot,
      lastCatalogSyncLabel: syncLabel,
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  resetToSeed(): void {
    commitSnapshot(createInitialSnapshot());
    try {
      window.localStorage.removeItem(PRACTITIONER_DRAFTS_STORAGE_KEY);
      window.localStorage.removeItem(ORGANIZATION_DRAFTS_STORAGE_KEY);
    } catch {
      // Ignore storage failures.
    }
  },

  readOrganizationDraft<TDraft extends object>(
    organizationId: string,
  ): TDraft | null {
    try {
      const serialized = window.localStorage.getItem(
        ORGANIZATION_DRAFTS_STORAGE_KEY,
      );
      if (!serialized) {
        return null;
      }
      const parsedMap = JSON.parse(serialized) as Record<string, TDraft>;
      return parsedMap[organizationId] ?? null;
    } catch {
      return null;
    }
  },

  saveOrganizationDraft<TDraft extends object>(
    organizationId: string,
    draftPayload: TDraft,
  ): void {
    try {
      const serialized = window.localStorage.getItem(
        ORGANIZATION_DRAFTS_STORAGE_KEY,
      );
      const parsedMap = serialized
        ? (JSON.parse(serialized) as Record<string, TDraft>)
        : {};
      parsedMap[organizationId] = draftPayload;
      window.localStorage.setItem(
        ORGANIZATION_DRAFTS_STORAGE_KEY,
        JSON.stringify(parsedMap),
      );
    } catch {
      // Ignore storage quota failures.
    }
  },

  readPractitionerDraft<TDraft extends object>(
    practitionerId: string,
  ): TDraft | null {
    try {
      const serialized = window.localStorage.getItem(
        PRACTITIONER_DRAFTS_STORAGE_KEY,
      );
      if (!serialized) {
        return null;
      }
      const parsedMap = JSON.parse(serialized) as Record<string, TDraft>;
      return parsedMap[practitionerId] ?? null;
    } catch {
      return null;
    }
  },

  savePractitionerDraft<TDraft extends object>(
    practitionerId: string,
    draftPayload: TDraft,
  ): void {
    try {
      const serialized = window.localStorage.getItem(
        PRACTITIONER_DRAFTS_STORAGE_KEY,
      );
      const parsedMap = serialized
        ? (JSON.parse(serialized) as Record<string, TDraft>)
        : {};
      parsedMap[practitionerId] = draftPayload;
      window.localStorage.setItem(
        PRACTITIONER_DRAFTS_STORAGE_KEY,
        JSON.stringify(parsedMap),
      );
    } catch {
      // Ignore storage quota failures.
    }
  },
};

export function useProfileStore(): ProfileStoreSnapshot {
  return useSyncExternalStore(subscribe, getSnapshot, getSnapshot);
}
