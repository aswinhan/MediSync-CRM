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
        "CARF",
        "JCAHO",
        "COA",
        "NCQA",
        "URAC",
        "AAAHC",
        "ACHC",
        "CHAP",
        "None",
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
        "Accessible Treatment Rooms",
        "Accessible Restrooms",
        "Automatic Doors/Doorbell",
        "Elevator or No Steps",
        "Grab Bars in Restrooms",
        "Handicap Accessible Office Building",
        "Hearing-Impaired",
        "Intercoms in Residential Bathrooms",
        "Interpreters Available",
        "Reasonable Accommodations",
        "Speech Impaired",
        "Visually Impaired",
        "Wheelchair",
        "None",
        "Other",
    ];
}
