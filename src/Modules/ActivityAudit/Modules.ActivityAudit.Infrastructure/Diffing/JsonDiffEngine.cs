using System.Text;
using System.Text.Json;
using Modules.ActivityAudit.Domain.ValueObjects;

namespace Modules.ActivityAudit.Infrastructure.Diffing;

public sealed class JsonDiffEngine
{
    public const int SalesforceChangeLogMaxLength = 32_000;
    private const string RedactedValue = "[REDACTED]";
    private const string TruncationNotice = "\n... [truncated to comply with 32,000-char Complete_ChangeLog__c limit]";

    private static readonly string[] SensitiveKeyFragments =
    [
        "taxid",
        "ein",
        "ssn",
        "clientsecret",
        "password",
        "sharedkey",
        "versiondata",
        "secret",
        "token",
        "privatekey",
    ];

    public IReadOnlyList<AuditFieldDiff> ComputeDiffs(
        string? previousSnapshotJson,
        string? currentSnapshotJson)
    {
        var previousMap = FlattenJsonSnapshot(previousSnapshotJson);
        var currentMap = FlattenJsonSnapshot(currentSnapshotJson);

        var allPaths = previousMap.Keys
            .Union(currentMap.Keys, StringComparer.Ordinal)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        var diffs = new List<AuditFieldDiff>();
        foreach (var fieldPath in allPaths)
        {
            var beforeValue = previousMap.GetValueOrDefault(fieldPath, "—");
            var afterValue = currentMap.GetValueOrDefault(fieldPath, "—");

            if (string.Equals(beforeValue, afterValue, StringComparison.Ordinal))
            {
                continue;
            }

            diffs.Add(new AuditFieldDiff
            {
                FieldPath = fieldPath,
                FieldLabel = FormatFieldLabel(fieldPath),
                BeforeValue = beforeValue,
                AfterValue = afterValue,
            });
        }

        return diffs;
    }

    public string GenerateMdHhsChangeLogSummary(
        string previousSnapshotJson,
        string currentSnapshotJson,
        IReadOnlyList<string> updatedDocumentTypes)
    {
        var diffs = ComputeDiffs(previousSnapshotJson, currentSnapshotJson);
        var builder = new StringBuilder();

        builder.AppendLine("MDHHS Credentialing Change Summary:");

        if (diffs.Count == 0 && updatedDocumentTypes.Count == 0)
        {
            builder.AppendLine("- No field or document modifications detected.");
            return builder.ToString().TrimEnd();
        }

        foreach (var diffItem in diffs)
        {
            var line = $"- {diffItem.FieldLabel}: \"{diffItem.BeforeValue}\" -> \"{diffItem.AfterValue}\"";
            if (!TryAppendLineWithinCap(builder, line))
            {
                return ApplyTruncationNotice(builder);
            }
        }

        if (updatedDocumentTypes.Count > 0)
        {
            if (!TryAppendLineWithinCap(builder, "Updated Documents:"))
            {
                return ApplyTruncationNotice(builder);
            }

            foreach (var documentType in updatedDocumentTypes.Where(item => !string.IsNullOrWhiteSpace(item)))
            {
                var docLine = $"- Document Attached/Updated: {documentType.Trim()}";
                if (!TryAppendLineWithinCap(builder, docLine))
                {
                    return ApplyTruncationNotice(builder);
                }
            }
        }

        var output = builder.ToString().TrimEnd();
        return output.Length <= SalesforceChangeLogMaxLength
            ? output
            : output[..SalesforceChangeLogMaxLength];
    }

    public string GenerateChangeLogPreview(
        IReadOnlyList<AuditFieldDiff> diffs,
        string entityDisplayName,
        string actionName,
        string? reason)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"MDHHS Complete_ChangeLog__c Preview ({entityDisplayName} — {actionName}):");

        if (!string.IsNullOrWhiteSpace(reason))
        {
            if (!TryAppendLineWithinCap(builder, $"- Reason: {reason.Trim()}"))
            {
                return ApplyTruncationNotice(builder);
            }
        }

        if (diffs.Count == 0)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                builder.AppendLine($"- Action '{actionName}' recorded with no field-level modifications.");
            }

            return builder.ToString().TrimEnd();
        }

        foreach (var diffItem in diffs)
        {
            var line = $"- {diffItem.FieldLabel}: \"{diffItem.BeforeValue}\" -> \"{diffItem.AfterValue}\"";
            if (!TryAppendLineWithinCap(builder, line))
            {
                return ApplyTruncationNotice(builder);
            }
        }

        var output = builder.ToString().TrimEnd();
        return output.Length <= SalesforceChangeLogMaxLength
            ? output
            : output[..SalesforceChangeLogMaxLength];
    }

    private static bool TryAppendLineWithinCap(StringBuilder builder, string line)
    {
        var projectedLength = builder.Length + line.Length + Environment.NewLine.Length;
        if (projectedLength > SalesforceChangeLogMaxLength - TruncationNotice.Length)
        {
            return false;
        }

        builder.AppendLine(line);
        return true;
    }

    private static string ApplyTruncationNotice(StringBuilder builder)
    {
        var maxPrefixLength = SalesforceChangeLogMaxLength - TruncationNotice.Length;
        var currentText = builder.ToString().TrimEnd();
        if (currentText.Length > maxPrefixLength)
        {
            currentText = currentText[..maxPrefixLength];
        }

        var combined = $"{currentText}{TruncationNotice}";
        return combined.Length <= SalesforceChangeLogMaxLength
            ? combined
            : combined[..SalesforceChangeLogMaxLength];
    }

    private static Dictionary<string, string> FlattenJsonSnapshot(string? jsonText)
    {
        var flattened = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(jsonText))
        {
            return flattened;
        }

        using var document = JsonDocument.Parse(jsonText);
        FlattenElement(document.RootElement, string.Empty, flattened);
        return flattened;
    }

    private static void FlattenElement(
        JsonElement element,
        string prefix,
        Dictionary<string, string> targetMap)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var nextPath = string.IsNullOrEmpty(prefix)
                        ? property.Name
                        : $"{prefix}.{property.Name}";
                    FlattenElement(property.Value, nextPath, targetMap);
                }
                break;

            case JsonValueKind.Array:
                var itemIndex = 0;
                foreach (var arrayItem in element.EnumerateArray())
                {
                    var indexedPath = $"{prefix}[{itemIndex}]";
                    FlattenElement(arrayItem, indexedPath, targetMap);
                    itemIndex++;
                }
                if (itemIndex == 0 && !string.IsNullOrEmpty(prefix))
                {
                    targetMap[prefix] = "[]";
                }
                break;

            case JsonValueKind.String:
                AssignWithRedaction(prefix, element.GetString() ?? string.Empty, targetMap);
                break;

            case JsonValueKind.Number:
                AssignWithRedaction(prefix, element.GetRawText(), targetMap);
                break;

            case JsonValueKind.True:
            case JsonValueKind.False:
                AssignWithRedaction(prefix, element.GetBoolean() ? "true" : "false", targetMap);
                break;

            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                AssignWithRedaction(prefix, "—", targetMap);
                break;
        }
    }

    private static void AssignWithRedaction(
        string fieldPath,
        string rawValue,
        Dictionary<string, string> targetMap)
    {
        if (string.IsNullOrEmpty(fieldPath))
        {
            return;
        }

        targetMap[fieldPath] = IsSensitiveFieldPath(fieldPath) && rawValue != "—"
            ? RedactedValue
            : rawValue;
    }

    private static bool IsSensitiveFieldPath(string fieldPath)
    {
        var normalized = fieldPath.ToLowerInvariant();
        return SensitiveKeyFragments.Any(fragment =>
            normalized.Contains(fragment, StringComparison.Ordinal));
    }

    private static string FormatFieldLabel(string fieldPath)
    {
        var segments = fieldPath.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var formattedSegments = segments.Select(segment =>
        {
            var cleanSegment = segment.Replace("[", " #", StringComparison.Ordinal)
                .Replace("]", string.Empty, StringComparison.Ordinal);
            return HumanizePascalOrCamelCase(cleanSegment);
        });

        return string.Join(" → ", formattedSegments);
    }

    private static string HumanizePascalOrCamelCase(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return token;
        }

        var builder = new StringBuilder(token.Length + 8);
        for (var index = 0; index < token.Length; index++)
        {
            var currentChar = token[index];
            if (index > 0 &&
                char.IsUpper(currentChar) &&
                char.IsLetterOrDigit(token[index - 1]) &&
                !char.IsUpper(token[index - 1]))
            {
                builder.Append(' ');
            }
            else if (index == 0)
            {
                currentChar = char.ToUpperInvariant(currentChar);
            }

            builder.Append(currentChar);
        }

        return builder.ToString();
    }
}
