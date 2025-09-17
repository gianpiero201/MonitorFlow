using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MonitorFlow.Configuration;
using MonitorFlow.Api.Data;
using MonitorFlow.Api.DTOs.Auth;
using BC = BCrypt.Net.BCrypt;
using MonitorFlow.Api.Domain.Entities;
using MonitorFlow.Api.DTOs.Common;
using MonitorFlow.Api.Services.Interfaces;

namespace MonitorFlow.Api.Services
{
    public interface IAuthService
    {
        Task<ApiResponse<AuthResponse>> LoginAsync(LoginRequest request, string ipAddress);
        Task<ApiResponse<AuthResponse>> RegisterAsync(RegisterRequest request, string ipAddress);
        Task<ApiResponse<AuthResponse>> RefreshTokenAsync(string refreshToken, string ipAddress);
        Task<ApiResponse<bool>> RevokeTokenAsync(string token, string ipAddress);
        Task<ApiResponse<UserDto>> GetCurrentUserAsync(Guid userId);
        Task<ApiResponse<UserDto>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request);
        Task<ApiResponse<bool>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request);
        Task<ApiResponse<bool>> ForgotPasswordAsync(ForgotPasswordRequest request);
        Task<ApiResponse<bool>> ResetPasswordAsync(ResetPasswordRequest request);
        Task<ApiResponse<bool>> VerifyEmailAsync(string email, string token);
        Task<ApiResponse<bool>> ResendEmailVerificationAsync(string email);
        Task<ApiResponse<bool>> LogoutAsync(Guid userId, string refreshToken);
        Task<ApiResponse<bool>> LogoutAllDevicesAsync(Guid userId);
    }

    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _context;
        private readonly JwtSettings _jwtSettings;
        private readonly AuthSettings _authSettings;
        private readonly SecuritySettings _securitySettings;
        private readonly ILogger<AuthService> _logger;
        private readonly IEmailService _emailService;

        public AuthService(
            ApplicationDbContext context,
            IOptions<JwtSettings> jwtSettings,
            IOptions<AuthSettings> authSettings,
            IOptions<SecuritySettings> securitySettings,
            ILogger<AuthService> logger,
            IEmailService emailService)
        {
            _context = context;
            _jwtSettings = jwtSettings.Value;
            _authSettings = authSettings.Value;
            _securitySettings = securitySettings.Value;
            _logger = logger;
            _emailService = emailService;
        }

        public async Task<ApiResponse<AuthResponse>> LoginAsync(LoginRequest request, string ipAddress)
        {
            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == request.Email && u.IsActive);

                if (user == null)
                {
                    _logger.LogWarning("Login attempt with non-existent email: {Email}", request.Email);
                    return ApiResponse<AuthResponse>.ErrorResult("Invalid email or password");
                }

                if (!BC.Verify(request.Password, user.PasswordHash))
                {
                    _logger.LogWarning("Failed login attempt for user: {UserId}", user.Id);
                    return ApiResponse<AuthResponse>.ErrorResult("Invalid email or password");
                }

                if (_authSettings.RequireEmailVerification && !user.IsEmailVerified)
                {
                    return ApiResponse<AuthResponse>.ErrorResult("Please verify your email address before logging in");
                }

                // Update last login time
                user.LastLoginAt = DateTime.UtcNow;
                user.UpdatedAt = DateTime.UtcNow;

                // Generate tokens
                var accessToken = GenerateAccessToken(user);
                var refreshToken = await GenerateRefreshTokenAsync(user.Id, ipAddress);

                await _context.SaveChangesAsync();

                var response = new AuthResponse
                {
                    Token = accessToken,
                    RefreshToken = refreshToken.Token,
                    User = MapToUserDto(user),
                    ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes)
                };

                _logger.LogInformation("User {UserId} logged in SuccessResultfully", user.Id);
                return ApiResponse<AuthResponse>.SuccessResult(response, "Login SuccessResultful");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during login for email: {Email}", request.Email);
                return ApiResponse<AuthResponse>.ErrorResult("An ErrorResult occurred during login");
            }
        }

        public async Task<ApiResponse<AuthResponse>> RegisterAsync(RegisterRequest request, string ipAddress)
        {
            try
            {
                if (!_authSettings.AllowSelfRegistration)
                {
                    return ApiResponse<AuthResponse>.ErrorResult("Self-registration is not allowed");
                }

                var existingUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == request.Email);

                if (existingUser != null)
                {
                    return ApiResponse<AuthResponse>.ErrorResult("Email is already registered");
                }

                var user = new User
                {
                    Email = request.Email,
                    DisplayName = request.DisplayName,
                    PasswordHash = BC.HashPassword(request.Password),
                    AvatarUrl = _authSettings.DefaultAvatarUrl,
                    IsEmailVerified = !_authSettings.RequireEmailVerification
                };

                _context.Users.Add(user);

                // Generate email verification token if required
                if (_authSettings.RequireEmailVerification)
                {
                    user.EmailVerificationToken = GenerateSecureToken();
                    user.EmailVerificationTokenExpires = DateTime.UtcNow
                        .AddHours(_jwtSettings.EmailVerificationTokenExpirationHours);
                }

                await _context.SaveChangesAsync();

                // Send verification email if required
                if (_authSettings.RequireEmailVerification)
                {
                    await _emailService.SendEmailVerificationAsync(user.Email, user.EmailVerificationToken!);
                }

                // Generate tokens (only if email verification is not required)
                var response = new AuthResponse
                {
                    User = MapToUserDto(user)
                };

                if (!_authSettings.RequireEmailVerification)
                {
                    var accessToken = GenerateAccessToken(user);
                    var refreshToken = await GenerateRefreshTokenAsync(user.Id, ipAddress);

                    response.Token = accessToken;
                    response.RefreshToken = refreshToken.Token;
                    response.ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes);

                    await _context.SaveChangesAsync();
                }

                _logger.LogInformation("User {UserId} registered SuccessResultfully", user.Id);

                var message = _authSettings.RequireEmailVerification
                    ? "Registration SuccessResultful. Please check your email for verification instructions."
                    : "Registration SuccessResultful";

                return ApiResponse<AuthResponse>.SuccessResult(response, message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during registration for email: {Email}", request.Email);
                return ApiResponse<AuthResponse>.ErrorResult("An ErrorResult occurred during registration");
            }
        }

        public async Task<ApiResponse<AuthResponse>> RefreshTokenAsync(string refreshToken, string ipAddress)
        {
            try
            {
                var now = DateTime.UtcNow;

                // ✅ CORRIGIDO: Usar consulta que pode ser traduzida para SQL
                var token = await _context.RefreshTokens
                    .Include(rt => rt.User)
                    .FirstOrDefaultAsync(rt =>
                        rt.Token == refreshToken &&
                        !rt.IsRevoked &&
                        rt.ExpiresAt > now); // Usar comparação direta com datetime

                if (token == null)
                {
                    return ApiResponse<AuthResponse>.ErrorResult("Invalid refresh token");
                }

                var user = token.User;
                if (!user.IsActive)
                {
                    return ApiResponse<AuthResponse>.ErrorResult("User account is inactive");
                }

                // Revoke old token
                token.IsRevoked = true;
                token.RevokedAt = DateTime.UtcNow;
                token.RevokedByIp = ipAddress;

                // Generate new tokens
                var accessToken = GenerateAccessToken(user);
                var newRefreshToken = await GenerateRefreshTokenAsync(user.Id, ipAddress);

                // Update last login time
                user.LastLoginAt = DateTime.UtcNow;
                user.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                var response = new AuthResponse
                {
                    Token = accessToken,
                    RefreshToken = newRefreshToken.Token,
                    User = MapToUserDto(user),
                    ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes)
                };

                _logger.LogInformation("Refresh token renewed for user: {UserId}", user.Id);
                return ApiResponse<AuthResponse>.SuccessResult(response, "Token refreshed SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during token refresh");
                return ApiResponse<AuthResponse>.ErrorResult("An ErrorResult occurred during token refresh");
            }
        }

        public async Task<ApiResponse<bool>> RevokeTokenAsync(string token, string ipAddress)
        {
            try
            {
                var refreshToken = await _context.RefreshTokens
                    .FirstOrDefaultAsync(rt => rt.Token == token && !rt.IsRevoked);

                if (refreshToken == null)
                {
                    return ApiResponse<bool>.ErrorResult("Token not found or already revoked");
                }

                refreshToken.IsRevoked = true;
                refreshToken.RevokedAt = DateTime.UtcNow;
                refreshToken.RevokedByIp = ipAddress;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Refresh token revoked for user: {UserId}", refreshToken.UserId);
                return ApiResponse<bool>.SuccessResult(true, "Token revoked SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during token revocation");
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred during token revocation");
            }
        }

        public async Task<ApiResponse<UserDto>> GetCurrentUserAsync(Guid userId)
        {
            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);

                if (user == null)
                {
                    return ApiResponse<UserDto>.ErrorResult("User not found");
                }

                return ApiResponse<UserDto>.SuccessResult(MapToUserDto(user));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult getting current user: {UserId}", userId);
                return ApiResponse<UserDto>.ErrorResult("An ErrorResult occurred while retrieving user information");
            }
        }

        public async Task<ApiResponse<UserDto>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request)
        {
            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);

                if (user == null)
                {
                    return ApiResponse<UserDto>.ErrorResult("User not found");
                }

                if (!string.IsNullOrWhiteSpace(request.DisplayName))
                {
                    user.DisplayName = request.DisplayName.Trim();
                }

                if (!string.IsNullOrWhiteSpace(request.AvatarUrl))
                {
                    user.AvatarUrl = request.AvatarUrl.Trim();
                }

                user.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                _logger.LogInformation("Profile updated for user: {UserId}", userId);
                return ApiResponse<UserDto>.SuccessResult(MapToUserDto(user), "Profile updated SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult updating profile for user: {UserId}", userId);
                return ApiResponse<UserDto>.ErrorResult("An ErrorResult occurred while updating profile");
            }
        }

        public async Task<ApiResponse<bool>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
        {
            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);

                if (user == null)
                {
                    return ApiResponse<bool>.ErrorResult("User not found");
                }

                if (!BC.Verify(request.CurrentPassword, user.PasswordHash))
                {
                    return ApiResponse<bool>.ErrorResult("Current password is incorrect");
                }

                user.PasswordHash = BC.HashPassword(request.NewPassword);
                user.UpdatedAt = DateTime.UtcNow;

                var refreshTokens = await _context.RefreshTokens
                    .Where(rt => rt.UserId == userId && !rt.IsRevoked)
                    .ToListAsync();

                foreach (var token in refreshTokens)
                {
                    token.IsRevoked = true;
                    token.RevokedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation("Password changed for user: {UserId}", userId);
                return ApiResponse<bool>.SuccessResult(true, "Password changed SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult changing password for user: {UserId}", userId);
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred while changing password");
            }
        }

        public async Task<ApiResponse<bool>> ForgotPasswordAsync(ForgotPasswordRequest request)
        {
            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == request.Email && u.IsActive);

                if (user == null)
                {
                    // Don't reveal that user doesn't exist
                    return ApiResponse<bool>.SuccessResult(true, "If the email exists, you will receive password reset instructions");
                }

                user.PasswordResetToken = GenerateSecureToken();
                user.PasswordResetTokenExpires = DateTime.UtcNow
                    .AddMinutes(_jwtSettings.PasswordResetTokenExpirationMinutes);
                user.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                await _emailService.SendPasswordResetAsync(user.Email, user.PasswordResetToken);

                _logger.LogInformation("Password reset requested for user: {UserId}", user.Id);
                return ApiResponse<bool>.SuccessResult(true, "If the email exists, you will receive password reset instructions");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during password reset request for email: {Email}", request.Email);
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred while processing password reset request");
            }
        }

        public async Task<ApiResponse<bool>> ResetPasswordAsync(ResetPasswordRequest request)
        {
            try
            {
                var now = DateTime.UtcNow;

                var user = await _context.Users
                    .FirstOrDefaultAsync(u =>
                        u.Email == request.Email &&
                        u.IsActive &&
                        u.PasswordResetToken == request.Token &&
                        u.PasswordResetTokenExpires > now);

                if (user == null)
                {
                    return ApiResponse<bool>.ErrorResult("Invalid or expired reset token");
                }

                user.PasswordHash = BC.HashPassword(request.NewPassword);
                user.PasswordResetToken = null;
                user.PasswordResetTokenExpires = null;
                user.UpdatedAt = DateTime.UtcNow;

                var refreshTokens = await _context.RefreshTokens
                    .Where(rt => rt.UserId == user.Id && !rt.IsRevoked)
                    .ToListAsync();

                foreach (var token in refreshTokens)
                {
                    token.IsRevoked = true;
                    token.RevokedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation("Password reset completed for user: {UserId}", user.Id);
                return ApiResponse<bool>.SuccessResult(true, "Password reset SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during password reset for email: {Email}", request.Email);
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred while resetting password");
            }
        }

        public async Task<ApiResponse<bool>> VerifyEmailAsync(string email, string token)
        {
            try
            {
                var now = DateTime.UtcNow;

                // ✅ CORRIGIDO: Usar consulta que pode ser traduzida para SQL
                var user = await _context.Users
                    .FirstOrDefaultAsync(u =>
                        u.Email == email &&
                        u.IsActive &&
                        u.EmailVerificationToken == token &&
                        u.EmailVerificationTokenExpires > now);

                if (user == null)
                {
                    return ApiResponse<bool>.ErrorResult("Invalid or expired verification token");
                }

                user.IsEmailVerified = true;
                user.EmailVerificationToken = null;
                user.EmailVerificationTokenExpires = null;
                user.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Email verified for user: {UserId}", user.Id);
                return ApiResponse<bool>.SuccessResult(true, "Email verified SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during email verification for email: {Email}", email);
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred while verifying email");
            }
        }

        public async Task<ApiResponse<bool>> ResendEmailVerificationAsync(string email)
        {
            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == email && u.IsActive);

                if (user == null)
                {
                    return ApiResponse<bool>.SuccessResult(true, "If the email exists, you will receive verification instructions");
                }

                if (user.IsEmailVerified)
                {
                    return ApiResponse<bool>.ErrorResult("Email is already verified");
                }

                user.EmailVerificationToken = GenerateSecureToken();
                user.EmailVerificationTokenExpires = DateTime.UtcNow
                    .AddHours(_jwtSettings.EmailVerificationTokenExpirationHours);
                user.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                await _emailService.SendEmailVerificationAsync(user.Email, user.EmailVerificationToken);

                _logger.LogInformation("Email verification resent for user: {UserId}", user.Id);
                return ApiResponse<bool>.SuccessResult(true, "Verification email sent");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult resending email verification for email: {Email}", email);
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred while sending verification email");
            }
        }

        public async Task<ApiResponse<bool>> LogoutAsync(Guid userId, string refreshToken)
        {
            try
            {
                var token = await _context.RefreshTokens
                    .FirstOrDefaultAsync(rt => rt.Token == refreshToken && rt.UserId == userId && !rt.IsRevoked);

                if (token != null)
                {
                    token.IsRevoked = true;
                    token.RevokedAt = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                }

                _logger.LogInformation("User {UserId} logged out", userId);
                return ApiResponse<bool>.SuccessResult(true, "Logged out SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during logout for user: {UserId}", userId);
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred during logout");
            }
        }

        public async Task<ApiResponse<bool>> LogoutAllDevicesAsync(Guid userId)
        {
            try
            {
                var refreshTokens = await _context.RefreshTokens
                    .Where(rt => rt.UserId == userId && !rt.IsRevoked)
                    .ToListAsync();

                foreach (var token in refreshTokens)
                {
                    token.IsRevoked = true;
                    token.RevokedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation("All devices logged out for user: {UserId}", userId);
                return ApiResponse<bool>.SuccessResult(true, "Logged out from all devices SuccessResultfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ErrorResult during logout all devices for user: {UserId}", userId);
                return ApiResponse<bool>.ErrorResult("An ErrorResult occurred while logging out from all devices");
            }
        }

        #region Private Methods

        private string GenerateAccessToken(User user)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
                new Claim("displayName", user.DisplayName ?? ""),
                new Claim("emailVerified", user.IsEmailVerified.ToString().ToLower())
            };

            var token = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes),
                signingCredentials: credentials
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private async Task<RefreshToken> GenerateRefreshTokenAsync(Guid userId, string ipAddress)
        {
            // ✅ CORRIGIDO: Limpeza de tokens expirados usando consulta traduzível
            await CleanupExpiredTokensAsync(userId);

            var refreshToken = new RefreshToken
            {
                UserId = userId,
                Token = GenerateSecureToken(),
                ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays),
                CreatedByIp = ipAddress
            };

            _context.RefreshTokens.Add(refreshToken);
            return refreshToken;
        }

        private async Task CleanupExpiredTokensAsync(Guid userId)
        {
            var now = DateTime.UtcNow;

            // ✅ CORRIGIDO: Remover tokens expirados ou revogados usando consulta traduzível
            var expiredTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && (rt.ExpiresAt <= now || rt.IsRevoked))
                .ToListAsync();

            _context.RefreshTokens.RemoveRange(expiredTokens);

            // ✅ CORRIGIDO: Limitar número de tokens ativos por usuário
            var activeTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsRevoked && rt.ExpiresAt > now)
                .OrderByDescending(rt => rt.CreatedAt)
                .Skip(_securitySettings.MaxRefreshTokensPerUser)
                .ToListAsync();

            foreach (var token in activeTokens)
            {
                token.IsRevoked = true;
                token.RevokedAt = DateTime.UtcNow;
            }
        }

        private static string GenerateSecureToken()
        {
            using var rng = RandomNumberGenerator.Create();
            var bytes = new byte[32];
            rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }

        private static UserDto MapToUserDto(User user)
        {
            return new UserDto
            {
                Id = user.Id,
                Email = user.Email,
                DisplayName = user.DisplayName,
                AvatarUrl = user.AvatarUrl,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt
            };
        }

        #endregion
    }
}