namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeImageCaptionService
{
    /// <summary>
    /// 涓烘爲涓殑 image 鍧楃敓鎴愭弿杩帮紙杞け璐ワ細澶辫触鏃跺啓鍏ュ崰浣嶆枃妗堬紝涓嶆姏鍑猴級銆?
    /// </summary>
    Task<int> CaptionImagesAsync(
        Guid userId,
        ParsedAssetTree tree,
        string workDir,
        CancellationToken ct,
        Action<string>? onWarning = null);
}
