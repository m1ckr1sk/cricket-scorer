namespace WebApi.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Auth;
using WebApi.Repositories;

public interface IAuthService
{
    Task<LoginResponse> Login(LoginRequest model);
    Task ChangePassword(string username, ChangePasswordRequest model);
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

    public async Task ChangePassword(string username, ChangePasswordRequest model)
    {
        var user = await CheckPassword(username, model.CurrentPassword, "The current password is not correct.");

        if (Encoding.UTF8.GetByteCount(model.NewPassword) > 72)
            throw new AppException("The new password is too long.");

        await _userRepository.UpdatePassword(user.UserId, BCrypt.HashPassword(model.NewPassword));
    }

    private async Task<UserAccount> CheckPassword(string username, string password, string failureMessage)
    {
        if (!_failedLoginLimiter.TryStartAttempt(username))
            throw new TooManyRequestsException("Too many failed sign-in attempts for this account. Please try again later.");

        var user = await _userRepository.GetByUsername(username);

        if (user == null || !BCrypt.Verify(password, user.PasswordHash))
            throw new AppException(failureMessage);

        _failedLoginLimiter.Reset(username);
        return user;
    }

    public async Task<LoginResponse> Login(LoginRequest model)
    {
        var user = await CheckPassword(model.Username, model.Password, "invalid username or password");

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
