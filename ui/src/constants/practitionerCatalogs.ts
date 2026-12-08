import type { SelectOption } from '../components/ui';

export const LARA_LICENSE_TYPE_OPTIONS: readonly SelectOption[] = [
  { value: 'Acupuncture', label: 'Acupuncture' },
  { value: 'Audiology', label: 'Audiology' },
  { value: 'Addiction Medicine', label: 'Addiction Medicine' },
  { value: 'Behavior Analysts', label: 'Behavior Analysts' },
  { value: 'Counseling', label: 'Counseling' },
  { value: 'Genetic Counseling', label: 'Genetic Counseling' },
  { value: 'Marriage and Family Therapy', label: 'Marriage and Family Therapy' },
  { value: 'Massage Therapy', label: 'Massage Therapy' },
  { value: 'Medicine', label: 'Medicine' },
  { value: 'Nursing', label: 'Nursing' },
  { value: 'Nursing Home Administrator', label: 'Nursing Home Administrator' },
  { value: 'Occupational Therapy', label: 'Occupational Therapy' },
  {
    value: 'Osteopathic Medicine & Surgery',
    label: 'Osteopathic Medicine & Surgery',
  },
  { value: 'Pharmacy', label: 'Pharmacy' },
  { value: 'Physical Therapy', label: 'Physical Therapy' },
  { value: 'Physician Assistant (PA)', label: 'Physician Assistant (PA)' },
  { value: 'Psychology', label: 'Psychology' },
  { value: 'Psychiatry', label: 'Psychiatry' },
  { value: 'Respiratory Care', label: 'Respiratory Care' },
  { value: 'Social Worker', label: 'Social Worker' },
  { value: 'Speech-Language Pathology', label: 'Speech-Language Pathology' },
  { value: 'Nurse Practitioner (NP)', label: 'Nurse Practitioner (NP)' },
  { value: 'Other', label: 'Other' },
];

export const BOARD_CERTIFICATION_OPTIONS: readonly SelectOption[] = [
  {
    value: 'MCBAP',
    label: 'MCBAP — Michigan Certification Board for Addiction Professionals',
  },
  { value: 'AMA', label: 'AMA — American Medical Association' },
  {
    value: 'ABPM',
    label: 'ABPM — American Board of Preventive Medicine',
  },
  {
    value: 'BACB',
    label: 'BACB — Behavior Analyst Certification Board',
  },
  {
    value: 'ABPN',
    label: 'ABPN — American Board of Psychiatry and Neurology',
  },
  { value: 'ABFM', label: 'ABFM — American Board of Family Medicine' },
  {
    value: 'ABIM',
    label: 'ABIM — American Board of Internal Medicine',
  },
  {
    value: 'ABNS',
    label: 'ABNS — American Board of Neurological Surgery',
  },
  {
    value: 'ABEM',
    label: 'ABEM — American Board of Emergency Medicine',
  },
  {
    value: 'NBCOT',
    label: 'NBCOT — National Board for Certification in Occupational Therapy',
  },
  { value: 'AOA', label: 'AOA — American Osteopathic Association' },
  { value: 'BPS', label: 'BPS — Board of Pharmacy Specialties' },
  {
    value: 'APTA MI',
    label: 'APTA MI — American Physical Therapy Association Michigan',
  },
  {
    value: 'NCCPA',
    label: 'NCCPA — National Commission on Certification of Physician Assistants',
  },
  {
    value: 'ABPP',
    label: 'ABPP — American Board of Professional Psychology',
  },
  {
    value: 'NBRC',
    label: 'NBRC — National Board for Respiratory Care',
  },
  {
    value: 'BCD',
    label: 'BCD — Board Certified Diplomate in Clinical Social Work',
  },
  {
    value: 'ANCDS',
    label: 'ANCDS — Academy of Neurologic Communication Disorders and Sciences',
  },
  {
    value: 'AANPCB',
    label: 'AANPCB — American Academy of Nurse Practitioners Certification Board',
  },
  { value: 'Other', label: 'Other' },
];

export const SPECIALTY_OPTIONS: readonly SelectOption[] = [
  { value: 'Adult Psych', label: 'Adult Psych' },
  { value: 'Child Psych', label: 'Child Psych' },
  { value: 'Co-occurring (MH & SUD)', label: 'Co-occurring (MH & SUD)' },
  { value: 'Eating Disorders', label: 'Eating Disorders' },
  { value: 'EMDR', label: 'EMDR' },
  { value: 'Infant Mental Health', label: 'Infant Mental Health' },
  {
    value: 'Prolonged Exposure Therapy',
    label: 'Prolonged Exposure Therapy',
  },
  { value: "Women's Specialty (SUD)", label: "Women's Specialty (SUD)" },
  { value: 'SUD Detox', label: 'SUD Detox' },
  {
    value: 'Opioid/Methadone Treatment Program (OTP)',
    label: 'Opioid/Methadone Treatment Program (OTP)',
  },
  { value: 'Trauma-Informed Care', label: 'Trauma-Informed Care' },
  { value: 'Applied Behavior Analysis (ABA)', label: 'Applied Behavior Analysis (ABA)' },
  { value: 'Other', label: 'Other' },
];

export const LANGUAGES_SPOKEN_OPTIONS: readonly SelectOption[] = [
  { value: 'English', label: 'English' },
  { value: 'Spanish', label: 'Spanish' },
  { value: 'Arabic', label: 'Arabic' },
  { value: 'American Sign Language (ASL)', label: 'American Sign Language (ASL)' },
  { value: 'Bengali', label: 'Bengali' },
  { value: 'Chinese (Mandarin)', label: 'Chinese (Mandarin)' },
  { value: 'Chinese (Cantonese)', label: 'Chinese (Cantonese)' },
  { value: 'French', label: 'French' },
  { value: 'German', label: 'German' },
  { value: 'Hindi', label: 'Hindi' },
  { value: 'Italian', label: 'Italian' },
  { value: 'Japanese', label: 'Japanese' },
  { value: 'Korean', label: 'Korean' },
  { value: 'Polish', label: 'Polish' },
  { value: 'Portuguese', label: 'Portuguese' },
  { value: 'Punjabi', label: 'Punjabi' },
  { value: 'Russian', label: 'Russian' },
  { value: 'Somali', label: 'Somali' },
  { value: 'Tagalog', label: 'Tagalog' },
  { value: 'Urdu', label: 'Urdu' },
  { value: 'Vietnamese', label: 'Vietnamese' },
  { value: 'Chaldean', label: 'Chaldean' },
  { value: 'Albanian', label: 'Albanian' },
  { value: 'Bosnian', label: 'Bosnian' },
  { value: 'Hmong', label: 'Hmong' },
  { value: 'Nepali', label: 'Nepali' },
  { value: 'Swahili', label: 'Swahili' },
];

export const US_STATE_OPTIONS: readonly SelectOption[] = [
  { value: 'MI', label: 'Michigan (MI)' },
  { value: 'OH', label: 'Ohio (OH)' },
  { value: 'IN', label: 'Indiana (IN)' },
  { value: 'IL', label: 'Illinois (IL)' },
  { value: 'WI', label: 'Wisconsin (WI)' },
  { value: 'MN', label: 'Minnesota (MN)' },
  { value: 'NY', label: 'New York (NY)' },
  { value: 'PA', label: 'Pennsylvania (PA)' },
];

export const DEGREE_OPTIONS: readonly SelectOption[] = [
  { value: 'BS', label: 'BS — Bachelor of Science' },
  { value: 'BA', label: 'BA — Bachelor of Arts' },
  { value: 'BSW', label: 'BSW — Bachelor of Social Work' },
  { value: 'MSW', label: 'MSW — Master of Social Work' },
  { value: 'MA', label: 'MA — Master of Arts' },
  { value: 'MS', label: 'MS — Master of Science' },
  { value: 'MSN', label: 'MSN — Master of Science in Nursing' },
  { value: 'DNP', label: 'DNP — Doctor of Nursing Practice' },
  { value: 'MD', label: 'MD — Doctor of Medicine' },
  { value: 'DO', label: 'DO — Doctor of Osteopathic Medicine' },
  { value: 'PhD', label: 'PhD — Doctor of Philosophy' },
  { value: 'PsyD', label: 'PsyD — Doctor of Psychology' },
];

export const TRAINING_TYPE_OPTIONS: readonly SelectOption[] = [
  { value: 'Internship', label: 'Internship' },
  { value: 'Residencies', label: 'Residencies' },
  { value: 'Fellowships', label: 'Fellowships' },
  { value: 'Preceptorships', label: 'Preceptorships' },
];

export const TRAINING_SPECIALTY_OPTIONS: readonly SelectOption[] = [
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

export const VERIFIER_ACCREDITING_ORG_OPTIONS: readonly SelectOption[] = [
  { value: 'COA', label: 'COA' },
  { value: 'NCQA', label: 'NCQA' },
  { value: 'Joint Commission', label: 'Joint Commission' },
  { value: 'URAC', label: 'URAC' },
  { value: 'CARF', label: 'CARF' },
  { value: 'None', label: 'None' },
  { value: 'Other', label: 'Other' },
];
