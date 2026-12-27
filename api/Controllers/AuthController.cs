namespace WebApi.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WebApi.Models.Auth;
using WebApi.Services;

[ApiController]
[Route("[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("anonymous-write")]
    public async Task<IActionResult> Login(LoginRequest model)
    {
        // Shows whether the address limits see real clients or a proxy.
        _logger.LogInformation("Sign-in attempt from {ClientAddress}", HttpContext.Connection.RemoteIpAddress);

        var response = await _authService.Login(model);
        return Ok(response);
    }

    [Authorize]
    [HttpPost("password")]
    [EnableRateLimiting("authenticated-write")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest model)
    {
        await _authService.ChangePassword(User.Identity!.Name!, model);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            username = User.Identity?.Name,
            role = User.Claims.FirstOrDefault(claim => claim.Type == ClaimTypes.Role)?.Value
        });
    }
}
