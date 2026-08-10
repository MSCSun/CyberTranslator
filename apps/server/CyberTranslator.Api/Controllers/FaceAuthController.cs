using System.Security.Claims;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Business.Auth.Abstractions;
using CyberTranslator.Business.Auth.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Route("api/auth/face")]
public sealed class FaceAuthController : ControllerBase
{
    private readonly IFaceAuthService _faceAuth;
    private readonly IJwtTokenService _jwtTokenService;

    public FaceAuthController(IFaceAuthService faceAuth, IJwtTokenService jwtTokenService)
    {
        _faceAuth = faceAuth;
        _jwtTokenService = jwtTokenService;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] FaceImageRequest request, CancellationToken ct)
    {
        try
        {
            var imageBytes = DecodeImage(request.ImageBase64);
            var user = await _faceAuth.AuthenticateAsync(imageBytes, ct);
            return Ok(await _jwtTokenService.CreateTokenAsync(user, BuildClientContext(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [Authorize]
    [HttpGet("status")]
    public async Task<ActionResult<FaceStatusDto>> Status(CancellationToken ct)
    {
        return Ok(await _faceAuth.GetStatusAsync(GetUserId(), ct));
    }

    [Authorize]
    [HttpPost("bind")]
    public async Task<ActionResult<FaceBindResult>> Bind([FromBody] FaceImageRequest request, CancellationToken ct)
    {
        try
        {
            var imageBytes = DecodeImage(request.ImageBase64);
            return Ok(await _faceAuth.BindAsync(GetUserId(), imageBytes, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize]
    [HttpDelete("bind")]
    public async Task<IActionResult> Unbind(CancellationToken ct)
    {
        try
        {
            await _faceAuth.UnbindAsync(GetUserId(), ct);
            return Ok(new { message = "已解除人脸绑定" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private static byte[] DecodeImage(string? imageBase64)
    {
        if (string.IsNullOrWhiteSpace(imageBase64))
        {
            throw new InvalidOperationException("缺少人脸图片。");
        }

        var raw = imageBase64.Trim();
        var comma = raw.IndexOf(',');
        if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0)
        {
            raw = raw[(comma + 1)..];
        }

        try
        {
            return Convert.FromBase64String(raw);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("图片 Base64 格式无效。");
        }
    }

    private ClientLoginContext BuildClientContext()
        => new(ClientInfoHelper.GetClientIp(HttpContext), Request.Headers.UserAgent.ToString());

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(value, out var userId))
        {
            throw new InvalidOperationException("无效的登录用户。");
        }

        return userId;
    }
}
