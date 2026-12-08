import { useFormContext, useWatch } from 'react-hook-form';
import { Award, FileCheck2, ShieldAlert } from 'lucide-react';
import {
  ConditionalPanel,
  FormDatePicker,
  FormInput,
  FormSelect,
  PdfDropzone,
  StatusBadge,
  deriveDocumentStatus,
} from '../../../components/ui';
import { ORG_ACCREDITING_BODY_OPTIONS } from '../../../constants/organizationCatalogs';
import {
  BADGE_VARIANT,
  CONDITIONAL_PANEL_TONE,
  DOCUMENT_STATUS,
} from '../../../types/constants';
import { LICENSE_STATUS_OPTION } from '../../practitioners/wizard/practitionerSchema';
import type { OrganizationWizardFormValues } from './organizationSchema';

interface OrgDocumentCardSpec {
  slotKey:
    | 'w9Document'
    | 'disclosureFormDocument'
    | 'professionalLiabilityDocument'
    | 'commercialLiabilityDocument'
    | 'workersCompDocument';
  title: string;
  helperText: string;
  required: boolean;
}

const CORE_ORG_DOCUMENT_CARDS: readonly OrgDocumentCardSpec[] = [
  {
    slotKey: 'w9Document',
    title: 'IRS Form W-9',
    helperText:
      'Signed W-9 matching Legal Organization Name and 9-digit EIN.',
    required: true,
  },
  {
    slotKey: 'disclosureFormDocument',
    title: 'Ownership & Control Disclosure Form',
    helperText:
      'Signed MDHHS Organizational Ownership & Managing Employee Disclosure packet.',
    required: true,
  },
  {
    slotKey: 'professionalLiabilityDocument',
    title: 'Professional Liability Insurance Certificate (COI)',
    helperText:
      'Minimum $1M/$3M institutional coverage naming Region 4 PIHP as certificate holder.',
    required: true,
  },
  {
    slotKey: 'commercialLiabilityDocument',
    title: 'Commercial General Liability Certificate',
    helperText:
      'Current general premises liability policy covering all active service sites.',
    required: true,
  },
  {
    slotKey: 'workersCompDocument',
    title: 'Workers’ Compensation Insurance Certificate',
    helperText:
      'Active Michigan statutory Workers’ Compensation coverage certificate.',
    required: true,
  },
];

export function Step3AccreditationDocs() {
  const {
    register,
    control,
    setValue,
    formState: { errors },
  } = useFormContext<OrganizationWizardFormValues>();

  const isAccredited = useWatch({ control, name: 'isAccredited' });
  const accreditingBody = useWatch({ control, name: 'accreditingBody' });
  const proofOfAccreditationAttached = useWatch({
    control,
    name: 'proofOfAccreditationAttached',
  });
  const proofExpirationDate = useWatch({
    control,
    name: 'proofExpirationDate',
  });
  const proofPdf = useWatch({ control, name: 'proofPdf' });

  const w9Document = useWatch({ control, name: 'w9Document' });
  const disclosureFormDocument = useWatch({
    control,
    name: 'disclosureFormDocument',
  });
  const professionalLiabilityDocument = useWatch({
    control,
    name: 'professionalLiabilityDocument',
  });
  const commercialLiabilityDocument = useWatch({
    control,
    name: 'commercialLiabilityDocument',
  });
  const workersCompDocument = useWatch({
    control,
    name: 'workersCompDocument',
  });
  const cyberLiabilityApplicable = useWatch({
    control,
    name: 'cyberLiabilityApplicable',
  });
  const cyberLiabilityDocument = useWatch({
    control,
    name: 'cyberLiabilityDocument',
  });

  const documentSlotValues = {
    w9Document,
    disclosureFormDocument,
    professionalLiabilityDocument,
    commercialLiabilityDocument,
    workersCompDocument,
  } as const;

  const showOtherAccreditingBody =
    Boolean(isAccredited) && accreditingBody === 'Other';

  return (
    <div className="space-y-4">
      {/* Accreditation Master Toggle Card */}
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex flex-wrap items-start justify-between gap-3 border-b border-border-subtle pb-3">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-primary-subtle text-on-primary-subtle">
              <Award className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="font-headline text-headline-lg text-on-surface">
                National Accreditation Details
              </h2>
              <p className="font-body text-body-sm text-on-surface-muted">
                Master toggle is synchronized with Step 1 (&ldquo;Is the
                organization accredited?&rdquo;).
              </p>
            </div>
          </div>
          <StatusBadge
            variant={
              isAccredited ? BADGE_VARIANT.VERIFIED : BADGE_VARIANT.NEUTRAL
            }
            label={isAccredited ? 'Accredited' : 'Non-Accredited'}
          />
        </div>

        <label className="flex cursor-pointer items-center justify-between rounded-lg border border-border-subtle bg-surface-subtle px-4 py-3 hover:border-border">
          <div>
            <p className="font-body text-body-sm font-semibold text-on-surface">
              Organization holds active National / State Accreditation
            </p>
            <p className="font-body text-label-sm text-on-surface-muted">
              Turn OFF to collapse accreditation fields if the organization is
              not accredited.
            </p>
          </div>
          <input
            type="checkbox"
            className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
            {...register('isAccredited')}
          />
        </label>

        {!isAccredited ? (
          <div className="rounded-lg border border-dashed border-border bg-surface-subtle px-4 py-3 font-body text-body-sm text-on-surface-muted">
            Accreditation fields are hidden because the organization is marked as
            non-accredited.
          </div>
        ) : (
          <ConditionalPanel
            isVisible
            tone={CONDITIONAL_PANEL_TONE.INFO}
            title="Accreditation Survey & Certificate Dates"
          >
            <div className="space-y-4">
              <div className="grid grid-cols-1 gap-3.5 md:grid-cols-2 lg:grid-cols-4">
                <FormSelect
                  label="Accrediting Body"
                  required
                  options={ORG_ACCREDITING_BODY_OPTIONS}
                  placeholder="Select accrediting body..."
                  errorMessage={errors.accreditingBody?.message}
                  {...register('accreditingBody')}
                />

                <FormDatePicker
                  label="Last On-Site Survey Date"
                  required
                  placeholder="YYYY-MM-DD"
                  errorMessage={errors.lastSurveyDate?.message}
                  {...register('lastSurveyDate')}
                />

                <FormDatePicker
                  label="Accreditation Start Date"
                  required
                  placeholder="YYYY-MM-DD"
                  errorMessage={errors.accreditationStartDate?.message}
                  {...register('accreditationStartDate')}
                />

                <FormDatePicker
                  label="Accreditation End Date"
                  required
                  placeholder="YYYY-MM-DD"
                  errorMessage={errors.accreditationEndDate?.message}
                  {...register('accreditationEndDate')}
                />
              </div>

              <ConditionalPanel
                isVisible={showOtherAccreditingBody}
                tone={CONDITIONAL_PANEL_TONE.INFO}
                title="Specify Other Accrediting Body"
              >
                <FormInput
                  label="Other Accrediting Organization"
                  required
                  placeholder="Enter full accrediting organization name..."
                  errorMessage={errors.otherAccreditingBody?.message}
                  {...register('otherAccreditingBody')}
                />
              </ConditionalPanel>

              <div className="border-t border-border-subtle pt-4">
                <label className="flex cursor-pointer items-center gap-2.5 font-body text-body-sm font-semibold text-on-surface">
                  <input
                    type="checkbox"
                    className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
                    {...register('proofOfAccreditationAttached')}
                  />
                  Proof of Accreditation Certificate Attached
                </label>

                <ConditionalPanel
                  isVisible={Boolean(proofOfAccreditationAttached)}
                  tone={CONDITIONAL_PANEL_TONE.INFO}
                  title="Accreditation Certificate Upload"
                  className="mt-3"
                >
                  <PdfDropzone
                    label="Proof of Accreditation Certificate (PDF)"
                    required
                    attachedFile={proofPdf}
                    expirationDate={proofExpirationDate}
                    onFileSelect={(nextFile) =>
                      setValue('proofPdf', nextFile, {
                        shouldDirty: true,
                        shouldValidate: true,
                      })
                    }
                    onFileRemove={() =>
                      setValue('proofPdf', null, {
                        shouldDirty: true,
                        shouldValidate: true,
                      })
                    }
                    onExpirationDateChange={(nextDate) => {
                      setValue('proofExpirationDate', nextDate, {
                        shouldDirty: true,
                        shouldValidate: true,
                      });
                      const derived = deriveDocumentStatus(proofPdf, nextDate);
                      setValue(
                        'proofStatus',
                        derived === DOCUMENT_STATUS.EXPIRED
                          ? LICENSE_STATUS_OPTION.EXPIRED
                          : LICENSE_STATUS_OPTION.ACTIVE,
                        { shouldDirty: true },
                      );
                    }}
                    errorMessage={
                      errors.proofPdf?.message ??
                      errors.proofExpirationDate?.message
                    }
                  />
                </ConditionalPanel>
              </div>
            </div>
          </ConditionalPanel>
        )}
      </div>

      {/* 6 Structured Organization Document Cards */}
      <div className="rounded-lg border border-border-subtle bg-surface p-4 xl:p-5 space-y-4">
        <div className="flex items-start gap-3 border-b border-border-subtle pb-3">
          <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-psv-subtle text-on-psv-subtle">
            <FileCheck2 className="h-5 w-5" aria-hidden="true" />
          </div>
          <div>
            <h2 className="font-headline text-headline-lg text-on-surface">
              Required Organization Compliance &amp; Liability Documents
            </h2>
            <p className="font-body text-body-sm text-on-surface-muted">
              Upload valid PDF packets and expiration dates for all mandatory
              documents. Cyber Liability applies conditionally to telehealth or
              electronic EHR providers.
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          {CORE_ORG_DOCUMENT_CARDS.map((cardSpec) => {
            const slotValue = documentSlotValues[cardSpec.slotKey];
            const slotError = errors[cardSpec.slotKey];
            const errorText =
              slotError?.pdfDocument?.message ??
              slotError?.expirationDate?.message;

            return (
              <div
                key={cardSpec.slotKey}
                className="rounded-lg border border-border-subtle bg-surface-subtle p-4"
              >
                <PdfDropzone
                  label={cardSpec.title}
                  helperText={cardSpec.helperText}
                  required={cardSpec.required}
                  attachedFile={slotValue?.pdfDocument ?? null}
                  expirationDate={slotValue?.expirationDate ?? ''}
                  onFileSelect={(nextFile) =>
                    setValue(`${cardSpec.slotKey}.pdfDocument`, nextFile, {
                      shouldDirty: true,
                      shouldValidate: true,
                    })
                  }
                  onFileRemove={() =>
                    setValue(`${cardSpec.slotKey}.pdfDocument`, null, {
                      shouldDirty: true,
                      shouldValidate: true,
                    })
                  }
                  onExpirationDateChange={(nextDate) => {
                    setValue(`${cardSpec.slotKey}.expirationDate`, nextDate, {
                      shouldDirty: true,
                      shouldValidate: true,
                    });
                    const derived = deriveDocumentStatus(
                      slotValue?.pdfDocument ?? null,
                      nextDate,
                    );
                    setValue(
                      `${cardSpec.slotKey}.status`,
                      derived === DOCUMENT_STATUS.EXPIRED
                        ? LICENSE_STATUS_OPTION.EXPIRED
                        : LICENSE_STATUS_OPTION.ACTIVE,
                      { shouldDirty: true },
                    );
                  }}
                  errorMessage={errorText}
                />
              </div>
            );
          })}

          {/* Conditional 6th Card: Cyber Liability */}
          <div className="rounded-lg border border-border-subtle bg-surface-subtle p-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-start gap-2.5">
                <ShieldAlert
                  className="mt-0.5 h-5 w-5 text-tertiary"
                  aria-hidden="true"
                />
                <div>
                  <h3 className="font-body text-body-md font-semibold text-on-surface">
                    6. Cyber Liability / HIPAA Breach Insurance (Conditional)
                  </h3>
                  <p className="font-body text-label-sm text-on-surface-muted">
                    Toggle applicable if the organization stores electronic PHI
                    or bills Region 4 via telehealth/clearinghouse.
                  </p>
                </div>
              </div>

              <label className="flex cursor-pointer items-center gap-2 rounded-lg border border-border bg-surface px-3 py-1.5 font-label text-label-md text-on-surface">
                <input
                  type="checkbox"
                  className="h-4 w-4 rounded border-border text-primary focus:ring-primary"
                  {...register('cyberLiabilityApplicable')}
                />
                Applicable to Organization
              </label>
            </div>

            <ConditionalPanel
              isVisible={Boolean(cyberLiabilityApplicable)}
              tone={CONDITIONAL_PANEL_TONE.INFO}
              title="Cyber Liability Certificate Upload"
              className="mt-3"
            >
              <PdfDropzone
                label="Cyber Liability Certificate of Insurance (PDF)"
                required
                attachedFile={cyberLiabilityDocument?.pdfDocument ?? null}
                expirationDate={cyberLiabilityDocument?.expirationDate ?? ''}
                onFileSelect={(nextFile) =>
                  setValue('cyberLiabilityDocument.pdfDocument', nextFile, {
                    shouldDirty: true,
                    shouldValidate: true,
                  })
                }
                onFileRemove={() =>
                  setValue('cyberLiabilityDocument.pdfDocument', null, {
                    shouldDirty: true,
                    shouldValidate: true,
                  })
                }
                onExpirationDateChange={(nextDate) => {
                  setValue('cyberLiabilityDocument.expirationDate', nextDate, {
                    shouldDirty: true,
                    shouldValidate: true,
                  });
                  const derived = deriveDocumentStatus(
                    cyberLiabilityDocument?.pdfDocument ?? null,
                    nextDate,
                  );
                  setValue(
                    'cyberLiabilityDocument.status',
                    derived === DOCUMENT_STATUS.EXPIRED
                      ? LICENSE_STATUS_OPTION.EXPIRED
                      : LICENSE_STATUS_OPTION.ACTIVE,
                    { shouldDirty: true },
                  );
                }}
                errorMessage={
                  errors.cyberLiabilityDocument?.pdfDocument?.message ??
                  errors.cyberLiabilityDocument?.expirationDate?.message
                }
              />
            </ConditionalPanel>
          </div>
        </div>
      </div>
    </div>
  );
}
