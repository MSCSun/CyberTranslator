using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

public sealed class XlsxDocumentParser : IDocumentParser
{
    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".xlsx" or ".xlsm"
               || string.Equals(mimeType,
                   "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                   StringComparison.OrdinalIgnoreCase);
    }

    public Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        using var ms = OpenXmlHelpers.Buffer(stream);
        try
        {
            using var doc = SpreadsheetDocument.Open(ms, false);
            var wb = doc.WorkbookPart ?? throw new InvalidOperationException("Excel 工作簿为空。");
            var shared = wb.SharedStringTablePart?.SharedStringTable;
            var sb = new StringBuilder();

            var sheets = wb.Workbook?.Sheets?.Elements<DocumentFormat.OpenXml.Spreadsheet.Sheet>() ?? [];
            foreach (var sheet in sheets)
            {
                ct.ThrowIfCancellationRequested();
                var name = sheet.Name?.Value ?? "Sheet";
                if (sheet.Id?.Value is null) continue;
                if (wb.GetPartById(sheet.Id.Value) is not WorksheetPart wsPart) continue;
                sb.AppendLine($"## {name}");
                var sheetData = wsPart.Worksheet?.GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.SheetData>();
                if (sheetData is null) continue;

                foreach (var row in sheetData.Elements<DocumentFormat.OpenXml.Spreadsheet.Row>())
                {
                    var cells = row.Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>()
                        .Select(c => OpenXmlHelpers.GetCellText(c, shared))
                        .Where(c => !string.IsNullOrWhiteSpace(c));
                    var line = string.Join("\t", cells);
                    if (!string.IsNullOrWhiteSpace(line))
                        sb.AppendLine(line);
                }

                sb.AppendLine();
            }

            var text = OpenXmlHelpers.Normalize(sb.ToString());
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException("Excel 未提取到单元格文本。");

            return Task.FromResult(new ParsedDocument(
                Path.GetFileNameWithoutExtension(fileName),
                text,
                null));
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Excel 解析失败：{ex.Message}", ex);
        }
    }
}

/// <summary>PPTX 幻灯片文本。</summary>
