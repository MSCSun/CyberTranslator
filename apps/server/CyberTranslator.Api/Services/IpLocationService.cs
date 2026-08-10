using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace CyberTranslator.Api.Services;

public interface IIpLocationService
{
    Task<IpLocationResult> ResolveAsync(string? ipAddress, CancellationToken ct = default);
}

public sealed record IpLocationResult(
    string LoginLocation,
    string? Country,
    string? Region,
    string? City);

public sealed class IpLocationService : IIpLocationService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<IpLocationService> _logger;

    public IpLocationService(IHttpClientFactory httpClientFactory, ILogger<IpLocationService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<IpLocationResult> ResolveAsync(string? ipAddress, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ipAddress) || ClientInfoHelper.IsPrivateOrLocalIp(ipAddress))
        {
            return new IpLocationResult("内网 / 本地", null, null, null);
        }

        try
        {
            using var client = _httpClientFactory.CreateClient(nameof(IpLocationService));
            client.Timeout = TimeSpan.FromSeconds(3);
            var url = $"http://ip-api.com/json/{Uri.EscapeDataString(ipAddress)}?lang=zh-CN&fields=status,country,regionName,city";
            var payload = await client.GetFromJsonAsync<IpApiResponse>(url, ct);
            if (payload is null || !string.Equals(payload.Status, "success", StringComparison.OrdinalIgnoreCase))
            {
                return new IpLocationResult("未知位置", null, null, null);
            }

            var parts = new[] { payload.Country, payload.RegionName, payload.City }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();
            var location = parts.Count > 0 ? string.Join(" · ", parts) : "未知位置";
            return new IpLocationResult(location, payload.Country, payload.RegionName, payload.City);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to resolve IP location for {Ip}", ipAddress);
            return new IpLocationResult("位置解析失败", null, null, null);
        }
    }

    private sealed class IpApiResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("country")]
        public string? Country { get; set; }

        [JsonPropertyName("regionName")]
        public string? RegionName { get; set; }

        [JsonPropertyName("city")]
        public string? City { get; set; }
    }
}
