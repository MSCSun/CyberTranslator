using System.Net;
using System.Security.Cryptography;
using System.Text;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Fanqie;

public interface IFanqieCredentialProtector
{
    string Encrypt(string plainText);
    string Decrypt(string cipherText);
}

public sealed class FanqieCredentialProtector : IFanqieCredentialProtector
{
    private readonly byte[] _key;

    public FanqieCredentialProtector(IOptions<FanqieOptions> fanqieOptions, IOptions<JwtOptions> jwtOptions)
    {
        var source = fanqieOptions.Value.EncryptionKey;
        if (string.IsNullOrWhiteSpace(source))
            source = jwtOptions.Value.SigningKey;
        _key = SHA256.HashData(Encoding.UTF8.GetBytes(source));
    }

    public string Encrypt(string plainText)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_key, tagSizeInBytes: 16);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);
        return Convert.ToBase64String(nonce.Concat(tag).Concat(cipherBytes).ToArray());
    }

    public string Decrypt(string cipherText)
    {
        var payload = Convert.FromBase64String(cipherText);
        var nonce = payload[..12];
        var tag = payload[12..28];
        var cipherBytes = payload[28..];
        var plainBytes = new byte[cipherBytes.Length];
        using var aes = new AesGcm(_key, tagSizeInBytes: 16);
        aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
        return Encoding.UTF8.GetString(plainBytes);
    }
}

public static class FanqieContentFormatter
{
    public static string ToChapterHtml(string text)
    {
        var trimmed = text.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^\s*<p[\s>]", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            return trimmed;

        var paragraphs = trimmed
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line is not "---" && !line.StartsWith('#') && !line.StartsWith('>'))
            .Select(line => line.Replace("**", string.Empty))
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => $"<p>{WebUtility.HtmlEncode(line)}</p>");

        return string.Join(string.Empty, paragraphs);
    }

    public static string BuildChapterTitle(int chapterNumber, string? title)
        => string.IsNullOrWhiteSpace(title) ? $"第{chapterNumber}章" : $"第{chapterNumber}章 {title.Trim()}";

    public static int CountWords(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return text.Count(ch => !char.IsWhiteSpace(ch));
    }
}
