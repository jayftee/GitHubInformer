using ClosedXML.Excel;

namespace GitHubInformer.Exports;

/// <summary>
/// Writes <see cref="ExportSheet"/>s into an <c>.xlsx</c> workbook, so every export (the dashboard's downloads and the
/// Digest's attachments) shares one look: bold shaded headings, merged group headings, a totals row, clickable links,
/// a frozen header and an auto-filter on detail sheets.
/// </summary>
public static class WorkbookBuilder
{
    private const string DateFormat = "yyyy-mm-dd";
    private const string TimestampFormat = "yyyy-mm-dd hh:mm";

    // Wide enough for a repo name or a short title; columns are not sized from their content, which needs font metrics.
    private const double LabelColumnWidth = 32;
    private const double CountColumnWidth = 11;
    private const double DetailColumnWidth = 16;
    private const double WideDetailColumnWidth = 60;

    private static readonly XLColor _headingFill = XLColor.FromHtml("#DDE3EA");
    private static readonly XLColor _totalsFill = XLColor.FromHtml("#F0F2F5");
    private static readonly XLColor _spelledOutFont = XLColor.FromHtml("#666666");

    /// <summary>Builds a workbook with the given sheets, in order.</summary>
    /// <param name="sheets">The sheets.</param>
    /// <returns>The <c>.xlsx</c> bytes.</returns>
    public static byte[] Build(IEnumerable<ExportSheet> sheets)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        using var workbook = new XLWorkbook();
        foreach (var sheet in sheets)
        {
            var worksheet = workbook.Worksheets.Add(sheet.Name);
            switch (sheet)
            {
                case SummarySheet summary:
                    WriteSummary(worksheet, summary);
                    break;
                case DetailSheet detail:
                    WriteDetail(worksheet, detail);
                    break;
                default:
                    throw new ArgumentException($"Unknown sheet type {sheet.GetType().Name}.", nameof(sheets));
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteSummary(IXLWorksheet sheet, SummarySheet summary)
    {
        for (var i = 0; i < summary.Scope.Count; i++)
        {
            sheet.Cell(i + 1, 1).Value = summary.Scope[i];
        }

        if (summary.Scope.Count > 0)
        {
            sheet.Cell(1, 1).Style.Font.Bold = true;
        }

        var groupRow = summary.Scope.Count + 2;
        var columnRow = groupRow + 1;
        var columnCount = summary.Groups.Sum(g => g.Columns.Count);
        WriteGroupedHeadings(sheet, summary, groupRow);

        var row = columnRow + 1;
        foreach (var summaryRow in summary.Rows)
        {
            WriteSummaryRow(sheet, row++, summaryRow.Label, summaryRow.Cells);
        }

        var totals = summary.Totals ?? Enumerable.Range(0, columnCount)
            .Select(i => ExportValue.Number(summary.Rows.Sum(r => r.Cells[i].IsNumber ? (int)r.Cells[i].Value! : 0)))
            .ToList();
        WriteSummaryRow(sheet, row, SummarySheet.TotalLabel, totals);
        var totalsRange = sheet.Range(row, 1, row, columnCount + 1);
        totalsRange.Style.Font.Bold = true;
        totalsRange.Style.Fill.BackgroundColor = _totalsFill;
        totalsRange.Style.Border.TopBorder = XLBorderStyleValues.Thin;

        sheet.Column(1).Width = LabelColumnWidth;
        sheet.Columns(2, columnCount + 1).Width = CountColumnWidth;
        sheet.SheetView.Freeze(columnRow, 1);
    }

    private static void WriteGroupedHeadings(IXLWorksheet sheet, SummarySheet summary, int groupRow)
    {
        var columnRow = groupRow + 1;
        sheet.Cell(groupRow, 1).Value = summary.RowHeading;
        sheet.Range(groupRow, 1, columnRow, 1).Merge();

        var column = 2;
        foreach (var group in summary.Groups)
        {
            sheet.Cell(groupRow, column).Value = group.Heading;
            var groupRange = sheet.Range(groupRow, column, groupRow, column + group.Columns.Count - 1);
            if (group.Columns.Count > 1)
            {
                groupRange.Merge();
            }

            groupRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            foreach (var heading in group.Columns)
            {
                sheet.Cell(columnRow, column++).Value = heading;
            }
        }

        var headings = sheet.Range(groupRow, 1, columnRow, column - 1);
        headings.Style.Font.Bold = true;
        headings.Style.Fill.BackgroundColor = _headingFill;
        headings.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        headings.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        headings.Style.Alignment.WrapText = true;
    }

    private static void WriteSummaryRow(IXLWorksheet sheet, int row, string label, IReadOnlyList<ExportValue> cells)
    {
        sheet.Cell(row, 1).Value = label;
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = sheet.Cell(row, i + 2);
            Write(cell, cells[i]);
            if (cells[i].Value is string)
            {
                // A spelled-out state (Not enabled, No data yet) reads apart from the counts.
                cell.Style.Font.Italic = true;
                cell.Style.Font.FontColor = _spelledOutFont;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }
        }
    }

    private static void WriteDetail(IXLWorksheet sheet, DetailSheet detail)
    {
        for (var c = 0; c < detail.Columns.Count; c++)
        {
            sheet.Cell(1, c + 1).Value = detail.Columns[c];
        }

        var header = sheet.Range(1, 1, 1, detail.Columns.Count);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = _headingFill;

        for (var r = 0; r < detail.Rows.Count; r++)
        {
            for (var c = 0; c < detail.Rows[r].Count; c++)
            {
                Write(sheet.Cell(r + 2, c + 1), detail.Rows[r][c]);
            }
        }

        for (var c = 1; c <= detail.Columns.Count; c++)
        {
            var isWide = detail.Rows.Any(r => r[c - 1].Value is string text && text.Length > DetailColumnWidth);
            sheet.Column(c).Width = isWide ? WideDetailColumnWidth : DetailColumnWidth;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, detail.Rows.Count + 1, detail.Columns.Count).SetAutoFilter();
    }

    private static void Write(IXLCell cell, ExportValue value)
    {
        switch (value.Value)
        {
            case int number:
                cell.Value = number;
                break;
            case DateTime date:
                cell.Value = date;
                cell.Style.NumberFormat.Format = value.HasTime ? TimestampFormat : DateFormat;
                break;
            case string text:
                cell.Value = text;
                break;
            default:
                return;
        }

        if (value.Link is { } link)
        {
            cell.SetHyperlink(new XLHyperlink(link));
        }
    }
}
