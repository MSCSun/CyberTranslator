namespace CyberTranslator.Business.Knowledge.Services;

public sealed class DocumentParserRegistry
{
    private readonly IReadOnlyList<IDocumentParser> _parsers;

    public DocumentParserRegistry(IEnumerable<IDocumentParser> parsers)
    {
        _parsers = parsers.ToList();
    }

    public IDocumentParser Resolve(string fileName, string? mimeType)
    {
        var parser = _parsers.FirstOrDefault(p => p.CanParse(fileName, mimeType));
        if (parser is null)
        {
            throw new InvalidOperationException(
                $"不支持的文件类型：{Path.GetExtension(fileName)}。" +
    "支持 TXT/MD/CSV、PDF、DOC/DOCX、XLS/XLSX、PPT/PPTX、HTML/RTF、图片，以及常见音视频（可转写或元数据入库）。");
        }

        return parser;
    }
}
