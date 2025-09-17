using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MonitorFlow.Api.Data;
using MonitorFlow.Api.Domain.Entities;
using MonitorFlow.Api.DTOs.Auth;
using MonitorFlow.Api.DTOs.Common;
using MonitorFlow.Api.Services.Interfaces;
using System.Security.Claims;
using MonitorFlow.Api.DTOs.Logs;
using MonitorFlow.Api.DTOs.Endpoints;
using MonitorFlow.Api.DTOs.Settings;
using MonitorFlow.Api.Services;

namespace MonitorFlow.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(IAuthService authService, ILogger<AuthController> logger)
        {
            _authService = authService;
            _logger = logger;
        }

        /// <summary>
        /// User login
        /// </summary>
        [HttpPost("login")]
        public async Task<ActionResult<ApiResponse<AuthResponse>>> Login([FromBody] LoginRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<AuthResponse>.ErrorResult("Invalid input data"));
            }

            var ipAddress = GetIpAddress();
            var result = await _authService.LoginAsync(request, ipAddress);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            // Set refresh token in HTTP-only cookie
            SetRefreshTokenCookie(result.Data.RefreshToken);

            return Ok(result);
        }

        /// <summary>
        /// User registration
        /// </summary>
        [HttpPost("register")]
        public async Task<ActionResult<ApiResponse<AuthResponse>>> Register([FromBody] RegisterRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<AuthResponse>.ErrorResult("Invalid input data"));
            }

            var ipAddress = GetIpAddress();
            var result = await _authService.RegisterAsync(request, ipAddress);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            // Set refresh token in HTTP-only cookie if available
            if (!string.IsNullOrEmpty(result.Data.RefreshToken))
            {
                SetRefreshTokenCookie(result.Data.RefreshToken);
            }

            return Ok(result);
        }

        /// <summary>
        /// Refresh access token
        /// </summary>
        [HttpPost("refresh")]
        public async Task<ActionResult<ApiResponse<AuthResponse>>> RefreshToken()
        {
            var refreshToken = Request.Cookies["refreshToken"];

            if (string.IsNullOrEmpty(refreshToken))
            {
                return BadRequest(ApiResponse<AuthResponse>.ErrorResult("Refresh token is required"));
            }

            var ipAddress = GetIpAddress();
            var result = await _authService.RefreshTokenAsync(refreshToken, ipAddress);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            // Set new refresh token in HTTP-only cookie
            SetRefreshTokenCookie(result.Data.RefreshToken);

            return Ok(result);
        }

        /// <summary>
        /// Alternative refresh token endpoint accepting token in body
        /// </summary>
        [HttpPost("refresh-token")]
        public async Task<ActionResult<ApiResponse<AuthResponse>>> RefreshTokenFromBody([FromBody] RefreshTokenRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<AuthResponse>.ErrorResult("Invalid input data"));
            }

            var ipAddress = GetIpAddress();
            var result = await _authService.RefreshTokenAsync(request.RefreshToken, ipAddress);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Revoke refresh token
        /// </summary>
        [HttpPost("revoke-token")]
        public async Task<ActionResult<ApiResponse<bool>>> RevokeToken([FromBody] RefreshTokenRequest request)
        {
            var token = request?.RefreshToken ?? Request.Cookies["refreshToken"];

            if (string.IsNullOrEmpty(token))
            {
                return BadRequest(ApiResponse<bool>.ErrorResult("Token is required"));
            }

            var ipAddress = GetIpAddress();
            var result = await _authService.RevokeTokenAsync(token, ipAddress);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Get current user information
        /// </summary>
        [Authorize]
        [HttpGet("me")]
        public async Task<ActionResult<ApiResponse<UserDto>>> GetCurrentUser()
        {
            var userId = GetCurrentUserId();
            var result = await _authService.GetCurrentUserAsync(userId);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Update user profile
        /// </summary>
        [Authorize]
        [HttpPut("profile")]
        public async Task<ActionResult<ApiResponse<UserDto>>> UpdateProfile([FromBody] UpdateProfileRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<UserDto>.ErrorResult("Invalid input data"));
            }

            var userId = GetCurrentUserId();
            var result = await _authService.UpdateProfileAsync(userId, request);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Change password
        /// </summary>
        [Authorize]
        [HttpPost("change-password")]
        public async Task<ActionResult<ApiResponse<bool>>> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<bool>.ErrorResult("Invalid input data"));
            }

            var userId = GetCurrentUserId();
            var result = await _authService.ChangePasswordAsync(userId, request);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            // Clear refresh token cookie to force re-login
            Response.Cookies.Delete("refreshToken");

            return Ok(result);
        }

        /// <summary>
        /// Forgot password - send reset email
        /// </summary>
        [HttpPost("forgot-password")]
        public async Task<ActionResult<ApiResponse<bool>>> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<bool>.ErrorResult("Invalid input data"));
            }

            var result = await _authService.ForgotPasswordAsync(request);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Reset password with token
        /// </summary>
        [HttpPost("reset-password")]
        public async Task<ActionResult<ApiResponse<bool>>> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<bool>.ErrorResult("Invalid input data"));
            }

            var result = await _authService.ResetPasswordAsync(request);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Verify email address
        /// </summary>
        [HttpPost("verify-email")]
        public async Task<ActionResult<ApiResponse<bool>>> VerifyEmail([FromQuery] string email, [FromQuery] string token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                return BadRequest(ApiResponse<bool>.ErrorResult("Email and token are required"));
            }

            var result = await _authService.VerifyEmailAsync(email, token);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Resend email verification
        /// </summary>
        [HttpPost("resend-verification")]
        public async Task<ActionResult<ApiResponse<bool>>> ResendEmailVerification([FromBody] ForgotPasswordRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<bool>.ErrorResult("Invalid input data"));
            }

            var result = await _authService.ResendEmailVerificationAsync(request.Email);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Logout current session
        /// </summary>
        [Authorize]
        [HttpPost("logout")]
        public async Task<ActionResult<ApiResponse<bool>>> Logout()
        {
            var userId = GetCurrentUserId();
            var refreshToken = Request.Cookies["refreshToken"] ?? "";

            var result = await _authService.LogoutAsync(userId, refreshToken);

            // Clear refresh token cookie
            Response.Cookies.Delete("refreshToken");

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Logout from all devices
        /// </summary>
        [Authorize]
        [HttpPost("logout-all")]
        public async Task<ActionResult<ApiResponse<bool>>> LogoutAllDevices()
        {
            var userId = GetCurrentUserId();
            var result = await _authService.LogoutAllDevicesAsync(userId);

            // Clear refresh token cookie
            Response.Cookies.Delete("refreshToken");

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }

        #region Helper Methods

        private Guid GetCurrentUserId()
        {
            return Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                   User.FindFirst("sub")?.Value ??
                   throw new UnauthorizedAccessException("User ID not found in token"));
        }

        private string GetIpAddress()
        {
            // Check for forwarded IP first (in case of proxy/load balancer)
            var forwardedFor = Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                return forwardedFor.Split(',').FirstOrDefault()?.Trim() ?? "Unknown";
            }

            var realIp = Request.Headers["X-Real-IP"].FirstOrDefault();
            if (!string.IsNullOrEmpty(realIp))
            {
                return realIp;
            }

            return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
        }

        private void SetRefreshTokenCookie(string token)
        {
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true, // Set to true in production with HTTPS
                SameSite = SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddDays(7) // Match refresh token expiration
            };

            Response.Cookies.Append("refreshToken", token, cookieOptions);
        }

        private List<string> GetModelStateErrors()
        {
            return ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .ToList();
        }

        #endregion
    }
}

namespace MonitorFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class LogsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public LogsController(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Obtém logs com paginação e filtros
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ApiResponse<PaginatedResponse<LogEntryDto>>>> GetLogs([FromQuery] LogQueryDto query)
        {
            try
            {
                var userId = GetCurrentUserId();

                var logsQuery = _context.Logs
                    .Where(l => l.UserId == userId)
                    .Include(l => l.Endpoint)
                    .AsQueryable();

                // Apply filters
                if (query.Level.HasValue)
                    logsQuery = logsQuery.Where(l => l.Level == query.Level.Value);

                if (!string.IsNullOrEmpty(query.Service))
                    logsQuery = logsQuery.Where(l => l.Service == query.Service);

                if (!string.IsNullOrEmpty(query.Source))
                    logsQuery = logsQuery.Where(l => l.Source == query.Source);

                if (query.EndpointId.HasValue)
                    logsQuery = logsQuery.Where(l => l.EndpointId == query.EndpointId.Value);

                if (query.StartDate.HasValue)
                    logsQuery = logsQuery.Where(l => l.Timestamp >= query.StartDate.Value);

                if (query.EndDate.HasValue)
                    logsQuery = logsQuery.Where(l => l.Timestamp <= query.EndDate.Value);

                if (!string.IsNullOrEmpty(query.Search))
                    logsQuery = logsQuery.Where(l => l.Message!.Contains(query.Search));

                // Get total count
                var totalCount = await logsQuery.CountAsync();

                // Apply pagination
                var logs = await logsQuery
                    .OrderByDescending(l => l.Timestamp)
                    .Skip((query.Page - 1) * query.PageSize)
                    .Take(query.PageSize)
                    .Select(l => new LogEntryDto
                    {
                        Id = l.Id,
                        UserId = l.UserId,
                        EndpointId = l.EndpointId,
                        Timestamp = l.Timestamp,
                        Level = l.Level,
                        Service = l.Service,
                        Message = l.Message,
                        Source = l.Source,
                        Meta = l.Meta,
                        Endpoint = l.Endpoint != null ? new EndpointDto
                        {
                            Id = l.Endpoint.Id,
                            UserId = l.Endpoint.UserId,
                            Url = l.Endpoint.Url,
                            Method = l.Endpoint.Method,
                            IntervalSec = l.Endpoint.IntervalSec,
                            WebhookUrl = l.Endpoint.WebhookUrl,
                            Enabled = l.Endpoint.Enabled,
                            LastStatus = l.Endpoint.LastStatus,
                            LastStatusCode = l.Endpoint.LastStatusCode,
                            LastLatencyMs = l.Endpoint.LastLatencyMs,
                            LastCheckedAt = l.Endpoint.LastCheckedAt,
                            Error = l.Endpoint.Error,
                            CreatedAt = l.Endpoint.CreatedAt,
                            UpdatedAt = l.Endpoint.UpdatedAt
                        } : null
                    })
                    .ToListAsync();

                var totalPages = (int)Math.Ceiling((double)totalCount / query.PageSize);

                var result = new PaginatedResponse<LogEntryDto>
                {
                    Items = logs,
                    Page = query.Page,
                    PageSize = query.PageSize,
                    Total = totalCount,
                    TotalPages = totalPages
                };

                return Ok(ApiResponse<PaginatedResponse<LogEntryDto>>.SuccessResult(result));
            }
            catch (Exception ex)
            {
                return StatusCode(500, ApiResponse<PaginatedResponse<LogEntryDto>>.ErrorResult($"Internal server error: {ex.Message}"));
            }
        }

        /// <summary>
        /// Cria um novo log
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<ApiResponse<LogEntryDto>>> CreateLog([FromBody] CreateLogDto createDto)
        {
            try
            {
                var userId = GetCurrentUserId();

                var log = new LogEntry(
                    userId,
                    createDto.Level,
                    createDto.Message,
                    createDto.Service,
                    createDto.Source,
                    createDto.EndpointId,
                    createDto.Meta
                );

                _context.Logs.Add(log);
                await _context.SaveChangesAsync();

                var logDto = new LogEntryDto
                {
                    Id = log.Id,
                    UserId = log.UserId,
                    EndpointId = log.EndpointId,
                    Timestamp = log.Timestamp,
                    Level = log.Level,
                    Service = log.Service,
                    Message = log.Message,
                    Source = log.Source,
                    Meta = log.Meta
                };

                return CreatedAtAction(nameof(GetLog), new { id = log.Id },
                    ApiResponse<LogEntryDto>.SuccessResult(logDto, "Log created successfully"));
            }
            catch (Exception ex)
            {
                return StatusCode(500, ApiResponse<LogEntryDto>.ErrorResult($"Internal server error: {ex.Message}"));
            }
        }

        /// <summary>
        /// Obtém um log específico por ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<ApiResponse<LogEntryDto>>> GetLog(long id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var log = await _context.Logs
                    .Include(l => l.Endpoint)
                    .FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);

                if (log == null)
                {
                    return NotFound(ApiResponse<LogEntryDto>.ErrorResult("Log not found"));
                }

                var logDto = new LogEntryDto
                {
                    Id = log.Id,
                    UserId = log.UserId,
                    EndpointId = log.EndpointId,
                    Timestamp = log.Timestamp,
                    Level = log.Level,
                    Service = log.Service,
                    Message = log.Message,
                    Source = log.Source,
                    Meta = log.Meta,
                    Endpoint = log.Endpoint != null ? new EndpointDto
                    {
                        Id = log.Endpoint.Id,
                        UserId = log.Endpoint.UserId,
                        Url = log.Endpoint.Url,
                        Method = log.Endpoint.Method,
                        IntervalSec = log.Endpoint.IntervalSec,
                        WebhookUrl = log.Endpoint.WebhookUrl,
                        Enabled = log.Endpoint.Enabled,
                        LastStatus = log.Endpoint.LastStatus,
                        LastStatusCode = log.Endpoint.LastStatusCode,
                        LastLatencyMs = log.Endpoint.LastLatencyMs,
                        LastCheckedAt = log.Endpoint.LastCheckedAt,
                        Error = log.Endpoint.Error,
                        CreatedAt = log.Endpoint.CreatedAt,
                        UpdatedAt = log.Endpoint.UpdatedAt
                    } : null
                };

                return Ok(ApiResponse<LogEntryDto>.SuccessResult(logDto));
            }
            catch (Exception ex)
            {
                return StatusCode(500, ApiResponse<LogEntryDto>.ErrorResult($"Internal server error: {ex.Message}"));
            }
        }

        /// <summary>
        /// Remove um log por ID
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteLog(long id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var log = await _context.Logs.FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);

                if (log == null)
                {
                    return NotFound(ApiResponse<object>.ErrorResult("Log not found"));
                }

                _context.Logs.Remove(log);
                await _context.SaveChangesAsync();

                return Ok(ApiResponse<object>.SuccessResult(null, "Log deleted successfully"));
            }
            catch (Exception ex)
            {
                return StatusCode(500, ApiResponse<object>.ErrorResult($"Internal server error: {ex.Message}"));
            }
        }

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException("User ID not found in token"));
        }
    }
}

namespace MonitorFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class UserSettingsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public UserSettingsController(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Obtém as configurações do usuário
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ApiResponse<PaginatedResponse<UserSettingsDto>>>> GetUserSettings()
        {
            try
            {
                var userId = GetCurrentUserId();

                var userSettings = await _context.UserSettings
                    .FirstOrDefaultAsync(us => us.UserId == userId);

                if (userSettings == null)
                {
                    return NotFound(ApiResponse<UserSettingsDto>.ErrorResult("UserSettings not found"));
                }

                var userSettingsDto = new UserSettingsDto
                {
                    UserId = userId,
                    AutoRefresh = userSettings.AutoRefresh,
                    RefreshInterval = userSettings.RefreshInterval,
                    Theme = userSettings.Theme,
                    Timezone = userSettings.Timezone,
                    LogRetentionDays = userSettings.LogRetentionDays,
                    MaxLogSizeMb = userSettings.MaxLogSizeMb,
                    CreatedAt = userSettings.CreatedAt,
                    UpdatedAt = userSettings.UpdatedAt
                };

                return Ok(ApiResponse<UserSettingsDto>.SuccessResult(userSettingsDto));
            }
            catch (Exception ex)
            {
                return StatusCode(500, ApiResponse<PaginatedResponse<UserSettingsDto>>.ErrorResult($"Internal server error: {ex.Message}"));
            }
        }

        /// <summary>
        /// Cria ou atualiza as configurações do usuário
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<ApiResponse<UserSettingsDto>>> CreateOrUpdateUserSettings([FromBody] UpdateUserSettingsDto createUpdateDto)
        {
            try
            {
                var userId = GetCurrentUserId();

                UserSettings? settings = await _context.UserSettings.FirstOrDefaultAsync(us => us.UserId == userId);

                if (settings == null)
                {
                    settings = new UserSettings(userId);
                    settings.UpdateSettings(createUpdateDto.AutoRefresh, createUpdateDto.RefreshInterval, createUpdateDto.Theme, createUpdateDto.Timezone, createUpdateDto.LogRetentionDays, createUpdateDto.MaxLogSizeMb);
                    _context.UserSettings.Add(settings);
                }
                else
                {
                    settings.UpdateSettings(createUpdateDto.AutoRefresh, createUpdateDto.RefreshInterval, createUpdateDto.Theme, createUpdateDto.Timezone, createUpdateDto.LogRetentionDays, createUpdateDto.MaxLogSizeMb);
                }

                await _context.SaveChangesAsync();

                var userSettings = new UserSettingsDto
                {
                    UserId = settings.UserId,
                    AutoRefresh = settings.AutoRefresh,
                    RefreshInterval = settings.RefreshInterval,
                    Theme = settings.Theme,
                    Timezone = settings.Timezone,
                    LogRetentionDays = settings.LogRetentionDays,
                    MaxLogSizeMb = settings.MaxLogSizeMb,
                    CreatedAt = settings.CreatedAt,
                    UpdatedAt = settings.UpdatedAt
                };

                return CreatedAtAction(nameof(GetUserSettings),
                    ApiResponse<UserSettingsDto>.SuccessResult(userSettings, "User Ssttings updated successfully"));
            }
            catch (Exception ex)
            {
                return StatusCode(500, ApiResponse<UserSettingsDto>.ErrorResult($"Internal server error: {ex.Message}"));
            }
        }

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException("User ID not found in token"));
        }
    }
}