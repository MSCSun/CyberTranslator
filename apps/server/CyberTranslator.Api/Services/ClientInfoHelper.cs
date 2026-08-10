using System.Net;
using System.Net.Sockets;

namespace CyberTranslator.Api.Services;

public static class ClientInfoHelper
{
    public static string? GetClientIp(HttpContext context)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var first = forwarded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(first))
            {
                return NormalizeIp(first);
            }
        }

        var realIp = context.Request.Headers["X-Real-IP"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(realIp))
        {
            return NormalizeIp(realIp);
        }

        return NormalizeIp(context.Connection.RemoteIpAddress?.ToString());
    }

    public static string ParseClientSource(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return "未知客户端";
        }

        var ua = userAgent;
        if (ua.Contains("Electron", StringComparison.OrdinalIgnoreCase))
        {
            return "桌面客户端";
        }

        if (ua.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("Android", StringComparison.OrdinalIgnoreCase)
            || ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase))
        {
            if (ua.Contains("MicroMessenger", StringComparison.OrdinalIgnoreCase))
            {
                return "微信内置浏览器";
            }

            return "移动端浏览器";
        }

        if (ua.Contains("Edg/", StringComparison.OrdinalIgnoreCase))
        {
            return "Microsoft Edge";
        }

        if (ua.Contains("Chrome/", StringComparison.OrdinalIgnoreCase))
        {
            return "Google Chrome";
        }

        if (ua.Contains("Firefox/", StringComparison.OrdinalIgnoreCase))
        {
            return "Mozilla Firefox";
        }

        if (ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase))
        {
            return "Safari";
        }

        return "Web 浏览器";
    }

    public static bool IsPrivateOrLocalIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
        {
            return true;
        }

        if (ip == "::1" || ip.StartsWith("127.", StringComparison.Ordinal))
        {
            return true;
        }

        if (!IPAddress.TryParse(ip, out var address))
        {
            return true;
        }

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return bytes[0] == 10
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168);
        }

        return false;
    }

    private static string? NormalizeIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
        {
            return null;
        }

        if (ip.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase))
        {
            ip = ip["::ffff:".Length..];
        }

        return ip.Trim();
    }
}
