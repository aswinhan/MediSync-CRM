import {
  Clock,
  Headphones,
  Lock,
  ShieldCheck,
} from 'lucide-react';
import { SlideOverDrawer, StatusBadge } from '../ui';
import { BADGE_VARIANT } from '../../types/constants';

export interface MdHhsGuidelinesDrawerProps {
  isOpen: boolean;
  onClose: () => void;
}

export function MdHhsGuidelinesDrawer({
  isOpen,
  onClose,
}: MdHhsGuidelinesDrawerProps) {
  return (
    <SlideOverDrawer
      isOpen={isOpen}
      onClose={onClose}
      title="MDHHS Compliance Guidelines"
      widthClassName="w-[440px]"
      headerBadge={
        <StatusBadge
          variant={BADGE_VARIANT.PSV}
          label="v59.0 Rules"
          icon={<ShieldCheck className="h-3 w-3" aria-hidden="true" />}
        />
      }
    >
      <div className="flex flex-col gap-md">
        {/* Card 1: Validity & Expiration Windows */}
        <section className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col gap-xs">
          <div className="flex items-center gap-xs text-primary font-headline text-headline-md">
            <Clock className="h-4 w-4 shrink-0" aria-hidden="true" />
            <h3>1. Validity &amp; Expiration Windows</h3>
          </div>
          <ul className="list-disc pl-5 flex flex-col gap-1 text-body-sm text-on-surface-muted">
            <li>
              <strong className="text-on-surface">180-Day Attestation:</strong>{' '}
              Signed organizational/practitioner attestations expire 180 days from signature.
            </li>
            <li>
              <strong className="text-on-surface">6-Month PSV Cycle:</strong>{' '}
              Primary Source Verification completion and 180-day subscription deadlines are tracked continuously.
            </li>
            <li>
              <strong className="text-on-surface">90 / 60 / 30-Day Alerts:</strong>{' '}
              Automated renewal warnings trigger at 90, 60, and 30 days prior to document or license expiration.
            </li>
          </ul>
        </section>

        {/* Card 2: Practitioner & Organization PSV Rules */}
        <section className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col gap-xs">
          <div className="flex items-center gap-xs text-tertiary font-headline text-headline-md">
            <ShieldCheck className="h-4 w-4 shrink-0" aria-hidden="true" />
            <h3>2. Practitioner &amp; Organization PSV Rules</h3>
          </div>
          <div className="flex flex-col gap-xs text-body-sm text-on-surface-muted">
            <p>
              <strong className="text-on-surface">Practitioner Mandatory Checks:</strong>{' '}
              1-of-2 Background Checks (ICHAT or Workforce), 1-of-6 Education/LARA/Transcript/ECFMG/AMA/AOA verifications, and 5-of-5 Registry Checks (MDHHS Sanctioned Provider, OIG, SAM.gov, MI PSOR, NSOR) with PDFs.
            </p>
            <p>
              <strong className="text-on-surface">Organization Mandatory Checks:</strong>{' '}
              3-of-3 Sanctions Checks (MDHHS Sanctioned Provider, OIG, SAM.gov) plus On-Site Quality Assessment verification.
            </p>
          </div>
        </section>

        {/* Card 3: MDHHS Edit-Lock & 30-Day Appeal Rules */}
        <section className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col gap-xs">
          <div className="flex items-center gap-xs text-warning font-headline text-headline-md">
            <Lock className="h-4 w-4 shrink-0" aria-hidden="true" />
            <h3>3. Edit-Lock &amp; 30-Day Appeal Rules</h3>
          </div>
          <p className="text-body-sm text-on-surface-muted">
            When Salesforce <code className="mono-id text-on-surface">Application_Status__c</code> is{' '}
            <strong className="text-on-surface">Pending Provider Edits</strong> or{' '}
            <strong className="text-on-surface">Edits Pending Approval</strong>, CVO and PSV endpoints enforce read-only lock (<code className="mono-id">423 Locked</code>). Providers retain a{' '}
            <strong className="text-on-surface">30-day appeal window</strong> for adverse credentialing determinations.
          </p>
        </section>

        {/* Card 4: MIECC Support & SLA Targets */}
        <section className="rounded-lg border border-border-subtle bg-surface-input p-md flex flex-col gap-xs">
          <div className="flex items-center gap-xs text-success font-headline text-headline-md">
            <Headphones className="h-4 w-4 shrink-0" aria-hidden="true" />
            <h3>4. MIECC Support &amp; SLA Targets</h3>
          </div>
          <div className="flex flex-col gap-1 text-body-sm text-on-surface-muted">
            <p>
              <strong className="text-on-surface">Phone:</strong>{' '}
              <span className="tabular-nums text-on-surface">517-241-9700</span>
            </p>
            <p>
              <strong className="text-on-surface">Email:</strong>{' '}
              <a
                href="mailto:MDHHS-BH-CRM@michigan.gov"
                className="text-primary hover:underline"
              >
                MDHHS-BH-CRM@michigan.gov
              </a>
            </p>
            <p>
              <strong className="text-on-surface">SLA Targets:</strong>{' '}
              High Priority &lt; 4 business hours • Medium Priority &lt; 24 business hours.
            </p>
          </div>
        </section>
      </div>
    </SlideOverDrawer>
  );
}
