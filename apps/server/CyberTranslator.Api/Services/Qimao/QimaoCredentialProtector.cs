using System.Security.Cryptography;
using System.Text;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Qimao;

public interface IQimaoCredentialProtector
{
    string Encrypt(string plainText);
    string Decrypt(string cipherText);
}

public sealed class QimaoCredentialProtector : IQimaoCredentialProtector
{
    private readonly byte[] _key;

    public QimaoCredentialProtector(IOptions<QimaoOptions> qimaoOptions, IOptions<JwtOptions> jwtOptions)
    {
        var source = qimaoOptions.Value.EncryptionKey;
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
