using CyberTranslator.Business.Auth.Models;
using CyberTranslator.Core.Models;

namespace CyberTranslator.Business.Auth.Abstractions;

public interface IFaceAuthService
{
    Task<FaceStatusDto> GetStatusAsync(Guid userId, CancellationToken ct = default);
    Task<FaceBindResult> BindAsync(Guid userId, byte[] imageBytes, CancellationToken ct = default);
    Task UnbindAsync(Guid userId, CancellationToken ct = default);
    Task<UserAccount> AuthenticateAsync(byte[] imageBytes, CancellationToken ct = default);
}
