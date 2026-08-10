using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Services.Graph;
using CyberTranslator.Infrastructure.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// 验证滑窗切分：长文档应拆成多窗且受 ExtractMaxWindows 限制
var services = new ServiceCollection();
services.AddLogging();
services.Configure<KnowledgeOptions>(o =>
{
    o.Graph = new KnowledgeGraphOptions
    {
        Enabled = true,
        ExtractWindowChars = 2500,
        ExtractWindowOverlapChars = 400,
        ExtractMaxWindows = 3,
        MaxExtractChars = 12000
    };
});
services.AddSingleton<CyberTranslator.Core.Llm.ILLMClient, NoopLlm>();
services.AddSingleton<KnowledgeGraphExtractService>();

var sp = services.BuildServiceProvider();
var svc = sp.GetRequiredService<KnowledgeGraphExtractService>();

var chunks = new List<KnowledgeChunkEntity>();
for (var i = 0; i < 12; i++)
{
    chunks.Add(new KnowledgeChunkEntity
    {
        Id = Guid.NewGuid(),
        ChunkIndex = i,
        Content = new string('甲', 900) + $"chunk{i}"
    });
}

var method = typeof(KnowledgeGraphExtractService)
    .GetMethod("BuildWindows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
if (method is null)
{
    Console.WriteLine("FAIL: BuildWindows not found");
    return 1;
}

var windows = (List<List<KnowledgeChunkEntity>>)method.Invoke(svc, [chunks])!;
Console.WriteLine($"windows={windows.Count}");
foreach (var (w, idx) in windows.Select((w, i) => (w, i)))
{
    Console.WriteLine($"  window[{idx}] chunks={w.Count} indexes={string.Join(',', w.Select(c => c.ChunkIndex))} chars≈{w.Sum(c => c.Content.Length)}");
}

if (windows.Count is < 2 or > 3)
{
    Console.WriteLine("FAIL: expected 2..3 windows");
    return 2;
}

Console.WriteLine("OK");
return 0;

sealed class NoopLlm : CyberTranslator.Core.Llm.ILLMClient
{
    public Task<string> SendAsync(string prompt, bool jsonMode, CancellationToken ct, string? model = null, double? temperature = null, int? maxTokens = null)
        => Task.FromResult("""{"entities":[],"relations":[]}""");

    public async IAsyncEnumerable<string> StreamAsync(string prompt, CancellationToken ct, string? model = null, bool jsonMode = false, double? temperature = null, int? maxTokens = null)
    {
        await Task.CompletedTask;
        yield break;
    }

    public Task<string> SendWithImagesAsync(string prompt, IReadOnlyList<CyberTranslator.Core.Llm.VisionImageInput> images, CancellationToken ct, string? model = null, double? temperature = null, int? maxTokens = null)
        => Task.FromResult("");
}
