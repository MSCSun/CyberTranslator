namespace CyberTranslator.Business.Knowledge.Models;

public sealed record ExtractedDocImage(
    string RelativePath,
    int? Page,
    int? Slide,
    string? NearbyText);
