function escapeCsvCell(rawValue: string | number | boolean | undefined): string {
  const stringValue = rawValue === undefined ? '' : String(rawValue);
  if (
    stringValue.includes(',') ||
    stringValue.includes('"') ||
    stringValue.includes('\n')
  ) {
    return `"${stringValue.replaceAll('"', '""')}"`;
  }
  return stringValue;
}

export function downloadTextFile(
  fileName: string,
  content: string,
  mimeType: string,
): void {
  const blob = new Blob([content], { type: mimeType });
  const objectUrl = URL.createObjectURL(blob);
  const anchorElement = document.createElement('a');
  anchorElement.href = objectUrl;
  anchorElement.download = fileName;
  document.body.appendChild(anchorElement);
  anchorElement.click();
  document.body.removeChild(anchorElement);
  URL.revokeObjectURL(objectUrl);
}

export function exportRecordsAsCsv<TRecord extends object>(
  fileName: string,
  records: readonly TRecord[],
  columns: readonly { key: keyof TRecord; header: string }[],
): void {
  const headerLine = columns
    .map((columnItem) => escapeCsvCell(columnItem.header))
    .join(',');

  const rowLines = records.map((recordItem) =>
    columns
      .map((columnItem) => {
        const cellValue = recordItem[columnItem.key];
        return escapeCsvCell(
          typeof cellValue === 'string' ||
            typeof cellValue === 'number' ||
            typeof cellValue === 'boolean'
            ? cellValue
            : undefined,
        );
      })
      .join(','),
  );

  const csvOutput = [headerLine, ...rowLines].join('\n');
  downloadTextFile(fileName, csvOutput, 'text/csv;charset=utf-8;');
}

export function exportRecordsAsJson<TRecord extends object>(
  fileName: string,
  records: readonly TRecord[],
): void {
  const jsonOutput = JSON.stringify(records, null, 2);
  downloadTextFile(fileName, jsonOutput, 'application/json;charset=utf-8;');
}
