using CyberTranslator.Business.Auth.Abstractions;
using CyberTranslator.Business.Auth.Models;
using CyberTranslator.Business.Auth.Options;
using CyberTranslator.Core.Models;
using CyberTranslator.Infrastructure.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Auth.Services;

public sealed class FaceAuthService : IFaceAuthService
{
    private readonly IFaceFeatureExtractor _extractor;
    private readonly IUserFaceStore _faces;
    private readonly IUserStore _users;
    private readonly FaceAuthOptions _options;
    private readonly ILogger<FaceAuthService> _logger;

    public FaceAuthService(
        IFaceFeatureExtractor extractor,
        IUserFaceStore faces,
        IUserStore users,
        IOptions<FaceAuthOptions> options,
        ILogger<FaceAuthService> logger)
    {
        _extractor = extractor;
        _faces = faces;
        _users = users;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<FaceStatusDto> GetStatusAsync(Guid userId, CancellationToken ct = default)
    {
        var record = await _faces.FindByUserIdAsync(userId, ct);
        if (record is null)
        {
            return new FaceStatusDto(false, null);
        }

        return new FaceStatusDto(true, record.UpdatedAt ?? record.CreatedAt);
    }

    public async Task<FaceBindResult> BindAsync(Guid userId, byte[] imageBytes, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId)
            ?? throw new InvalidOperationException("用户不存在。");

        if (user.IsGuest && !_options.AllowGuestBind)
        {
            throw new InvalidOperationException("游客账号不能绑定人脸，请先注册正式账号。");
        }

        if (user.Status != 1)
        {
            throw new InvalidOperationException("账户已被停用，无法绑定人脸。");
        }

        var extracted = _extractor.Extract(imageBytes);
        await EnsureNotBoundToOthersAsync(userId, extracted.Embedding, ct);
        await _faces.UpsertAsync(userId, extracted.Embedding, ct);

        _logger.LogInformation("User {UserId} bound face template. DetectionScore={Score:F3}", userId, extracted.DetectionScore);
        return new FaceBindResult(true, DateTimeOffset.UtcNow, extracted.DetectionScore);
    }

    public async Task UnbindAsync(Guid userId, CancellationToken ct = default)
    {
        var deleted = await _faces.DeleteByUserIdAsync(userId, ct);
        if (!deleted)
        {
            throw new InvalidOperationException("尚未绑定人脸。");
        }

        _logger.LogInformation("User {UserId} unbound face template.", userId);
    }

    public async Task<UserAccount> AuthenticateAsync(byte[] imageBytes, CancellationToken ct = default)
    {
        var extracted = _extractor.Extract(imageBytes);
        var templates = await _faces.ListAllAsync(ct);
        if (templates.Count == 0)
        {
            throw new InvalidOperationException("系统中尚无人脸登录记录，请先在账号中绑定人脸。");
        }

        var matches = new List<(UserFaceRecord Record, float Score)>();
        foreach (var template in templates)
        {
            if (template.Embedding.Length != extracted.Embedding.Length)
            {
                continue;
            }

            if (!_extractor.IsSamePerson(extracted.Embedding, template.Embedding))
            {
                continue;
            }

            var score = _extractor.Compare(extracted.Embedding, template.Embedding);
            matches.Add((template, score));
        }

        if (matches.Count == 0)
        {
            throw new InvalidOperationException("人脸未匹配到已绑定账号。");
        }

        if (matches.Count > 1)
        {
            _logger.LogWarning("Ambiguous face login: {Count} matches", matches.Count);
            throw new InvalidOperationException("人脸匹配到多个账号，请改用密码登录。");
        }

        var best = matches[0];
        var user = await _users.FindByIdAsync(best.Record.UserId)
            ?? throw new InvalidOperationException("人脸对应的用户不存在。");

        if (user.IsGuest)
        {
            throw new InvalidOperationException("游客账号不能使用人脸登录。");
        }

        if (user.Status != 1)
        {
            throw new InvalidOperationException("账户已被停用，请联系管理员。");
        }

        _logger.LogInformation(
            "Face login matched user {UserId} with score {Score:F4}",
            user.Id,
            best.Score);

        return user;
    }

    private async Task EnsureNotBoundToOthersAsync(Guid userId, float[] embedding, CancellationToken ct)
    {
        var templates = await _faces.ListAllAsync(ct);
        foreach (var template in templates)
        {
            if (template.UserId == userId)
            {
                continue;
            }

            if (template.Embedding.Length != embedding.Length)
            {
                continue;
            }

            if (_extractor.IsSamePerson(embedding, template.Embedding))
            {
                throw new InvalidOperationException("该人脸已绑定其他账号。");
            }
        }
    }
}
