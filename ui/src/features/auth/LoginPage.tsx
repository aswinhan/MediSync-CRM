import {
  useRef,
  useState,
  type ClipboardEvent,
  type FormEvent,
  type KeyboardEvent,
} from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import {
  AlertCircle,
  Check,
  Eye,
  EyeOff,
  KeyRound,
  Shield,
  ShieldCheck,
  Smartphone,
} from 'lucide-react';
import { Button } from '../../components/ui';
import { BUTTON_VARIANT, ROUTE_PATH } from '../../types/constants';
import { useAuth } from './authContextStore';

const AUTH_VIEW_MODE = {
  CREDENTIALS: 'credentials',
  MFA: 'mfa',
} as const;

type AuthViewMode = (typeof AUTH_VIEW_MODE)[keyof typeof AUTH_VIEW_MODE];

interface LocationRedirectState {
  from?: string;
}

const DEFAULT_MFA_DIGITS: readonly string[] = ['4', '8', '2', '9', '1', '6'];

export function LoginPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const {
    pendingMfaChallenge,
    startCredentialsSignIn,
    verifyMfaCode,
    cancelMfaChallenge,
    signInWithPasskey,
    signInWithEnterpriseSso,
  } = useAuth();

  const redirectState = location.state as LocationRedirectState | null;
  const destinationPath =
    redirectState?.from && redirectState.from !== ROUTE_PATH.LOGIN
      ? redirectState.from
      : ROUTE_PATH.DASHBOARD;

  const [viewMode, setViewMode] = useState<AuthViewMode>(
    pendingMfaChallenge ? AUTH_VIEW_MODE.MFA : AUTH_VIEW_MODE.CREDENTIALS,
  );
  const [workEmail, setWorkEmail] = useState<string>('h.kowalski@mdhhs-cvo.org');
  const [password, setPassword] = useState<string>('MediSync!2026');
  const [showPassword, setShowPassword] = useState<boolean>(false);
  const [rememberDevice, setRememberDevice] = useState<boolean>(false);
  const [authErrorMessage, setAuthErrorMessage] = useState<string>('');
  const [mfaDigits, setMfaDigits] = useState<string[]>([...DEFAULT_MFA_DIGITS]);

  const digitInputRefs = useRef<Array<HTMLInputElement | null>>([]);

  function handleCredentialsSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const result = startCredentialsSignIn(workEmail, password, rememberDevice);
    if (!result.ok) {
      setAuthErrorMessage(result.errorMessage);
      return;
    }
    setAuthErrorMessage('');
    setViewMode(AUTH_VIEW_MODE.MFA);
  }

  function handleMfaSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const combinedCode = mfaDigits.join('');
    const result = verifyMfaCode(combinedCode);
    if (!result.ok) {
      setAuthErrorMessage(result.errorMessage);
      return;
    }
    setAuthErrorMessage('');
    navigate(destinationPath, { replace: true });
  }

  function handleBackToCredentials() {
    cancelMfaChallenge();
    setAuthErrorMessage('');
    setViewMode(AUTH_VIEW_MODE.CREDENTIALS);
  }

  function handleDigitChange(digitIndex: number, rawValue: string) {
    const numericChar = rawValue.replace(/\D/g, '').slice(-1);
    setMfaDigits((previousDigits) => {
      const updatedDigits = [...previousDigits];
      updatedDigits[digitIndex] = numericChar;
      return updatedDigits;
    });
    if (authErrorMessage) {
      setAuthErrorMessage('');
    }
    if (numericChar && digitIndex < 5) {
      digitInputRefs.current[digitIndex + 1]?.focus();
    }
  }

  function handleDigitKeyDown(
    digitIndex: number,
    event: KeyboardEvent<HTMLInputElement>,
  ) {
    if (
      event.key === 'Backspace' &&
      !mfaDigits[digitIndex] &&
      digitIndex > 0
    ) {
      digitInputRefs.current[digitIndex - 1]?.focus();
    }
  }

  function handleDigitsPaste(event: ClipboardEvent<HTMLInputElement>) {
    const pastedDigits = event.clipboardData
      .getData('text')
      .replace(/\D/g, '')
      .slice(0, 6);
    if (pastedDigits.length === 0) {
      return;
    }
    event.preventDefault();
    const nextDigits = Array.from({ length: 6 }, (_unused, slotIndex) => {
      return pastedDigits[slotIndex] ?? '';
    });
    setMfaDigits(nextDigits);
    const focusIndex = Math.min(pastedDigits.length, 5);
    digitInputRefs.current[focusIndex]?.focus();
  }

  function handlePasskeyLogin() {
    signInWithPasskey();
    navigate(destinationPath, { replace: true });
  }

  function handleEnterpriseSsoLogin() {
    signInWithEnterpriseSso();
    navigate(destinationPath, { replace: true });
  }

  return (
    <div className="min-h-screen grid grid-cols-1 lg:grid-cols-2">
      {/* Left Panel: Calm Clinical Brand Panel (50%) */}
      <aside className="bg-primary-subtle clinical-grid-bg border-b lg:border-b-0 lg:border-r border-border-subtle p-xl lg:p-2xl flex flex-col justify-between min-h-[340px] lg:min-h-screen">
        <div className="flex items-center gap-sm">
          <div className="w-[40px] h-[40px] rounded-md bg-primary flex items-center justify-center text-on-primary">
            <ShieldCheck className="h-[22px] w-[22px]" aria-hidden="true" />
          </div>
          <div>
            <span className="font-headline text-headline-md text-on-surface block leading-none">
              MediSync
            </span>
            <span className="font-label text-label-md text-on-primary-subtle">
              Behavioral Health CVO &amp; PSV
            </span>
          </div>
        </div>

        <div className="max-w-[512px] my-xl flex flex-col gap-lg">
          <h1 className="font-headline text-headline-display text-on-surface text-balance">
            Unified Michigan MDHHS Credentialing &amp; PSV Operations
          </h1>

          <ul
            className="flex flex-col gap-md"
            aria-label="Platform security and workflow highlights"
          >
            <li className="flex items-center gap-sm">
              <span className="w-[24px] h-[24px] rounded-full bg-surface border border-border-subtle text-primary flex items-center justify-center shrink-0">
                <Check className="h-4 w-4" aria-hidden="true" />
              </span>
              <span className="font-body text-body-lg text-on-surface">
                Separate Practitioner &amp; Organization CVO/PSV Workspaces
              </span>
            </li>
            <li className="flex items-center gap-sm">
              <span className="w-[24px] h-[24px] rounded-full bg-surface border border-border-subtle text-primary flex items-center justify-center shrink-0">
                <Check className="h-4 w-4" aria-hidden="true" />
              </span>
              <span className="font-body text-body-lg text-on-surface">
                Auto-Saving Section Wizards &amp; Document Vault
              </span>
            </li>
            <li className="flex items-center gap-sm">
              <span className="w-[24px] h-[24px] rounded-full bg-surface border border-border-subtle text-primary flex items-center justify-center shrink-0">
                <Check className="h-4 w-4" aria-hidden="true" />
              </span>
              <span className="font-body text-body-lg text-on-surface">
                On-Demand Salesforce Composite Sync &amp; HIPAA Audit Trail
              </span>
            </li>
          </ul>
        </div>

        <div className="pt-md border-t border-border-subtle/80 flex items-center gap-sm text-on-surface-muted">
          <ShieldCheck
            className="h-4 w-4 text-tertiary shrink-0"
            aria-hidden="true"
          />
          <span className="font-body text-body-sm text-on-surface-muted">
            OAuth 2.0 / OIDC Protected • Role-Based Access Control
          </span>
        </div>
      </aside>

      {/* Right Panel: Centered Sign-In Card on #F8FAFC Canvas (50%) */}
      <main className="bg-neutral p-lg lg:p-2xl flex flex-col items-center justify-center min-h-screen">
        <div className="w-full max-w-[440px] flex flex-col gap-md">
          <section
            aria-label="Enterprise Sign-In"
            className="w-full bg-surface border border-border-subtle rounded-lg p-xl flex flex-col gap-lg"
          >
            <header className="flex flex-col gap-xs">
              <h2 className="font-headline text-headline-lg text-on-surface">
                Sign in to MediSync
              </h2>
              <p className="font-body text-body-md text-on-surface-muted">
                Enter your enterprise credentials or continue with SSO
              </p>
            </header>

            {authErrorMessage && (
              <div
                role="alert"
                className="rounded-md bg-error-subtle border border-border-subtle border-l-[3px] border-l-error p-sm flex items-start gap-sm"
              >
                <AlertCircle
                  className="h-[18px] w-[18px] text-error shrink-0 mt-0.5"
                  aria-hidden="true"
                />
                <div className="flex flex-col">
                  <span className="font-label text-label-md text-on-error-subtle">
                    Authentication failed
                  </span>
                  <span className="font-body text-body-sm text-on-error-subtle">
                    {authErrorMessage}
                  </span>
                </div>
              </div>
            )}

            {viewMode === AUTH_VIEW_MODE.CREDENTIALS ? (
              <form
                onSubmit={handleCredentialsSubmit}
                className="flex flex-col gap-md"
                noValidate
              >
                <label className="flex flex-col gap-xs">
                  <span className="font-label text-label-lg text-on-surface">
                    Work Email
                  </span>
                  <input
                    id="work-email"
                    type="email"
                    autoComplete="email"
                    placeholder="name@organization.com"
                    value={workEmail}
                    onChange={(event) => {
                      setWorkEmail(event.target.value);
                      if (authErrorMessage) {
                        setAuthErrorMessage('');
                      }
                    }}
                    className="h-[40px] px-md rounded-md border border-border bg-surface text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                  />
                </label>

                <div className="flex flex-col gap-xs">
                  <div className="flex items-center justify-between gap-sm">
                    <label
                      htmlFor="work-password"
                      className="font-label text-label-lg text-on-surface"
                    >
                      Password
                    </label>
                    <button
                      type="button"
                      onClick={() =>
                        setAuthErrorMessage(
                          'Password resets are managed by your SOM / MDHHS identity administrator.',
                        )
                      }
                      className="font-label text-label-md text-primary hover:text-primary-hover transition-colors duration-150"
                    >
                      Forgot password?
                    </button>
                  </div>
                  <div className="relative flex items-center">
                    <input
                      id="work-password"
                      type={showPassword ? 'text' : 'password'}
                      autoComplete="current-password"
                      placeholder="Enter your enterprise password"
                      value={password}
                      onChange={(event) => {
                        setPassword(event.target.value);
                        if (authErrorMessage) {
                          setAuthErrorMessage('');
                        }
                      }}
                      className="w-full h-[40px] pl-md pr-xl rounded-md border border-border bg-surface text-body-md text-on-surface placeholder:text-on-surface-muted focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                    />
                    <button
                      type="button"
                      onClick={() => setShowPassword((previous) => !previous)}
                      aria-label={showPassword ? 'Hide password' : 'Show password'}
                      className="absolute right-2 w-[32px] h-[32px] rounded-md text-on-surface-muted hover:text-on-surface hover:bg-surface-subtle flex items-center justify-center transition-colors duration-150"
                    >
                      {showPassword ? (
                        <EyeOff className="h-[18px] w-[18px]" aria-hidden="true" />
                      ) : (
                        <Eye className="h-[18px] w-[18px]" aria-hidden="true" />
                      )}
                    </button>
                  </div>
                </div>

                <label className="flex items-center gap-sm cursor-pointer select-none">
                  <input
                    type="checkbox"
                    checked={rememberDevice}
                    onChange={(event) => setRememberDevice(event.target.checked)}
                    className="w-[16px] h-[16px] rounded-sm border-border text-primary focus:ring-primary"
                  />
                  <span className="font-body text-body-sm text-on-surface-muted">
                    Remember this trusted device (MFA)
                  </span>
                </label>

                <Button
                  type="submit"
                  variant={BUTTON_VARIANT.PRIMARY}
                  className="w-full"
                >
                  Sign In
                </Button>
              </form>
            ) : (
              <form
                onSubmit={handleMfaSubmit}
                className="rounded-md bg-neutral border border-border-subtle border-l-[3px] border-l-primary p-md flex flex-col gap-md"
                noValidate
              >
                <div className="flex items-start justify-between gap-sm">
                  <div>
                    <h3 className="font-headline text-headline-md text-on-surface">
                      Authenticator Verification
                    </h3>
                    <p className="font-body text-body-sm text-on-surface-muted mt-xs">
                      Enter the 6-digit code from your enterprise authenticator app for{' '}
                      <span className="font-label text-on-surface">
                        {pendingMfaChallenge?.email ?? workEmail}
                      </span>
                      .
                    </p>
                  </div>
                  <Smartphone
                    className="h-5 w-5 text-primary shrink-0"
                    aria-hidden="true"
                  />
                </div>

                <div
                  className="grid grid-cols-6 gap-sm"
                  role="group"
                  aria-label="6-digit MFA code"
                >
                  {mfaDigits.map((digitValue, digitIndex) => (
                    <input
                      key={`mfa-digit-${digitIndex + 1}`}
                      ref={(element) => {
                        digitInputRefs.current[digitIndex] = element;
                      }}
                      type="text"
                      inputMode="numeric"
                      maxLength={1}
                      aria-label={`Digit ${digitIndex + 1}`}
                      value={digitValue}
                      onChange={(event) =>
                        handleDigitChange(digitIndex, event.target.value)
                      }
                      onKeyDown={(event) => handleDigitKeyDown(digitIndex, event)}
                      onPaste={handleDigitsPaste}
                      className="h-[40px] text-center rounded-md border border-border bg-surface font-label text-label-lg text-on-surface tabular-nums focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
                    />
                  ))}
                </div>

                <div className="flex items-center justify-between gap-sm">
                  <button
                    type="button"
                    onClick={handleBackToCredentials}
                    className="font-label text-label-md text-on-surface-muted hover:text-on-surface transition-colors duration-150"
                  >
                    Back to credentials
                  </button>
                  <Button type="submit" variant={BUTTON_VARIANT.PRIMARY}>
                    Verify &amp; Continue
                  </Button>
                </div>
              </form>
            )}

            <div className="relative flex items-center py-xs">
              <div className="flex-grow border-t border-border-subtle" />
              <span className="shrink-0 px-sm font-label text-label-md uppercase text-on-surface-muted">
                OR CONTINUE WITH
              </span>
              <div className="flex-grow border-t border-border-subtle" />
            </div>

            <div className="flex flex-col gap-sm">
              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                onClick={handlePasskeyLogin}
                leftIcon={
                  <KeyRound
                    className="h-[18px] w-[18px] text-tertiary"
                    aria-hidden="true"
                  />
                }
                className="w-full"
              >
                Sign in with Passkey (FIDO2 / Biometrics)
              </Button>

              <Button
                variant={BUTTON_VARIANT.SECONDARY}
                onClick={handleEnterpriseSsoLogin}
                leftIcon={
                  <Shield
                    className="h-[18px] w-[18px] text-primary"
                    aria-hidden="true"
                  />
                }
                className="w-full"
              >
                Continue with Enterprise OAuth / SSO (SOM MI Login)
              </Button>
            </div>

            <footer className="pt-md border-t border-border-subtle text-center">
              <p className="font-body text-body-sm text-on-surface-muted">
                Need access?{' '}
                <span className="font-label text-label-md text-primary">
                  Contact your MediSync RBAC Administrator
                </span>
              </p>
            </footer>
          </section>

          {/* Discreet Interactive State Preview Bar */}
          <div className="flex items-center justify-center gap-md text-body-sm text-on-surface-muted">
            <span className="font-body text-body-sm text-on-surface-muted">
              Preview state:
            </span>
            <button
              type="button"
              onClick={handleBackToCredentials}
              className={`font-label text-label-md transition-colors ${
                viewMode === AUTH_VIEW_MODE.CREDENTIALS && !authErrorMessage
                  ? 'text-primary'
                  : 'text-on-surface-muted hover:text-on-surface'
              }`}
            >
              Credentials
            </button>
            <button
              type="button"
              onClick={() => {
                setAuthErrorMessage('');
                setViewMode(AUTH_VIEW_MODE.MFA);
              }}
              className={`font-label text-label-md transition-colors ${
                viewMode === AUTH_VIEW_MODE.MFA
                  ? 'text-primary'
                  : 'text-on-surface-muted hover:text-on-surface'
              }`}
            >
              MFA Step
            </button>
            <button
              type="button"
              onClick={() => {
                setViewMode(AUTH_VIEW_MODE.CREDENTIALS);
                setAuthErrorMessage(
                  'Invalid work email or password. Repeated failures will lock this account for 15 minutes.',
                );
              }}
              className={`font-label text-label-md transition-colors ${
                authErrorMessage
                  ? 'text-error'
                  : 'text-on-surface-muted hover:text-on-surface'
              }`}
            >
              Invalid Alert
            </button>
          </div>
        </div>
      </main>
    </div>
  );
}
