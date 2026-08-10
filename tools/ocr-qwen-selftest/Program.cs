using System.Net.Http.Json;
using System.Text.Json;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Services;
using CyberTranslator.Core.Llm;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var services = new ServiceCollection();
services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Information));
services.AddHttpClient();
services.Configure<KnowledgeOptions>(o =>
{
    o.LocalOcr = new KnowledgeLocalOcrOptions
    {
        Enabled = true,
        Model = "qwen2.5vl:latest",
        PreferOverAliyun = true,
        MaxTokens = 512,
        TimeoutSeconds = 300
    };
});
services.AddSingleton<ILLMClient, SimpleOllamaVisionClient>();
services.AddSingleton<OllamaLayoutOcrClient>();

var sp = services.BuildServiceProvider();
var ocr = sp.GetRequiredService<OllamaLayoutOcrClient>();
var path = args.Length > 0 ? args[0] : @"f:\cursorProject\90\output\ocr_qwen_test.png";
Console.WriteLine($"IsEnabled={ocr.IsEnabled}");
Console.WriteLine($"File={path}");
var result = await ocr.ParseAsync(path, Path.GetFileName(path), CancellationToken.None);
if (result is null)
{
    Console.WriteLine("RESULT=null");
    return 1;
}

Console.WriteLine($"Engine={result.Engine}");
Console.WriteLine("--- Markdown ---");
Console.WriteLine(result.Markdown);
var outPath = @"f:\cursorProject\90\output\ocr_client_result.txt";
await File.WriteAllTextAsync(outPath, result.Markdown);
Console.WriteLine($"Wrote {outPath}");
return 0;

sealed class SimpleOllamaVisionClient(IHttpClientFactory httpClientFactory) : ILLMClient
{
    private readonly HttpClient _http = httpClientFactory.CreateClient();
    private const string BaseUrl = "http://localhost:11434";

    public Task<string> SendAsync(string prompt, bool jsonMode, CancellationToken ct, string? model = null, double? temperature = null, int? maxTokens = null)
        => throw new NotSupportedException();

    public IAsyncEnumerable<string> StreamAsync(string prompt, CancellationToken ct, string? model = null, bool jsonMode = false, double? temperature = null, int? maxTokens = null)
        => throw new NotSupportedException();

    public async Task<string> SendWithImagesAsync(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        CancellationToken ct,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null)
    {
        _http.Timeout = TimeSpan.FromMinutes(10);
        var options = new Dictionary<string, object> { ["temperature"] = temperature ?? 0.1 };
        if (maxTokens is > 0) options["num_predict"] = maxTokens.Value;
        var messages = new List<Dictionary<string, object?>>
        {
            new()
            {
                ["role"] = "user",
                ["content"] = prompt,
                ["images"] = images.Select(i => Convert.ToBase64String(i.Bytes)).ToList()
            }
        };
        var request = new Dictionary<string, object?>
        {
            ["model"] = model ?? "qwen2.5vl:latest",
            ["stream"] = false,
            ["options"] = options,
            ["messages"] = messages
        };

        using var response = await _http.PostAsJsonAsync($"{BaseUrl}/api/chat", request, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: {raw}");

        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.GetProperty("message").GetProperty("content").GetString() ?? "";
    }
}
