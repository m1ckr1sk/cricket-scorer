namespace WebApi.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using WebApi.Helpers;
using WebApi.Models.Auth;
using WebApi.Repositories;

public interface IAuthService
{
    Task<LoginResponse> Login(LoginRequest model);
}

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly JwtSettings _jwtSettings;
    private readonly FailedLoginLimiter _failedLoginLimiter;

    public AuthService(
        IUserRepository userRepository,
        IOptions<JwtSettings> jwtSettings,
        FailedLoginLimiter failedLoginLimiter)
    {
        _userRepository = userRepository;
        _jwtSettings = jwtSettings.Value;
        _failedLoginLimiter = failedLoginLimiter;
    }

    public async Task<LoginResponse> Login(LoginRequest model)
    {
        if (!_failedLoginLimiter.TryStartAttempt(model.Username))
            throw new TooManyRequestsException("Too many failed sign-in attempts for this account. Please try again later.");

        var user = await _userRepository.GetByUsername(model.Username);

        if (user == null || !BCrypt.Verify(model.Password, user.PasswordHash))
            throw new AppException("invalid username or password");

        _failedLoginLimiter.Reset(model.Username);

        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var tokenDescriptor = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        var token = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);

        return new LoginResponse
        {
            Token = token,
            Username = user.Username,
            Role = user.Role,
            ExpiresAtUtc = expiresAtUtc
        };
    }
}
