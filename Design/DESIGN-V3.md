# DESIGN.md — MediSync Enterprise CVO & PSV Design System (v3.0)

## 1. Design Philosophy & System-First Rules
- **Aesthetic Identity:** *Enterprise Precision & Tactile Craft* — built for extended B2B SaaS provider credentialing, Primary Source Verification (PSV), and MDHHS Salesforce synchronization workflows.
- **50ms Clarity & Grayscale-First Discipline:** Treat color as a structural system, not decoration. Every layout, card boundary, table hierarchy, and form state must remain legible when viewed in pure grayscale before any accent color is applied.
- **No Color-Only States:** Never communicate validation, expiration, or verification status using color alone. Every badge, alert, and chart state must combine (1) semantic color, (2) a distinct icon (`CheckCircle2`, `AlertTriangle`, `XOctagon`, `Info`), (3) explicit text, and (4) distinct border treatment (`solid`, `dashed`, or `border-l-4`).
- **60-30-10 Distribution Rule:**
  - **60% Dominant Neutral:** Cool slate-mist canvas (`#F4F6F9` Light / `#12151E` Dark — never pure `#000000` black).
  - **30% Secondary Structural Chrome & Surfaces:** Deep trust navy sidebar (`#0A2540` Light / `#161A26` Dark), crisp cards (`#FFFFFF` Light / `#1C2130` Dark), and cool-tinted input/header wells (`#E6EAF2` Light / `#252B3D` Dark) maintaining distinct HSL lightness steps above the base.
  - **10% Interactive Accent:** Reserved strictly for primary CTAs, active stepper/navigation indicators, focus rings, and interactive links so actionable controls retain immediate visual authority.

---

## 2. Three-Layer Design Token Architecture

### Layer 1: Primitive Tokens (Raw Scales — Never Bind Directly to Components)
- **Neutrals (Cool Slate):**
  - `slate-0`: `#FFFFFF` | `slate-50`: `#F4F6F9` | `slate-100`: `#E6EAF2` | `slate-200`: `#E2E8F0`
  - `slate-300`: `#CBD5E1` | `slate-400`: `#94A3B8` | `slate-450`: `#7C889C` | `slate-500`: `#6B7894`
  - `slate-600`: `#475569` | `slate-700`: `#334155` | `slate-850`: `#252B3D` | `slate-900`: `#1C2130`
  - `slate-925`: `#161A26` | `slate-950`: `#12151E` | `ink-900`: `#0F172A`
- **Trust Navy (Structural Chrome):**
  - `navy-900`: `#0A2540` | `navy-800`: `#113255`
- **Brand Indigo (Interactive Action Scale):**
  - `indigo-100`: `#E0E7FF` | `indigo-300`: `#A5B4FC` | `indigo-400`: `#818CF8`
  - `indigo-600`: `#4F46E5` | `indigo-700`: `#4338CA` | `indigo-800`: `#3730A3` | `indigo-900`: `#282E4F`
- **Semantic Scales:**
  - Success: `#14532D` / `#DCFCE7` (Light) | `#4ADE80` / `#11281E` (Dark)
  - Warning: `#78350F` / `#FEF3C7` (Light) | `#FBBF24` / `#2B2110` (Dark)
  - Error: `#7F1D1D` / `#FEE2E2` (Light) | `#FCA5A5` / `#2F161B` (Dark)
  - Info: `#1E3A8A` / `#DBEAFE` (Light) | `#93C5FD` / `#15233D` (Dark)

### Layer 2: Semantic Tokens (Light & Dark Themes — WCAG 2.2 AA/AAA Verified)

| Semantic Token | Light Mode Mapping | Dark Mode Mapping | Verified Contrast |
| --- | --- | --- | --- |
| `color/bg/canvas` (60%) | `#F4F6F9` (`slate-50`) | `#12151E` (`slate-950`) | Base surface |
| `color/bg/card` (30%) | `#FFFFFF` (`slate-0`) | `#1C2130` (`slate-900`) | Elevated island |
| `color/bg/well` (30% Tint) | `#E6EAF2` (`slate-100`) | `#252B3D` (`slate-850`) | Table headers, inputs, recessed panels |
| `color/bg/sidebar` (30% Chrome) | `#0A2540` (`navy-900`) | `#161A26` (`slate-925`) | Fixed navigation rail & dark header |
| `color/text/primary` | `#0F172A` (`ink-900`) | `#F1F5F9` (`slate-50` off-white) | 16.49:1 / 17.85:1 (Light) • 16.64:1 / 14.64:1 (Dark) |
| `color/text/secondary` | `#475569` (`slate-600`) | `#CBD5E1` / `#94A3B8` | 7.00:1 / 7.58:1 (Light) • 12.28:1 / 6.25:1 (Dark) |
| `color/text/on-well` | `#334155` (`slate-700`) | `#CBD5E1` (`slate-300`) | 8.59:1 (Light) • 9.48:1 (Dark) |
| `color/text/on-sidebar` | `#F1F5F9` / `#CBD5E1` | `#F1F5F9` / `#94A3B8` | 14.18:1 / 10.47:1 (Light) |
| `color/border/ui-interactive` | `#7C889C` (`slate-450`) | `#6B7894` (`slate-500`) | 3.58:1 (Light) • 3.62:1 (Dark) — WCAG 2.2 1.4.11 |
| `color/border/hairline` | `#E2E8F0` (`slate-200`) | `#2B3347` | Decorative card dividers only |
| `color/interactive/brand` (10%) | `#4338CA` (`indigo-700`) | `#4F46E5` (`indigo-600`) | 7.90:1 w/ `#FFFFFF` (Light) • 6.29:1 w/ `#FFFFFF` (Dark) |
| `color/interactive/hover` | `#3730A3` (`indigo-800`) | `#818CF8` (`indigo-400` w/ `#0F172A` ink) | 9.93:1 (Light) • 5.98:1 (Dark) |
| `color/interactive/link` | `#3730A3` on `#E0E7FF` | `#A5B4FC` on `#1C2130` | 8.06:1 (Light) • 8.04:1 (Dark) |
| `color/status/success` | `#14532D` on `#DCFCE7` | `#4ADE80` on `#11281E` | 8.30:1 (Light) • 8.95:1 (Dark) |
| `color/status/warning` | `#78350F` on `#FEF3C7` | `#FBBF24` on `#2B2110` | 8.15:1 (Light) • 9.47:1 (Dark) |
| `color/status/error` | `#7F1D1D` on `#FEE2E2` | `#FCA5A5` on `#2F161B` | 8.20:1 (Light) • 8.84:1 (Dark) |
| `color/status/info` | `#1E3A8A` on `#DBEAFE` | `#93C5FD` on `#15233D` | 8.49:1 (Light) • 8.69:1 (Dark) |

### Layer 3: Component Tokens
- `button/primary`: bg `color/interactive/brand`, hover `color/interactive/hover`, height `38px` (`h-9.5`), radius `8px` (`rounded-lg`), tactile press `active:scale-[0.98]`.
- `button/secondary`: bg `color/bg/card`, border `1px solid color/border/ui-interactive`, text `color/text/primary`, hover bg `color/bg/well`.
- `input/control`: bg `color/bg/well`, border `1px solid color/border/ui-interactive`, height `38px` (`h-9.5`), focus ring `2px solid color/interactive/brand` + `2px` offset.
- `sidebar/nav-active`: bg `rgba(79, 70, 229, 0.24)`, left accent bar `3px solid #818CF8`, text `#FFFFFF`.
- `table/header`: bg `color/bg/well`, text `color/text/on-well`, `11px` uppercase `font-semibold tracking-wider`.

---

## 3. Typography & Canonical Tailwind v4 Spacing
- **UI Font:** `'Segoe UI', -apple-system, BlinkMacSystemFont, 'Inter', sans-serif`
- **Monospace Font:** `'JetBrains Mono', 'Cascadia Code', Consolas, monospace` with `tabular-nums` strictly for NPIs, Tax IDs, Salesforce IDs (`a20...`), SHA-256 hashes, timestamps, and Composite JSON previews.
- **Scale:** Page Title `22px` bold (`tracking-tight`), Section Card Title `15px` semibold, Body/Input `13.5px`, Labels/Table Headers `12px` semibold.
- **Spacing Discipline:** Use canonical Tailwind v4 spacing utilities (`h-15` for `60px` header, `h-9.5` for `38px` controls, `max-w-120` for `480px` drawers, `p-4`/`p-5`, `gap-3.5`) — zero arbitrary `[...px]` bracket classes.

---

## 4. Motion, Micro-Animations & Branded Loading States
All transitions respect `@media (prefers-reduced-motion: reduce)` and animate only GPU-composited `transform` and `opacity` properties.

1. **Interactive Card & Row Physics:**
   - KPI cards lift subtly on hover (`hover:-translate-y-0.5`, `180ms cubic-bezier(0.16, 1, 0.3, 1)`) with border strengthening to `color/interactive/brand`.
   - DataTable rows highlight smoothly (`120ms ease-out`) with a `2px` left `color/interactive/brand` accent bar on hover.
2. **Dropdowns, Menus & Date Pickers:**
   - Portaled `CustomSelect`, `CustomDatePicker`, and 3-dot row action popovers (`z-[9999]`, viewport-flipping upward when near bottom edges) enter with `140ms` scale-and-fade (`scale(0.97) -> scale(1)`).
3. **6-Step Wizard & PSV Expandable Cards:**
   - Step changes transition with a smooth directional fade-slide (`200ms cubic-bezier(0.22, 1, 0.36, 1)`).
   - Stepper progress track animates width (`280ms ease-out`); autosave pill cross-fades `"Saving draft..."` -> `"Auto-saved"` with an animated checkmark.
   - PSV verification checkboxes (`ExpandableVerificationUploadCard`) smoothly reveal left-accented inline PDF dropzones when checked.
4. **Centered Responsive Modals (Pre-Flight Sync, Pull from Salesforce, Confirm Delete, Restore, Document Preview & Guidelines):**
   - Backdrop fades over `180ms` (`backdrop-blur-subtle`); centered modal (`w-[calc(100vw-1.5rem)] sm:w-[min(...,calc(100vw-2rem))]`, `max-h-[90dvh]`) enters with `200ms` scale-fade (`scale(0.96) translateY(6px) -> scale(1) translateY(0)`, `cubic-bezier(0.16, 1, 0.3, 1)`).
   - Never use `max-w-2xl` on modals (because `--spacing-2xl: 32px` in `@theme inline`).
5. **Responsive Navigation & Breakpoints (`360px`–`1440px+`):**
   - Below `lg` (`< 1024px`), the fixed sidebar hides (`hidden lg:flex`) and a slide-out mobile navigation drawer (`translate-x-0` / `-translate-x-full`, `250ms cubic-bezier(0.16, 1, 0.3, 1)`) opens from a `44x44px` header menu button with backdrop blur, Escape close, and route-change auto-close.
   - Page headers, KPI strips (`grid-cols-1 sm:grid-cols-2 xl:grid-cols-4`), filter bars (`grid-cols-1 sm:grid-cols-2 lg:grid-cols-4`), and pagination footers stack cleanly on mobile (`flex-col sm:flex-row`) with zero horizontal page overflow while preserving `overflow-x-auto` inside DataTables.
6. **Loading Splash & Shimmer Skeletons:**
   - App boot splash features the **MediSync** emblem with a concentric pulse ring and slim `2.5px` indeterminate brand progress bar.
   - All DataTables, KPI strips, and wizard panels show shape-matched shimmer skeletons during fetches; action buttons morph to an inline `16px` spinner + active verb without width jitter.

---

## 5. Top-Right Toast Notifications & Structured Warning Banners
- **Top-Right Floating Toasts (`inset-x-3 top-3 sm:inset-x-auto sm:top-4 sm:right-4`, `z-[10000]`):**
  - Rendered via portal at `z-[10000]` above centered modals, placed in the upper-right viewport on desktop and centered top on mobile so DataTable pagination footers and sticky wizard action bars are never covered.
  - Card anatomy: `color/bg/card` with `backdrop-blur-md`, `border-l-4` semantic stripe, semantic icon + title + actionable message + close button, and a `2.5px` countdown bar (`4s` Success/Info, `6s` Warning, persistent for Critical Errors).
  - Enters downward (`translateY(-14px) scale(0.97) -> translateY(0) scale(1)`, `200ms`).
- **Structured Validation & Warning Banners:**
  - Left `4px` semantic accent border + soft tinted surface (`color/status/warning` or `color/status/error`) + icon + bold title + exact actionable fix (e.g., *"Complete Step 3 Liability PDF and Step 5 SAM.gov Check to unlock Salesforce Pre-Flight & Push"*).