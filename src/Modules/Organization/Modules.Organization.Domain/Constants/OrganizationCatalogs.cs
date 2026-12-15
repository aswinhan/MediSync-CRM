namespace Modules.Organization.Domain.Constants;

public static class OrganizationCatalogs
{
    public const string SpecialtyOtherValue = "Other (Specify)";
    public const string GenericOtherValue = "Other";

    public static readonly IReadOnlySet<string> InvalidCountyEntries =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "USA",
            "US",
            "United States",
            "United States of America",
            "N/A",
            "None",
            "Unknown",
        };

    public static readonly IReadOnlyList<string> AccreditingBodies =
    [
        "MDCH",
        "CARF",
        "TJC",
        "NCQA",
        "URAC",
        "CHAP",
        "COA",
        "AOA",
        "Other",
    ];

    public static readonly IReadOnlyList<string> Specialties =
    [
        "EMDR",
        "Child Psych",
        "Adult Psych",
        "Infant Mental Health",
        "Eating Disorders",
        "Prolonged Exposure Therapy",
        "Co-occurring (MH & SUD)",
        SpecialtyOtherValue,
    ];

    public static readonly IReadOnlyList<string> AccessibilityAccommodations =
    [
        "Accessible Alarms",
        "Accessible Drinking Fountains",
        "Accessible Entrance",
        "Accessible Parking",
        "Accessible Route",
        "Accessible Telephones",
        "Accessible treatment rooms",
        "Accessible restrooms",
        "Automatic doors/doorbell",
        "Elevator or no steps",
        "Grab bars in restrooms",
        "Handicap accessible office building",
        "Hearing-Impaired",
        "Intercoms in residential bathrooms",
        "Interpreters available",
        "Reasonable accommodations",
        "Speech Impaired",
        "Visually Impaired",
        "Wheelchair",
        "None",
        "Other",
    ];
}
