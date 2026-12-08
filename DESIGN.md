version: alpha
name: MediSync
description: Calm, high-trust enterprise healthcare credentialing and Primary Source Verification (PSV) CRM for Michigan MDHHS CVO workflows.
colors:
primary: "#155EEF"
primary-hover: "#004EEB"
primary-subtle: "#EFF4FF"
on-primary: "#FFFFFF"
on-primary-subtle: "#1045B8"
secondary: "#334155"
on-secondary: "#FFFFFF"
tertiary: "#0E7490"
tertiary-subtle: "#ECFEFF"
on-tertiary: "#FFFFFF"
on-tertiary-subtle: "#155E75"
neutral: "#F8FAFC"
surface: "#FFFFFF"
surface-subtle: "#F1F5F9"
surface-dark: "#0F172A"
on-surface: "#0F172A"
on-surface-muted: "#475569"
border: "#CBD5E1"
border-subtle: "#E2E8F0"
success: "#047857"
success-subtle: "#ECFDF5"
on-success: "#FFFFFF"
on-success-subtle: "#065F46"
warning: "#B45309"
warning-subtle: "#FFFBEB"
on-warning: "#FFFFFF"
on-warning-subtle: "#92400E"
error: "#B91C1C"
error-subtle: "#FEF2F2"
on-error: "#FFFFFF"
on-error-subtle: "#991B1B"
typography:
headline-display:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "28px"
fontWeight: "700"
lineHeight: "1.25"
letterSpacing: "-0.02em"
headline-lg:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "22px"
fontWeight: "600"
lineHeight: "1.3"
letterSpacing: "-0.015em"
headline-md:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "16px"
fontWeight: "600"
lineHeight: "1.4"
letterSpacing: "-0.01em"
body-lg:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "15px"
fontWeight: "400"
lineHeight: "1.55"
letterSpacing: "0em"
body-md:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "14px"
fontWeight: "400"
lineHeight: "1.5"
letterSpacing: "0em"
body-sm:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "13px"
fontWeight: "400"
lineHeight: "1.45"
letterSpacing: "0em"
label-lg:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "14px"
fontWeight: "500"
lineHeight: "1.35"
letterSpacing: "0em"
label-md:
fontFamily: "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, sans-serif"
fontSize: "12px"
fontWeight: "600"
lineHeight: "1.3"
letterSpacing: "0.02em"
label-sm:
fontFamily: "JetBrains Mono, ui-monospace, SFMono-Regular, monospace"
fontSize: "12px"
fontWeight: "500"
lineHeight: "1.3"
letterSpacing: "0.01em"
rounded:
none: "0px"
sm: "4px"
md: "8px"
lg: "12px"
xl: "16px"
full: "9999px"
spacing:
xs: "4px"
sm: "8px"
md: "16px"
lg: "24px"
xl: "32px"
2xl: "48px"
components:
button-primary:
backgroundColor: "{colors.primary}"
textColor: "{colors.on-primary}"
typography: "{typography.label-lg}"
rounded: "{rounded.md}"
padding: "10px 16px"
height: "40px"
button-primary-hover:
backgroundColor: "{colors.primary-hover}"
textColor: "{colors.on-primary}"
typography: "{typography.label-lg}"
rounded: "{rounded.md}"
padding: "10px 16px"
height: "40px"
button-secondary:
backgroundColor: "{colors.surface}"
textColor: "{colors.on-surface}"
typography: "{typography.label-lg}"
rounded: "{rounded.md}"
padding: "10px 16px"
height: "40px"
button-secondary-hover:
backgroundColor: "{colors.surface-subtle}"
textColor: "{colors.on-surface}"
typography: "{typography.label-lg}"
rounded: "{rounded.md}"
padding: "10px 16px"
height: "40px"
button-destructive:
backgroundColor: "{colors.error}"
textColor: "{colors.on-error}"
typography: "{typography.label-lg}"
rounded: "{rounded.md}"
padding: "10px 16px"
height: "40px"
input:
backgroundColor: "{colors.surface}"
textColor: "{colors.on-surface}"
typography: "{typography.body-md}"
rounded: "{rounded.md}"
padding: "10px 12px"
height: "40px"
input-disabled:
backgroundColor: "{colors.surface-subtle}"
textColor: "{colors.on-surface-muted}"
typography: "{typography.body-md}"
rounded: "{rounded.md}"
padding: "10px 12px"
height: "40px"
card:
backgroundColor: "{colors.surface}"
textColor: "{colors.on-surface}"
typography: "{typography.body-md}"
rounded: "{rounded.lg}"
padding: "24px"
sidebar-item-active:
backgroundColor: "{colors.primary-subtle}"
textColor: "{colors.on-primary-subtle}"
typography: "{typography.label-lg}"
rounded: "{rounded.md}"
padding: "10px 12px"
height: "40px"
table-header:
backgroundColor: "{colors.surface-subtle}"
textColor: "{colors.on-surface-muted}"
typography: "{typography.label-md}"
rounded: "{rounded.none}"
padding: "12px 16px"
height: "44px"
badge-verified:
backgroundColor: "{colors.success-subtle}"
textColor: "{colors.on-success-subtle}"
typography: "{typography.label-md}"
rounded: "{rounded.full}"
padding: "4px 10px"
badge-draft:
backgroundColor: "{colors.warning-subtle}"
textColor: "{colors.on-warning-subtle}"
typography: "{typography.label-md}"
rounded: "{rounded.full}"
padding: "4px 10px"
badge-error:
backgroundColor: "{colors.error-subtle}"
textColor: "{colors.on-error-subtle}"
typography: "{typography.label-md}"
rounded: "{rounded.full}"
padding: "4px 10px"
badge-info:
backgroundColor: "{colors.primary-subtle}"
textColor: "{colors.on-primary-subtle}"
typography: "{typography.label-md}"
rounded: "{rounded.full}"
padding: "4px 10px"
badge-psv:
backgroundColor: "{colors.tertiary-subtle}"
textColor: "{colors.on-tertiary-subtle}"
typography: "{typography.label-md}"
rounded: "{rounded.full}"
padding: "4px 10px"
toast:
backgroundColor: "{colors.surface-dark}"
textColor: "{colors.on-primary}"
typography: "{typography.body-sm}"
rounded: "{rounded.md}"
padding: "12px 16px"

Overview
MediSync is an enterprise healthcare Credentialing Verification Organization (CVO) and Primary Source Verification (PSV) CRM built for Michigan MDHHS Behavioral Health workflows. The interface prioritizes clinical calm, low cognitive load, and error-free regulatory data entry. High-density medical forms are tamed through generous whitespace, crisp white cards over a soft slate canvas, progressive disclosure, and unambiguous status indicators.

Colors
The palette uses calm slate neutrals with one authoritative clinical blue for primary actions, clinical teal for PSV verification accents, and strictly semantic status tints:

Primary (#155EEF / Hover #004EEB): Reserved exclusively for primary CTAs (Continue, Save & Publish, Push to Salesforce, + Add Practitioner, + Add Organization), active wizard step rings, and focused input borders.

Tertiary / PSV Accent (#0E7490 / Subtle #ECFEFF): Distinguishes Primary Source Verification badges, formula read-only chips, and CVO verification checklists from standard application fields.

Neutral Canvas (#F8FAFC) & Card Surface (#FFFFFF): Creates crisp hierarchy without heavy shadows. Use #F1F5F9 (surface-subtle) for table headers, read-only/formula inputs, and hover states.

Typography Ink (#0F172A / Muted #475569): High-contrast dark slate for primary headings/inputs and balanced slate for helper text, labels, and table column headers.

Semantic Statuses: Verified/Completed/Synced (#047857 on #ECFDF5), Draft/Expiring Soon (#B45309 on #FFFBEB), Error/Expired/Admin Delete (#B91C1C on #FEF2F2).

Typography
All UI prose, forms, and tables use Inter with tabular numerals (font-variant-numeric: tabular-nums) enabled on KPIs, NPI numbers, Tax IDs, dates, and expiration counters. JetBrains Mono (label-sm) is used strictly for machine identifiers: Salesforce Credentialing Profile IDs (e.g., a20BZ000001sVvXYAU), NPI/Tax ID codes, SHA-256 checksums, and JSON payload previews.

Field labels sit directly above inputs in label-lg (14px medium), never inside disappearing placeholders.

Helper text and regulatory hints sit directly beneath inputs in body-sm (13px, on-surface-muted).

Layout
App Shell (Desktop 1440px): Fixed slim left navigation sidebar (240px wide, collapsible to 72px) + sticky top header (64px high) + fluid main workspace canvas (#F8FAFC, 32px outer padding).

Wizard Shell (Practitioner & Organization Create/Edit): Replaces the main sidebar with a focused sticky top action bar (64px), a narrow left vertical 6-step progress rail (264px wide), and a centered single-focus content column (max-width: 920px) containing clean 2-column form cards (24px card padding, 16px grid gutters).

Contextual Slide-Over Drawer: 480px wide right-hand overlay for MDHHS Pre-Flight Validation, Salesforce Sync Preview, and Activity Audit Diffs so users inspect details without losing form scroll context.

Elevation & Depth
Rely on 1px solid #E2E8F0 (border-subtle) hairline borders and surface contrast (#FFFFFF on #F8FAFC) rather than heavy drop shadows. Reserve subtle elevation (0 1px 2px rgba(15, 23, 42, 0.05)) for interactive cards, and medium elevation (0 12px 32px rgba(15, 23, 42, 0.12)) exclusively for modal dialogs, dropdown menus, and the 480px right slide-over drawer.

Shapes
Cards, Modals & Repeating Item Containers: 12px (rounded.lg).

Buttons, Text Inputs, Selects & Sidebar Active Items: 8px (rounded.md).

Status Badges & Filter Chips: 9999px (rounded.full) pill shapes.

Conditional Reveal Panels: Nested tinted container (#F8FAFC or #FFFBEB for disclosure warnings) with a 3px left accent bar (#155EEF or #B45309) and 8px radius so users immediately see which parent answer triggered the conditional fields.

Components
Buttons: Maximum one button-primary per screen/sticky header. Secondary actions use button-secondary with 1px solid #CBD5E1 border. Destructive Admin Delete actions use button-destructive and always require a confirmation modal with a mandatory deletion reason.

Form Inputs & Pickers: 40px fixed height (input), 1px solid #CBD5E1 border, 2px solid #155EEF focus ring. Formula/Salesforce-computed fields use input-disabled (#F1F5F9 fill, lock icon, truly disabled). Multi-select picklists render as clean searchable tag-chip comboboxes rather than raw HTML multi-select boxes.

PDF Upload Slots: Dashed 1px dropzone (#CBD5E1) showing exact MDHHS document type label, accepted .pdf hint, upload progress, and—once attached—a compact file pill with PDF icon, filename, size, expiration date picker, Active/Expired badge, preview eye icon, and replace/remove actions.

Repeating Collections (Education, Training, Affiliations, Licenses, Contacts, Service Locations): Rendered as clean stacked cards with a card header (#1, summary title, remove icon) and a dashed full-width + Add Another [Item] button beneath the list.

DataTables: Full-width white card (1px solid #E2E8F0), single-row search + compact filter chips toolbar above, 44px uppercase surface-subtle sticky header, 56px comfortable row height, horizontal hairline dividers, and a server-side pagination footer.

Do's and Don'ts
Do keep one primary call-to-action per screen and group forms into balanced 6-step wizards with sticky autosave feedback (Draft, Auto-saved just now).

Do hide conditional inputs completely until their parent checkbox, toggle, or picklist triggers them, then reveal them smoothly inside a left-accented nested box.

Do enforce RBAC visually: hide or lock Admin-only Delete actions for non-admin roles and display clear role/permission badges.

Do display clean human-readable labels in dropdowns (e.g., Yes, No, NCQA, Co-occurring (MH & SUD)) rather than duplicated raw Salesforce picklist syntax like Yes (Yes) or COA (COA).

Don't stack more than two columns of form inputs inside a wizard card, and never dump all 100+ credentialing fields onto a single scrolling page.

Don't use gradients, glassmorphism, neon colors, decorative illustrations inside forms, or #N/A placeholders.

Don't put readonly on interactive checkboxes—use true disabled badges for Salesforce formula outputs.