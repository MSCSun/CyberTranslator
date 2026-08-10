namespace CyberTranslator.Business.Knowledge.Models;

public static class KnowledgeGraphExtractStatus
{
    public const int None = 0;
    public const int Pending = 1;
    public const int Running = 2;
    public const int Ready = 3;
    public const int Failed = 4;
}
