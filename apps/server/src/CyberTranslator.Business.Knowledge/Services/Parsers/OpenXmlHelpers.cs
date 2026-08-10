using System.Text;
using DocumentFormat.OpenXml.Wordprocessing;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

internal static class OpenXmlHelpers
{
    public static MemoryStream Buffer(Stream stream)
    {
        var ms = new MemoryStream();
        stream.CopyTo(ms);
        ms.Position = 0;
        return ms;
    }

    public static string Normalize(string text)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        text = System.Text.RegularExpressions.Regex.Replace(text, @"[ \t]+\n", "\n");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\n{3,}", "\n\n");
        return text.Trim();
    }

    public static string CollectWordText(DocumentFormat.OpenXml.OpenXmlElement root)
    {
        var sb = new StringBuilder();
        foreach (var block in root.Elements())
        {
            if (block is Paragraph para)
            {
                var line = para.InnerText?.Trim();
                if (!string.IsNullOrWhiteSpace(line))
                    sb.AppendLine(line);
            }
            else if (block is Table table)
            {
                foreach (var row in table.Elements<TableRow>())
                {
                    var cells = row.Elements<TableCell>()
                        .Select(c => c.InnerText?.Trim() ?? "")
                        .Where(c => c.Length > 0);
                    var line = string.Join(" | ", cells);
                    if (!string.IsNullOrWhiteSpace(line))
                        sb.AppendLine(line);
                }
            }
            else
            {
                foreach (var nested in block.Descendants<Paragraph>())
                {
                    var nestedLine = nested.InnerText?.Trim();
                    if (!string.IsNullOrWhiteSpace(nestedLine))
                        sb.AppendLine(nestedLine);
                }
            }
        }

        if (sb.Length < 8)
        {
            foreach (var t in root.Descendants<Text>())
            {
                var v = t.Text?.Trim();
                if (!string.IsNullOrWhiteSpace(v))
                    sb.AppendLine(v);
            }
        }

        return sb.ToString().Trim();
    }

    public static string GetCellText(
        DocumentFormat.OpenXml.Spreadsheet.Cell cell,
        DocumentFormat.OpenXml.Spreadsheet.SharedStringTable? shared)
    {
        var value = cell.CellValue?.InnerText ?? "";
        if (cell.DataType?.Value == DocumentFormat.OpenXml.Spreadsheet.CellValues.SharedString
            && int.TryParse(value, out var idx)
            && shared is not null
            && idx >= 0
            && idx < shared.ChildElements.Count)
        {
            return shared.ElementAt(idx).InnerText?.Trim() ?? "";
        }

        if (cell.DataType?.Value == DocumentFormat.OpenXml.Spreadsheet.CellValues.InlineString)
            return cell.InlineString?.InnerText?.Trim() ?? "";

        return value.Trim();
    }

    public static bool LooksLikeZip(Stream stream)
    {
        if (!stream.CanSeek) return false;
        var pos = stream.Position;
        Span<byte> header = stackalloc byte[4];
        var read = stream.Read(header);
        stream.Position = pos;
        return read >= 2 && header[0] == 0x50 && header[1] == 0x4B;
    }
}
