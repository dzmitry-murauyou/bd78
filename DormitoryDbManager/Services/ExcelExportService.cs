using System.Data;
using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace DormitoryDbManager.Services;

public static class ExcelExportService
{
    private static readonly char[] InvalidSheetChars = { ':', '\\', '/', '?', '*', '[', ']' };

    public static void ExportDataTable(DataTable table, string filePath, string sheetName = "Результат")
    {
        using var workbook = new XLWorkbook();
        AddWorksheet(workbook, table, sheetName);
        workbook.SaveAs(filePath);
    }

    public static void ExportDatabase(IDictionary<string, DataTable> tables, string filePath)
    {
        using var workbook = new XLWorkbook();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (rawName, table) in tables)
        {
            var safeName = SanitizeSheetName(rawName, usedNames);
            usedNames.Add(safeName);
            AddWorksheet(workbook, table, safeName);
        }

        if (workbook.Worksheets.Count == 0)
        {
            workbook.Worksheets.Add("Пусто");
        }

        workbook.SaveAs(filePath);
    }

    public static void ExportToCsv(DataTable table, string filePath)
    {
        var sb = new StringBuilder();
        var cols = table.Columns.Cast<DataColumn>().Select(c => EscapeCsv(c.ColumnName));
        sb.AppendLine(string.Join(";", cols));

        foreach (DataRow row in table.Rows)
        {
            var cells = new string[table.Columns.Count];
            for (int i = 0; i < table.Columns.Count; i++)
            {
                var val = row[i];
                cells[i] = val is null || val == DBNull.Value
                    ? string.Empty
                    : EscapeCsv(Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty);
            }
            sb.AppendLine(string.Join(";", cells));
        }

        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private static void AddWorksheet(XLWorkbook workbook, DataTable table, string sheetName)
    {
        var safeName = SanitizeSheetName(sheetName, workbook.Worksheets.Select(w => w.Name).ToHashSet(StringComparer.OrdinalIgnoreCase));
        var ws = workbook.Worksheets.Add(safeName);

        int colCount = table.Columns.Count;
        if (colCount == 0)
            return;

        for (int c = 0; c < colCount; c++)
        {
            ws.Cell(1, c + 1).Value = table.Columns[c].ColumnName;
        }

        int rowCount = table.Rows.Count;
        for (int r = 0; r < rowCount; r++)
        {
            var dataRow = table.Rows[r];
            for (int c = 0; c < colCount; c++)
            {
                SetCellValue(ws.Cell(r + 2, c + 1), dataRow[c]);
            }
        }

        var headerRange = ws.Range(1, 1, 1, colCount);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Font.FontColor = XLColor.White;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A5F");
        headerRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        if (rowCount > 0)
        {
            var dataRange = ws.Range(1, 1, rowCount + 1, colCount);
            dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            dataRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
            dataRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");
            dataRange.SetAutoFilter();
        }
        else
        {
            headerRange.SetAutoFilter();
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns(1, colCount).AdjustToContents();
        foreach (var col in ws.Columns(1, colCount))
        {
            if (col.Width > 50)
                col.Width = 50;
            else if (col.Width < 10)
                col.Width = 10;
        }
    }

    private static void SetCellValue(IXLCell cell, object? value)
    {
        if (value is null || value == DBNull.Value)
        {
            cell.Value = Blank.Value;
            return;
        }

        switch (value)
        {
            case DateOnly d:
                cell.Value = d.ToDateTime(TimeOnly.MinValue);
                cell.Style.DateFormat.Format = "yyyy-MM-dd";
                break;
            case TimeOnly t:
                cell.Value = t.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                break;
            case DateTime dt:
                cell.Value = dt;
                cell.Style.DateFormat.Format = dt.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss";
                break;
            case DateTimeOffset dto:
                cell.Value = dto.DateTime;
                cell.Style.DateFormat.Format = "yyyy-MM-dd HH:mm:ss";
                break;
            case bool b:
                cell.Value = b;
                break;
            case byte by:
                cell.Value = (int)by;
                break;
            case short s:
                cell.Value = (int)s;
                break;
            case int i:
                cell.Value = i;
                break;
            case long l:
                cell.Value = l;
                break;
            case float f:
                cell.Value = (double)f;
                break;
            case double dbl:
                cell.Value = dbl;
                break;
            case decimal dec:
                cell.Value = dec;
                break;
            case byte[] bytes:
                cell.Value = $"[BLOB {bytes.Length} bytes]";
                break;
            default:
                cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                break;
        }
    }

    private static string SanitizeSheetName(string rawName, HashSet<string> usedNames)
    {
        var cleaned = new string(rawName.Select(ch => InvalidSheetChars.Contains(ch) ? '_' : ch).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
            cleaned = "Лист";

        if (cleaned.Length > 31)
            cleaned = cleaned[..31];

        var candidate = cleaned;
        int suffix = 1;
        while (usedNames.Contains(candidate))
        {
            var suffixStr = $"_{suffix++}";
            var maxBaseLen = Math.Max(1, 31 - suffixStr.Length);
            candidate = (cleaned.Length > maxBaseLen ? cleaned[..maxBaseLen] : cleaned) + suffixStr;
        }

        return candidate;
    }
}
