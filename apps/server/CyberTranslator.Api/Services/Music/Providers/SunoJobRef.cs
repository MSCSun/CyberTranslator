using System.Text.Json;

namespace CyberTranslator.Api.Services.Music.Providers;

public sealed record SunoJobRef(string SongId, string Model, string BaseUrl)
{
    public static SunoJobRef Parse(string externalJobId)
    {
        if (externalJobId.StartsWith('{'))
        {
            return JsonSerializer.Deserialize<SunoJobRef>(externalJobId)
                ?? throw new InvalidOperationException("无效的 Suno 任务引用。");
        }

        return new SunoJobRef(externalJobId, "suno-v5-5", "https://www.suno-api.io");
    }
}
