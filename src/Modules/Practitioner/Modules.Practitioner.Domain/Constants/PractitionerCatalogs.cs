namespace Modules.Practitioner.Domain.Constants;

public static class PractitionerCatalogs
{
    public static readonly IReadOnlySet<string> InvalidCountyEntries =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "USA",
            "U.S.A.",
            "United States",
            "United States of America",
            "US",
            "N/A",
        };

    public static readonly IReadOnlySet<string> LaraLicenseTypes =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "Acupuncture",
            "Audiology",
            "Addiction Medicine",
            "Behavior Analysts",
            "Counseling",
            "Genetic Counseling",
            "Marriage and Family Therapy",
            "Massage Therapy",
            "Medicine",
            "Nursing",
            "Nursing Home Administrator",
            "Occupational Therapy",
            "Osteopathic Medicine & Surgery",
            "Pharmacy",
            "Physical Therapy",
            "Physician Assistant (PA)",
            "Psychology",
            "Psychiatry",
            "Respiratory Care",
            "Social Worker",
            "Speech-Language Pathology",
            "Nurse Practitioner (NP)",
            "Other",
        };

    public static readonly IReadOnlySet<string> BoardCertifications =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "MCBAP- MI Certification Board for Addiction Professionals",
            "AMA- American Medical Association",
            "ABPM- American Board of Preventative Medicine",
            "BACB - Behavior Analyst Certification Board",
            "ABPN - American Board of Psychiatry and Neurology",
            "ABFM - American Board of Family Medicine",
            "ABIM- American Board of Internal Medicine",
            "ABNS- American Board of Neurological Surgery",
            "ABEM- American Board of Emergency Medicine",
            "NBCOT-National Board for Certification in Occupational Therapy",
            "AOA- American Osteopathic Association Board Certification",
            "BPS",
            "APTA MI",
            "NCCPA- National Commission for Certifying Physician Assistants",
            "ABPP - American Board of Professional Psychology",
            "NBRC",
            "BCD- Board Certified Diplomate in Clinical Social Work",
            "ANCDS- Academy of Neurologic Communication Disorders and Sciences",
            "AANPCB- American Academy of Nurse Practitioners Certification Board",
            "Other",
        };

    public static readonly IReadOnlySet<string> NursingCertifications =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "PMHNP-BC", "PMHCNS-BC", "PMH-BC", "FNP-BC", "FNP-C", "AGPCNP-BC", "A-GNP",
            "AGACNP-BC", "ACNPC-AG", "ENP-C", "ENP-BC", "PNP-PC", "PNP-AC", "PPCNP-BC",
            "PMHS", "WHNP-BC", "NNP-BC", "CNM", "CRNA", "AGCNS-BC", "ACCNS-AG",
            "ACCNS-P", "ACCNS-N", "CARN-AP", "CARN", "CEN", "CPEN", "TCRN",
            "CFRN", "CTRN", "CCRN", "CCRN-K", "CCRN-E", "PCCN", "CMC",
            "CSC", "CNML", "NE-BC", "NEA-BC", "NPD-BC", "NI-BC", "AMB-BC",
            "MEDSURG-BC", "CMSRN", "GERO-BC", "CV-BC", "PAIN-BC", "PED-BC", "CPN",
            "OCN", "AOCNP", "AOCNS", "BMTCN", "CPHON", "CBCN", "CHPN",
            "ACHPN", "CHPPN", "CHPLN", "CHPCA", "CNOR", "CRNFA", "CPAN",
            "CAPA", "CNRN", "SCRN", "CRRN", "CNN", "CNN-NP", "CDN",
            "CGRN", "CWOCN", "CWCN", "COCN", "CCCN", "CFCN", "CWON",
            "WCC", "CDC", "BC-ADM", "CIC", "CCM", "RN-BC-CM", "CPHQ",
            "CNE", "CNEcl", "CNL", "COHN", "COHN-S", "NCSN", "SANE-A",
            "SANE-P", "AFN-BC", "RNC-OB", "RNC-MNN", "RNC-NIC", "RNC-LRN", "C-EFM",
            "C-NPT", "IBCLC", "CRNI", "VA-BC", "CGN", "CDDN", "CCHP-RN",
            "CCHP-NP", "CHSE", "CPPS", "ACRN", "AACRN", "CBN", "CPAN-R",
            "DCN", "DCNP", "ONC", "OCNS-C", "ONP-C", "CRNO", "CORLN",
            "CURN", "CUNP", "CPSN", "CANS", "CCCTM", "CHFN", "CVRN-BC",
            "FNE", "HNB-BC", "HN-BC", "AHN-BC", "HWNC-BC", "NC-BC", "LNC",
            "M-S-BC", "NVRN-BC", "ANVP-BC", "PCNS-BC", "RN-FCN", "RN-RH", "SHPN",
            "TNS", "TNCC", "ENPC", "MI-APN",
        };
}
