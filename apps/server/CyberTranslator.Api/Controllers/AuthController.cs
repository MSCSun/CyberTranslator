using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _authService.RegisterAsync(request, BuildClientContext(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _authService.LoginAsync(request, BuildClientContext(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [HttpGet("guest-access")]
    public async Task<ActionResult<GuestAccessDto>> GetGuestAccess(
        [FromServices] IGuestAccessService guestAccess,
        CancellationToken ct)
    {
        return Ok(await guestAccess.GetAsync(ct));
    }

    [HttpPost("guest-login")]
    public async Task<ActionResult<AuthResponse>> GuestLogin(CancellationToken ct)
    {
        try
        {
            return Ok(await _authService.GuestLoginAsync(BuildClientContext(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
    }

    [HttpPost("verify-email")]
    public IActionResult VerifyEmail()
    {
        return Ok(new { verified = true, mode = "dev-placeholder" });
    }

    [HttpPost("refresh-token")]
    public async Task<ActionResult<AuthResponse>> RefreshToken(RefreshTokenRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _authService.RefreshTokenAsync(request.RefreshToken, ct));
        }
        catch (InvalidOperationException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest? request, CancellationToken ct)
    {
        await _authService.LogoutAsync(request?.RefreshToken, ct);
        return Ok(new { message = "已退出登录" });
    }

    [HttpPost("forgot-password")]
    public async Task<ActionResult<ForgotPasswordResponse>> ForgotPassword(
        ForgotPasswordRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _authService.ForgotPasswordAsync(request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        try
        {
            await _authService.ResetPasswordAsync(request, ct);
            return Ok(new { message = "密码已重置，请使用新密码登录" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private ClientLoginContext BuildClientContext()
        => new(ClientInfoHelper.GetClientIp(HttpContext), Request.Headers.UserAgent.ToString());
}
