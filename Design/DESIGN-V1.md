---
version: alpha
name: MediSync Enterprise CVO CRM
description: Modern, inviting SaaS Credentialing Verification Organization (CVO) and Primary Source Verification (PSV) CRM following a strict 70/30/10 color architecture with Light and Dark theme parity.
colors:
  # 10% Accent Palette (Electric Royal Indigo & Semantic Statuses)
  primary: "#4F46E5"
  primary-hover: "#4338CA"
  primary-subtle: "#E0E7FF"
  on-primary: "#FFFFFF"
  on-primary-subtle: "#3730A3"
  tertiary: "#0284C7"
  tertiary-subtle: "#E0F2FE"
  on-tertiary: "#FFFFFF"
  on-tertiary-subtle: "#075985"
  # 30% Structural Palette (Deep Midnight Indigo-Slate Sidebar & Structural Framing)
  secondary: "#181D31"
  secondary-hover: "#252C48"
  on-secondary: "#F8FAFC"
  # 70% Dominant Base Palette (Warm Stone Mist Canvas & Soft Alabaster Pearl Surfaces — Zero Stark White Glare)
  neutral: "#E8ECF1"
  neutral-dark: "#0C101D"
  surface: "#F6F7F9"
  surface-subtle: "#DCE2EA"
  surface-input: "#EFF2F6"
  surface-dark: "#151B2E"
  surface-dark-subtle: "#1E2640"
  on-surface: "#141824"
  on-surface-muted: "#475569"
  border: "#CBD5E1"
  border-subtle: "#D5DCE6"
  # Semantic Statuses
  success: "#059669"
  success-subtle: "#D1FAE5"
  on-success: "#FFFFFF"
  on-success-subtle: "#065F46"
  warning: "#D97706"
  warning-subtle: "#FEF3C7"
  on-warning: "#FFFFFF"
  on-warning-subtle: "#92400E"
  error: "#E11D48"
  error-subtle: "#FFE4E6"
  on-error: "#FFFFFF"
  on-error-subtle: "#9F1239"
typography:
  headline-display:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "26px"
    fontWeight: "700"
    lineHeight: "1.25"
    letterSpacing: "-0.02em"
  headline-lg:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "20px"
    fontWeight: "600"
    lineHeight: "1.3"
    letterSpacing: "-0.015em"
  headline-md:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "15px"
    fontWeight: "600"
    lineHeight: "1.4"
    letterSpacing: "-0.01em"
  body-lg:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "14px"
    fontWeight: "400"
    lineHeight: "1.5"
    letterSpacing: "0em"
  body-md:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "13px"
    fontWeight: "400"
    lineHeight: "1.45"
    letterSpacing: "0em"
  body-sm:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "12px"
    fontWeight: "400"
    lineHeight: "1.4"
    letterSpacing: "0em"
  label-lg:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "13px"
    fontWeight: "500"
    lineHeight: "1.35"
    letterSpacing: "0em"
  label-md:
    fontFamily: "Segoe UI, Inter, -apple-system, BlinkMacSystemFont, sans-serif"
    fontSize: "11px"
    fontWeight: "600"
    lineHeight: "1.3"
    letterSpacing: "0.03em"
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
  md: "12px"
  lg: "16px"
  xl: "24px"
  2xl: "32px"
components:
  button-primary:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.on-primary}"
    typography: "{typography.label-lg}"
    rounded: "{rounded.md}"
    padding: "8px 16px"
    height: "38px"
  button-primary-hover:
    backgroundColor: "{colors.primary-hover}"
    textColor: "{colors.on-primary}"
    typography: "{typography.label-lg}"
    rounded: "{rounded.md}"
    padding: "8px 16px"
    height: "38px"
  button-secondary:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.on-surface}"
    typography: "{typography.label-lg}"
    rounded: "{rounded.md}"
    padding: "8px 14px"
    height: "38px"
  button-destructive:
    backgroundColor: "{colors.error}"
    textColor: "{colors.on-error}"
    typography: "{typography.label-lg}"
    rounded: "{rounded.md}"
    padding: "8px 14px"
    height: "38px"
  input:
    backgroundColor: "{colors.surface-input}"
    textColor: "{colors.on-surface}"
    typography: "{typography.body-md}"
    rounded: "{rounded.md}"
    padding: "8px 12px"
    height: "38px"
  card:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.on-surface}"
    typography: "{typography.body-md}"
    rounded: "{rounded.lg}"
    padding: "20px"
  sidebar-item-active:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.on-primary}"
    typography: "{typography.label-lg}"
    rounded: "{rounded.md}"
    padding: "9px 12px"
    height: "38px"
---

## Overview
MediSync is an enterprise Provider Credentialing and Primary Source Verification (CVO / PSV) CRM built for Michigan MDHHS Behavioral Health integration. Inspired by modern, uncluttered enterprise content platforms, the interface replaces stark white backgrounds with layered warm stone and alabaster surfaces, deep midnight indigo-slate framing, and vibrant royal indigo interactive cues so specialists enjoy a calm, inviting workspace with high ergonomic density.

## Colors (70 / 30 / 10 Modern Enterprise Architecture)
- **70% Dominant Base (Warm Tonal Layering — Zero Stark White Glare):** Warm Stone Mist (`#E8ECF1` in Light Mode / `#0C101D` in Dark Mode) forms the primary workspace background, paired with **Soft Alabaster Pearl (`#F6F7F9` Light / `#151B2E` Dark)** elevated cards and **Cool Pebble (`#EFF2F6` Light / `#1E2640` Dark)** input wells and table headers (`#DCE2EA`). Every surface layer has distinct tonal contrast without harsh pure-white glare.
- **30% Structural Surfaces:** Deep Midnight Indigo-Slate (`#181D31`) anchors the fixed left navigation sidebar, authentication brand panel, and wizard progress rail, paired with crisp `#F8FAFC` typography and subtle `#252C48` hover states.
- **10% Loveable Interactive Accent:** Electric Royal Indigo (`#4F46E5`, hover `#4338CA`, subtle tint `#E0E7FF`) highlights primary CTAs, active navigation pills, focus rings, custom dropdown selections, and calendar active dates. Semantic statuses use Mint Emerald (`#059669`), Warm Amber (`#D97706`), Sky Cobalt (`#0284C7`), and Rose Crimson (`#E11D48`).

## Typography & Ergonomic Density
Uses **Segoe UI / Inter** (`tabular-nums` on NPIs, Tax IDs, dates, and KPI counters) and **JetBrains Mono** (`12px`) for Salesforce Credentialing Profile IDs and JSON previews. Form inputs are `38px` high (`13px` body text) with `16px–20px` card padding so 3-column and 4-column desktop form grids stay compact, scannable, and free of excessive scrolling.

## Layout
- **App Shell:** Fixed `240px` Deep Midnight Indigo-Slate (`#181D31`) left sidebar + sticky `60px` Soft Alabaster Pearl (`#F6F7F9`) top header (Search bar without shortcut badge, Light/Dark theme toggle button, MDHHS Compliance Guidelines `?` drawer trigger) + fluid `#E8ECF1` (Light) / `#0C101D` (Dark) workspace canvas (`24px` outer padding).
- **Wizard Shell (Practitioner & Organization Create/Edit):** Compact `220px` Deep Midnight Indigo-Slate left vertical 6-step rail + full-width fluid content area (`max-w-[1440px] w-full`, eliminating empty left/right side margins) using 3-column and 4-column responsive form grids (`grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4`).

## Custom Form Controls
- **Custom Styled Dropdowns & Comboboxes:** Never use unstyled native browser `<select>` elements. All dropdowns use custom rounded (`8px`) popovers with search input, custom chevron icon, `#E0E7FF` hover/active tint, and checkmarks blending seamlessly with Light and Dark themes.
- **Custom Styled Calendar Date Pickers:** Never rely on basic unstyled native date popups. All date fields use a custom Electric Royal Indigo calendar popover with Month/Year quick-select dropdowns, `Today` and `Clear` footer actions, and `YYYY-MM-DD` display.