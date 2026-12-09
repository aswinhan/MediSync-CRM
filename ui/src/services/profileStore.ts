import { useSyncExternalStore } from 'react';
import {
  ACCREDITATION_BODY,
  AUDIT_ACTION_TYPE,
  DEFAULT_SALESFORCE_SETTINGS,
  EXPIRATION_RISK,
  SEED_AUDIT_EVENTS,
  SEED_ORGANIZATIONS,
  SEED_PRACTITIONERS,
  SEED_STAFF_USERS,
  SEED_SYNC_HISTORY,
  SEED_VAULT_DOCUMENTS,
  VAULT_SF_SYNC_STATE,
  type AuditTrailEventRecord,
  type OrganizationProfileRecord,
  type PractitionerProfileRecord,
  type SalesforceSettingsRecord,
  type StaffUserRecord,
  type SyncDispatchHistoryItem,
  type VaultDocCategory,
  type VaultDocumentRecord,
} from '../data/mockProfiles';
import {
  ENTITY_TYPE,
  PROFILE_STATUS,
  PSV_STATUS,
  SYNC_STATUS,
  USER_ROLE,
  type EntityType,
  type UserRole,
} from '../types/constants';

const PROFILE_STORE_STORAGE_KEY = 'medisync.crm.profiles.v2';
const PRACTITIONER_DRAFTS_STORAGE_KEY = 'medisync.crm.practitioner.drafts.v1';
const ORGANIZATION_DRAFTS_STORAGE_KEY = 'medisync.crm.organization.drafts.v1';

export interface ProfileStoreSnapshot {
  practitioners: PractitionerProfileRecord[];
  organizations: OrganizationProfileRecord[];
  auditEvents: AuditTrailEventRecord[];
  documents: VaultDocumentRecord[];
  staffUsers: StaffUserRecord[];
  salesforceSettings: SalesforceSettingsRecord;
  syncHistory: SyncDispatchHistoryItem[];
  lastCatalogSyncLabel: string | null;
}

type StoreListener = () => void;

const listeners = new Set<StoreListener>();

function createInitialSnapshot(): ProfileStoreSnapshot {
  return {
    practitioners: [...SEED_PRACTITIONERS],
    organizations: [...SEED_ORGANIZATIONS],
    auditEvents: [...SEED_AUDIT_EVENTS],
    documents: [...SEED_VAULT_DOCUMENTS],
    staffUsers: [...SEED_STAFF_USERS],
    salesforceSettings: { ...DEFAULT_SALESFORCE_SETTINGS },
    syncHistory: [...SEED_SYNC_HISTORY],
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
        documents: Array.isArray(parsed.documents)
          ? parsed.documents
          : [...SEED_VAULT_DOCUMENTS],
        staffUsers: Array.isArray(parsed.staffUsers)
          ? parsed.staffUsers
          : [...SEED_STAFF_USERS],
        salesforceSettings: parsed.salesforceSettings
          ? { ...DEFAULT_SALESFORCE_SETTINGS, ...parsed.salesforceSettings }
          : { ...DEFAULT_SALESFORCE_SETTINGS },
        syncHistory: Array.isArray(parsed.syncHistory)
          ? parsed.syncHistory
          : [...SEED_SYNC_HISTORY],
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
      salesforceSettings: {
        ...currentSnapshot.salesforceSettings,
        lastServiceCatalogSyncLabel: `Today, ${new Date().toLocaleTimeString([], {
          hour: '2-digit',
          minute: '2-digit',
        })}`,
      },
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  registerStaffUser(
    fullName: string,
    email: string,
    password: string,
  ): StaffUserRecord {
    const trimmedName = fullName.trim();
    const normalizedEmail = email.trim().toLowerCase();
    const existing = currentSnapshot.staffUsers.find(
      (userItem) => userItem.email.toLowerCase() === normalizedEmail,
    );
    if (existing) {
      return existing;
    }

    const nameParts = trimmedName.split(/\s+/).filter(Boolean);
    const initials =
      nameParts.length >= 2
        ? `${nameParts[0]?.charAt(0) ?? 'U'}${nameParts[1]?.charAt(0) ?? 'S'}`.toUpperCase()
        : trimmedName.slice(0, 2).toUpperCase() || 'US';

    const newUser: StaffUserRecord = {
      id: `usr-${Date.now()}`,
      fullName: trimmedName,
      initials,
      email: normalizedEmail,
      password,
      department: 'Self-Registered User',
      role: USER_ROLE.READ_ONLY_VIEWER,
      lastActiveLabel: 'Active now',
      isActive: true,
    };

    const auditEntry = createAuditRecord(
      {
        actorName: trimmedName,
        actorRole: USER_ROLE.READ_ONLY_VIEWER,
        actionType: AUDIT_ACTION_TYPE.CREATE,
        entityType: 'System',
        entityId: newUser.id,
        entityLabel: trimmedName,
        summary: `New user ${trimmedName} (${normalizedEmail}) registered with Read-Only Viewer role`,
        dotTone: 'tertiary',
      },
      'Account Registration',
    );

    commitSnapshot({
      ...currentSnapshot,
      staffUsers: [newUser, ...currentSnapshot.staffUsers],
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });

    return newUser;
  },

  findStaffUserByEmail(email: string): StaffUserRecord | undefined {
    const normalizedEmail = email.trim().toLowerCase();
    return currentSnapshot.staffUsers.find(
      (userItem) => userItem.email.toLowerCase() === normalizedEmail,
    );
  },

  updateStaffUserRole(
    userId: string,
    nextRole: UserRole,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.staffUsers.find((u) => u.id === userId);
    if (!target) {
      return;
    }

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.UPDATE,
        entityType: 'System',
        entityId: userId,
        entityLabel: target.fullName,
        summary: `${actorName} changed role for ${target.fullName} from ${target.role} to ${nextRole}`,
        dotTone: 'primary',
      },
      'RBAC Update',
    );

    commitSnapshot({
      ...currentSnapshot,
      staffUsers: currentSnapshot.staffUsers.map((u) =>
        u.id === userId ? { ...u, role: nextRole } : u,
      ),
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  toggleStaffUserStatus(
    userId: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.staffUsers.find((u) => u.id === userId);
    if (!target) {
      return;
    }

    const nextActive = !target.isActive;
    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.UPDATE,
        entityType: 'System',
        entityId: userId,
        entityLabel: target.fullName,
        summary: `${actorName} ${nextActive ? 'reactivated' : 'suspended'} account for ${target.fullName}`,
        dotTone: nextActive ? 'success' : 'warning',
      },
      'User Status',
    );

    commitSnapshot({
      ...currentSnapshot,
      staffUsers: currentSnapshot.staffUsers.map((u) =>
        u.id === userId ? { ...u, isActive: nextActive } : u,
      ),
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  inviteStaffUser(
    fullName: string,
    email: string,
    department: string,
    role: UserRole,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const trimmedName = fullName.trim();
    const parts = trimmedName.split(/\s+/).filter(Boolean);
    const initials =
      parts.length >= 2
        ? `${parts[0]?.charAt(0) ?? 'U'}${parts[1]?.charAt(0) ?? 'S'}`.toUpperCase()
        : trimmedName.slice(0, 2).toUpperCase() || 'US';

    const invited: StaffUserRecord = {
      id: `usr-${Date.now()}`,
      fullName: trimmedName,
      initials,
      email: email.trim().toLowerCase(),
      department: department.trim() || 'Credentialing Operations',
      role,
      lastActiveLabel: 'Invited just now',
      isActive: true,
    };

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.CREATE,
        entityType: 'System',
        entityId: invited.id,
        entityLabel: invited.fullName,
        summary: `${actorName} invited ${invited.fullName} as ${role}`,
        dotTone: 'tertiary',
      },
      'User Invite',
    );

    commitSnapshot({
      ...currentSnapshot,
      staffUsers: [invited, ...currentSnapshot.staffUsers],
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  uploadOrReplaceVaultDocument(
    payload: {
      replaceDocumentId?: string;
      fileName: string;
      sizeBytes: number;
      ucDocumentType: string;
      category: VaultDocCategory;
      ownerEntityType: EntityType;
      ownerEntityId: string;
      ownerEntityName: string;
      expirationDate: string;
      statusLabel?: string;
    },
    actorName: string,
    actorRole: UserRole,
  ): { movedOwnerToAmendment: boolean } {
    const newId = `doc-vault-${Date.now()}`;
    const today = new Date().toISOString().slice(0, 10);
    const exp = payload.expirationDate;

    let risk: VaultDocumentRecord['expirationRisk'] = EXPIRATION_RISK.NONE;
    let statusLabel = payload.statusLabel || 'Active';
    if (statusLabel === 'Expired') {
      risk = EXPIRATION_RISK.EXPIRED;
    } else if (exp) {
      const diffDays = Math.ceil(
        (new Date(exp).getTime() - new Date(today).getTime()) / 86_400_000,
      );
      if (diffDays <= 0) {
        risk = EXPIRATION_RISK.EXPIRED;
        statusLabel = 'Expired';
      } else if (diffDays <= 30) {
        risk = EXPIRATION_RISK.WITHIN_30D;
        statusLabel = `Expiring in ${diffDays}d`;
      } else if (diffDays <= 60) {
        risk = EXPIRATION_RISK.WITHIN_60D;
        statusLabel = `Expiring in ${diffDays}d`;
      } else if (diffDays <= 90) {
        risk = EXPIRATION_RISK.WITHIN_90D;
        statusLabel = `Expiring in ${diffDays}d`;
      }
    }

    const newDoc: VaultDocumentRecord = {
      id: newId,
      fileName: payload.fileName,
      sizeBytes: payload.sizeBytes,
      sha256Short: `${Math.random().toString(16).slice(2, 6)}...${Math.random().toString(16).slice(2, 6)}`,
      ucDocumentType: payload.ucDocumentType,
      category: payload.category,
      ownerEntityType: payload.ownerEntityType,
      ownerEntityId: payload.ownerEntityId,
      ownerEntityName: payload.ownerEntityName,
      expirationDate: exp,
      expirationRisk: risk,
      statusLabel,
      sfSyncState: VAULT_SF_SYNC_STATE.PENDING,
      isSuperseded: false,
      base64Hydrated: true,
      uploadedAtIso: new Date().toISOString(),
    };

    const nextDocs = currentSnapshot.documents.map((doc) =>
      payload.replaceDocumentId && doc.id === payload.replaceDocumentId
        ? {
            ...doc,
            isSuperseded: true,
            supersededById: newId,
            sfSyncState: VAULT_SF_SYNC_STATE.SUPERSEDED,
          }
        : doc,
    );

    let movedOwnerToAmendment = false;
    let nextPractitioners = currentSnapshot.practitioners;
    let nextOrganizations = currentSnapshot.organizations;

    if (payload.replaceDocumentId) {
      if (payload.ownerEntityType === ENTITY_TYPE.PRACTITIONER) {
        nextPractitioners = currentSnapshot.practitioners.map((p) => {
          if (
            p.id === payload.ownerEntityId &&
            p.profileStatus === PROFILE_STATUS.PUBLISHED
          ) {
            movedOwnerToAmendment = true;
            return {
              ...p,
              profileStatus: PROFILE_STATUS.AMENDMENT_DRAFT,
              syncStatus: SYNC_STATUS.NOT_SYNCED,
              updatedAgoLabel: 'Just now',
            };
          }
          return p;
        });
      } else if (payload.ownerEntityType === ENTITY_TYPE.ORGANIZATION) {
        nextOrganizations = currentSnapshot.organizations.map((o) => {
          if (
            o.id === payload.ownerEntityId &&
            o.profileStatus === PROFILE_STATUS.PUBLISHED
          ) {
            movedOwnerToAmendment = true;
            return {
              ...o,
              profileStatus: PROFILE_STATUS.AMENDMENT_DRAFT,
              syncStatus: SYNC_STATUS.NOT_SYNCED,
              updatedAgoLabel: 'Just now',
            };
          }
          return o;
        });
      }
    }

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.UPDATE,
        entityType: payload.ownerEntityType,
        entityId: payload.ownerEntityId,
        entityLabel: payload.ownerEntityName,
        summary: `${actorName} ${payload.replaceDocumentId ? 'DocumentReplaced' : 'uploaded'} ${payload.ucDocumentType} (${payload.fileName})${movedOwnerToAmendment ? ' — Profile moved to Amendment Draft' : ''}`,
        dotTone: 'primary',
      },
      'Document Vault',
    );

    commitSnapshot({
      ...currentSnapshot,
      practitioners: nextPractitioners,
      organizations: nextOrganizations,
      documents: [newDoc, ...nextDocs],
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });

    return { movedOwnerToAmendment };
  },

  archiveVaultDocument(
    docId: string,
    reason: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.documents.find((doc) => doc.id === docId);
    if (!target) {
      return;
    }

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.DELETE,
        entityType: target.ownerEntityType,
        entityId: target.ownerEntityId,
        entityLabel: target.ownerEntityName,
        summary: `${actorName} archived document ${target.fileName} (${target.ucDocumentType}). Reason: ${reason}`,
        dotTone: 'error',
      },
      'Document Vault Archive',
    );

    commitSnapshot({
      ...currentSnapshot,
      documents: currentSnapshot.documents.filter((doc) => doc.id !== docId),
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  updateVaultDocumentMetadata(
    docId: string,
    expirationDate: string,
    statusLabel: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const target = currentSnapshot.documents.find((doc) => doc.id === docId);
    if (!target) {
      return;
    }

    const nextDocs = currentSnapshot.documents.map((doc) =>
      doc.id === docId
        ? {
            ...doc,
            expirationDate,
            statusLabel,
            expirationRisk:
              statusLabel === 'Expired'
                ? EXPIRATION_RISK.EXPIRED
                : EXPIRATION_RISK.NONE,
          }
        : doc,
    );

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.UPDATE,
        entityType: target.ownerEntityType,
        entityId: target.ownerEntityId,
        entityLabel: target.ownerEntityName,
        summary: `${actorName} updated expiration metadata on ${target.fileName} (${expirationDate || 'No Expiration'})`,
        dotTone: 'primary',
      },
      'Document Metadata',
    );

    commitSnapshot({
      ...currentSnapshot,
      documents: nextDocs,
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  dispatchProfileToSalesforce(
    entityType: EntityType,
    entityId: string,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const sfId =
      entityType === ENTITY_TYPE.PRACTITIONER
        ? `a20BZ000001sPr${Math.floor(10 + Math.random() * 89)}AU`
        : `a20BZ000001sOg${Math.floor(10 + Math.random() * 89)}AU`;

    const dispatchTierLabel =
      entityType === ENTITY_TYPE.ORGANIZATION
        ? 'Tier 3 Composite Graph'
        : 'Tier 1 Composite';

    let entityName = entityId;
    let nextPractitioners = currentSnapshot.practitioners;
    let nextOrganizations = currentSnapshot.organizations;

    if (entityType === ENTITY_TYPE.PRACTITIONER) {
      const target = currentSnapshot.practitioners.find((p) => p.id === entityId);
      if (target) {
        entityName = target.fullName;
        nextPractitioners = currentSnapshot.practitioners.map((p) =>
          p.id === entityId
            ? {
                ...p,
                profileStatus: PROFILE_STATUS.PUBLISHED,
                syncStatus: SYNC_STATUS.SYNCED,
                salesforceProfileId: p.salesforceProfileId || sfId,
                lastSyncedLabel: 'Synced • Just now',
                updatedAgoLabel: 'Just now',
              }
            : p,
        );
      }
    } else {
      const target = currentSnapshot.organizations.find((o) => o.id === entityId);
      if (target) {
        entityName = target.organizationName;
        nextOrganizations = currentSnapshot.organizations.map((o) =>
          o.id === entityId
            ? {
                ...o,
                profileStatus: PROFILE_STATUS.PUBLISHED,
                syncStatus: SYNC_STATUS.SYNCED,
                salesforceProfileId: o.salesforceProfileId || sfId,
                lastSyncedLabel: 'Synced • Just now',
                updatedAgoLabel: 'Just now',
              }
            : o,
        );
      }
    }

    const historyItem: SyncDispatchHistoryItem = {
      id: `sync-hist-${Date.now()}`,
      entityType,
      entityId,
      entityName,
      salesforceProfileId: sfId,
      dispatchTierLabel,
      outcomeLabel: `200 OK • ${dispatchTierLabel}`,
      isSuccess: true,
      dispatchedAtLabel: 'Just now',
    };

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.SALESFORCE_PUSH,
        entityType,
        entityId,
        entityLabel: entityName,
        summary: `${actorName} dispatched ${entityName} to MDHHS Salesforce (${dispatchTierLabel})`,
        dotTone: 'success',
      },
      'Composite 200 OK',
    );

    commitSnapshot({
      ...currentSnapshot,
      practitioners: nextPractitioners,
      organizations: nextOrganizations,
      syncHistory: [historyItem, ...currentSnapshot.syncHistory],
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  saveSalesforceSettings(
    nextSettings: SalesforceSettingsRecord,
    actorName: string,
    actorRole: UserRole,
  ): void {
    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.UPDATE,
        entityType: 'System',
        entityId: 'SalesforceConfig',
        entityLabel: 'Salesforce Integration Settings',
        summary: `${actorName} saved Salesforce environment configuration (${nextSettings.activeEnvironment.toUpperCase()})`,
        dotTone: 'primary',
      },
      'SF Settings',
    );

    commitSnapshot({
      ...currentSnapshot,
      salesforceSettings: nextSettings,
      auditEvents: [auditEntry, ...currentSnapshot.auditEvents],
    });
  },

  syncAccountSitesCatalog(actorName: string, actorRole: UserRole): void {
    const syncTime = new Date().toLocaleTimeString([], {
      hour: '2-digit',
      minute: '2-digit',
    });

    const auditEntry = createAuditRecord(
      {
        actorName,
        actorRole,
        actionType: AUDIT_ACTION_TYPE.CATALOG_SYNC,
        entityType: 'System',
        entityId: 'Account_Site__c',
        entityLabel: 'RecordTypes & Account Sites',
        summary: `${actorName} synchronized Salesforce RecordTypes & 128 Account_Site__c records`,
        dotTone: 'tertiary',
      },
      'RecordType Sync',
    );

    commitSnapshot({
      ...currentSnapshot,
      salesforceSettings: {
        ...currentSnapshot.salesforceSettings,
        lastAccountSitesSyncLabel: `Today, ${syncTime}`,
      },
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
