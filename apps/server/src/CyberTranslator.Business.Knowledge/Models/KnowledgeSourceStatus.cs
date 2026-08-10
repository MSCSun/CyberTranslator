namespace CyberTranslator.Business.Knowledge.Models;

public static class KnowledgeSourceStatus
{
    public const int Pending = 0;
    public const int Parsing = 1;
    public const int Extracting = 2;
    public const int Indexing = 3;
    public const int Ready = 4;
    public const int Failed = 5;
}
