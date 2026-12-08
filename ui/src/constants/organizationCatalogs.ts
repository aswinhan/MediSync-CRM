import type { SelectOption } from '../components/ui';

export const ORG_CONTACT_ROLE_OPTIONS: readonly SelectOption[] = [
  { value: 'Primary Contact', label: 'Primary Contact' },
  { value: 'Compliance Officer', label: 'Compliance Officer' },
  {
    value: 'Quality Improvement Officer',
    label: 'Quality Improvement Officer',
  },
  { value: 'Credentialing Contact', label: 'Credentialing Contact' },
  { value: 'Program Manager', label: 'Program Manager' },
  { value: 'Recipient Rights Officer', label: 'Recipient Rights Officer' },
  { value: 'CEO', label: 'CEO' },
  { value: 'CFO', label: 'CFO' },
  { value: 'Customer Service', label: 'Customer Service' },
];

export const ORG_SPECIALTY_OPTIONS: readonly SelectOption[] = [
  { value: 'EMDR', label: 'EMDR' },
  { value: 'Child Psych', label: 'Child Psych' },
  { value: 'Adult Psych', label: 'Adult Psych' },
  { value: 'Infant Mental Health', label: 'Infant Mental Health' },
  { value: 'Eating Disorders', label: 'Eating Disorders' },
  {
    value: 'Prolonged Exposure Therapy',
    label: 'Prolonged Exposure Therapy',
  },
  { value: 'Co-occurring (MH & SUD)', label: 'Co-occurring (MH & SUD)' },
  { value: 'Other (Specify)', label: 'Other (Specify)' },
];

export const ACCESSIBILITY_ACCOMMODATION_OPTIONS: readonly SelectOption[] = [
  { value: 'Accessible Alarms', label: 'Accessible Alarms' },
  {
    value: 'Accessible Drinking Fountains',
    label: 'Accessible Drinking Fountains',
  },
  { value: 'Accessible Entrance', label: 'Accessible Entrance' },
  { value: 'Accessible Parking', label: 'Accessible Parking' },
  { value: 'Accessible Route', label: 'Accessible Route' },
  { value: 'Accessible Telephones', label: 'Accessible Telephones' },
  {
    value: 'Accessible Treatment Rooms',
    label: 'Accessible Treatment Rooms',
  },
  { value: 'Accessible Restrooms', label: 'Accessible Restrooms' },
  {
    value: 'Automatic Doors/Doorbell',
    label: 'Automatic Doors/Doorbell',
  },
  { value: 'Elevator or No Steps', label: 'Elevator or No Steps' },
  { value: 'Grab Bars in Restrooms', label: 'Grab Bars in Restrooms' },
  {
    value: 'Handicap Accessible Office Building',
    label: 'Handicap Accessible Office Building',
  },
  { value: 'Hearing-Impaired', label: 'Hearing-Impaired' },
  {
    value: 'Intercoms in Residential Bathrooms',
    label: 'Intercoms in Residential Bathrooms',
  },
  { value: 'Interpreters Available', label: 'Interpreters Available' },
  {
    value: 'Reasonable Accommodations',
    label: 'Reasonable Accommodations',
  },
  { value: 'Speech Impaired', label: 'Speech Impaired' },
  { value: 'Visually Impaired', label: 'Visually Impaired' },
  { value: 'Wheelchair', label: 'Wheelchair' },
  { value: 'None', label: 'None' },
  { value: 'Other', label: 'Other' },
];

export const ACCOUNT_SITE_OPTIONS: readonly SelectOption[] = [
  {
    value: '001t000000e2Q8tAAE',
    label: 'Detroit Main Clinic — 707 W. Milwaukee Ave (001t000000e2Q8tAAE)',
  },
  {
    value: '001t000000e2Q8uAAE',
    label: 'Dearborn Satellite Clinic — 15200 Michigan Ave (001t000000e2Q8uAAE)',
  },
  {
    value: '001t000000e2Q8vAAE',
    label: 'Southfield Behavioral Center — 2450 Telegraph Rd (001t000000e2Q8vAAE)',
  },
  {
    value: '001t000000e2Q8wAAE',
    label: 'Lansing Main Campus — 320 N. Washington Sq (001t000000e2Q8wAAE)',
  },
  {
    value: '001t000000e2Q8xAAE',
    label: 'Ann Arbor Huron Pkwy Clinic — 2140 Huron Pkwy (001t000000e2Q8xAAE)',
  },
];

export const SERVICE_LISTING_OPTIONS: readonly SelectOption[] = [
  {
    value: 'Outpatient Mental Health Therapy',
    label: 'Outpatient Mental Health Therapy',
  },
  {
    value: 'Substance Use Disorder (SUD) Outpatient',
    label: 'Substance Use Disorder (SUD) Outpatient',
  },
  {
    value: 'Assertive Community Treatment (ACT)',
    label: 'Assertive Community Treatment (ACT)',
  },
  {
    value: 'Crisis Residential Services',
    label: 'Crisis Residential Services',
  },
  { value: 'Targeted Case Management', label: 'Targeted Case Management' },
  { value: 'Peer Recovery Coaching', label: 'Peer Recovery Coaching' },
  {
    value: 'Intensive Outpatient Program (IOP)',
    label: 'Intensive Outpatient Program (IOP)',
  },
  {
    value: 'Medication-Assisted Treatment (MAT)',
    label: 'Medication-Assisted Treatment (MAT)',
  },
  { value: 'Home-Based Services', label: 'Home-Based Services' },
];

export const ORG_ACCREDITING_BODY_OPTIONS: readonly SelectOption[] = [
  { value: 'MDCH', label: 'MDCH' },
  { value: 'CARF', label: 'CARF' },
  { value: 'TJC', label: 'TJC' },
  { value: 'NCQA', label: 'NCQA' },
  { value: 'URAC', label: 'URAC' },
  { value: 'CHAP', label: 'CHAP' },
  { value: 'COA', label: 'COA' },
  { value: 'AOA', label: 'AOA' },
  { value: 'Other', label: 'Other' },
];
