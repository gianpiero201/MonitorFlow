using System.ComponentModel.DataAnnotations;
using MonitorFlow.Api.Domain.Enums;
using MonitorFlow.Api.DTOs.Endpoints;
using LogLevel = MonitorFlow.Api.Domain.Enums.LogLevel;

namespace MonitorFlow.Api.DTOs.Auth
{
    public class LoginRequest
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]+$",
            ErrorMessage = "Password must contain at least one uppercase letter, one lowercase letter, one digit, and one special character")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Display name is required")]
        [MinLength(2, ErrorMessage = "Display name must be at least 2 characters")]
        [MaxLength(50, ErrorMessage = "Display name must not exceed 50 characters")]
        public string DisplayName { get; set; } = string.Empty;
    }

    public class RefreshTokenRequest
    {
        [Required(ErrorMessage = "Refresh token is required")]
        public string RefreshToken { get; set; } = string.Empty;
    }

    public class AuthResponse
    {
        public string Token { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public UserDto User { get; set; } = new();
        public DateTime ExpiresAt { get; set; }
    }

    public class UserDto
    {
        public Guid Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? DisplayName { get; set; }
        public string? AvatarUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class UpdateProfileRequest
    {
        [MinLength(2, ErrorMessage = "Display name must be at least 2 characters")]
        [MaxLength(50, ErrorMessage = "Display name must not exceed 50 characters")]
        public string? DisplayName { get; set; }

        [Url(ErrorMessage = "Invalid URL format")]
        public string? AvatarUrl { get; set; }
    }

    public class ChangePasswordRequest
    {
        [Required(ErrorMessage = "Current password is required")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]",
            ErrorMessage = "Password must contain at least one uppercase letter, one lowercase letter, one digit, and one special character")]
        public string NewPassword { get; set; } = string.Empty;
    }

    public class ForgotPasswordRequest
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public string Email { get; set; } = string.Empty;
    }

    public class ResetPasswordRequest
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Reset token is required")]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]",
            ErrorMessage = "Password must contain at least one uppercase letter, one lowercase letter, one digit, and one special character")]
        public string NewPassword { get; set; } = string.Empty;
    }
}

namespace MonitorFlow.Api.DTOs.Logs
{
    public class CreateLogDto
    {
        [Required]
        public LogLevel Level { get; set; }

        public string? Service { get; set; }

        [Required]
        public string Message { get; set; } = string.Empty;

        public string? Source { get; set; }

        public Guid? EndpointId { get; set; }

        public string Meta { get; set; } = "{}";
    }

    public class LogEntryDto
    {
        public long Id { get; set; }
        public Guid UserId { get; set; }
        public Guid? EndpointId { get; set; }
        public DateTime Timestamp { get; set; }
        public LogLevel Level { get; set; }
        public string? Service { get; set; }
        public string? Message { get; set; }
        public string? Source { get; set; }
        public string Meta { get; set; } = "{}";
        public EndpointDto? Endpoint { get; set; }
    }

    public class LogQueryDto
    {
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
        public LogLevel? Level { get; set; }
        public string? Service { get; set; }
        public string? Source { get; set; }
        public Guid? EndpointId { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Search { get; set; }
    }

    public class PaginatedLogsDto
    {
        public IEnumerable<LogEntryDto> Logs { get; set; } = new List<LogEntryDto>();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public long Total { get; set; }
        public int TotalPages { get; set; }
    }
}

namespace MonitorFlow.Api.DTOs.Endpoints
{
    public class CreateEndpointDto
    {
        [Required]
        [Url]
        public string Url { get; set; } = string.Empty;

        public string Method { get; set; } = "GET";

        [Range(5, int.MaxValue, ErrorMessage = "Interval must be at least 5 seconds")]
        public int IntervalSec { get; set; } = 60;

        [Url]
        public string? WebhookUrl { get; set; }

        public bool Enabled { get; set; } = true;
    }

    public class UpdateEndpointDto
    {
        [Required]
        [Url]
        public string Url { get; set; } = string.Empty;

        public string Method { get; set; } = "GET";

        [Range(5, int.MaxValue, ErrorMessage = "Interval must be at least 5 seconds")]
        public int IntervalSec { get; set; } = 60;

        [Url]
        public string? WebhookUrl { get; set; }

        public bool Enabled { get; set; } = true;
    }

    public class EndpointDto
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Method { get; set; } = "GET";
        public int IntervalSec { get; set; }
        public string? WebhookUrl { get; set; }
        public bool Enabled { get; set; }
        public EndpointStatus LastStatus { get; set; }
        public int? LastStatusCode { get; set; }
        public int? LastLatencyMs { get; set; }
        public DateTime? LastCheckedAt { get; set; }
        public string? Error { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}

namespace MonitorFlow.Api.DTOs.Alerts
{
    public class CreateAlertRuleDto
    {
        [Required]
        [MinLength(1)]
        public string Name { get; set; } = string.Empty;

        public string? Query { get; set; }

        public AlertSeverity Severity { get; set; } = AlertSeverity.warning;

        [Range(0, int.MaxValue)]
        public int ThrottleSeconds { get; set; } = 300;

        public bool Enabled { get; set; } = true;
    }

    public class UpdateAlertRuleDto
    {
        [Required]
        [MinLength(1)]
        public string Name { get; set; } = string.Empty;

        public string? Query { get; set; }

        public AlertSeverity Severity { get; set; } = AlertSeverity.warning;

        [Range(0, int.MaxValue)]
        public int ThrottleSeconds { get; set; } = 300;

        public bool Enabled { get; set; } = true;
    }

    public class AlertRuleDto
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Query { get; set; }
        public AlertSeverity Severity { get; set; }
        public bool Enabled { get; set; }
        public int ThrottleSeconds { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class AlertEventDto
    {
        public Guid Id { get; set; }
        public Guid RuleId { get; set; }
        public Guid? EndpointId { get; set; }
        public DateTime OccurredAt { get; set; }
        public AlertStatus Status { get; set; }
        public string? Message { get; set; }
        public string? Payload { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public AlertRuleDto Rule { get; set; } = null!;
        public EndpointDto? Endpoint { get; set; }
    }
}

namespace MonitorFlow.Api.DTOs.Settings
{
    public class UserSettingsDto
    {
        public Guid UserId { get; set; }
        public bool AutoRefresh { get; set; } = true;

        [Range(5, int.MaxValue, ErrorMessage = "Refresh interval must be at least 5 seconds")]
        public int RefreshInterval { get; set; } = 30;

        public string Theme { get; set; } = "system";
        public string Timezone { get; set; } = "UTC";

        [Range(0, int.MaxValue, ErrorMessage = "Log retention days must be >= 0")]
        public int LogRetentionDays { get; set; } = 30;

        [Range(1, int.MaxValue, ErrorMessage = "Max log size must be >= 1 MB")]
        public int MaxLogSizeMb { get; set; } = 100;

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class UpdateUserSettingsDto
    {
        public bool AutoRefresh { get; set; } = true;

        [Range(5, int.MaxValue, ErrorMessage = "Refresh interval must be at least 5 seconds")]
        public int RefreshInterval { get; set; } = 30;

        public string Theme { get; set; } = "system";
        public string Timezone { get; set; } = "UTC";

        [Range(0, int.MaxValue, ErrorMessage = "Log retention days must be >= 0")]
        public int LogRetentionDays { get; set; } = 30;

        [Range(1, int.MaxValue, ErrorMessage = "Max log size must be >= 1 MB")]
        public int MaxLogSizeMb { get; set; } = 100;
    }
}

namespace MonitorFlow.Api.DTOs.Common
{
    public class ApiResponse<T>
    {
        public bool Success { get; set; }
        public T? Data { get; set; }
        public string? Message { get; set; }
        public List<string> Errors { get; set; } = new();

        public static ApiResponse<T> SuccessResult(T data, string? message = null)
        {
            return new ApiResponse<T>
            {
                Success = true,
                Data = data,
                Message = message
            };
        }

        public static ApiResponse<T> ErrorResult(string error)
        {
            return new ApiResponse<T>
            {
                Success = false,
                Errors = new List<string> { error }
            };
        }

        public static ApiResponse<T> ErrorResult(List<string> errors)
        {
            return new ApiResponse<T>
            {
                Success = false,
                Errors = errors
            };
        }
    }

    public class PaginatedResponse<T>
    {
        public IEnumerable<T> Items { get; set; } = new List<T>();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public long Total { get; set; }
        public int TotalPages { get; set; }
        public bool HasNextPage => Page < TotalPages;
        public bool HasPreviousPage => Page > 1;
    }

    public class DashboardMetricsDto
    {
        public int TotalLogs { get; set; }
        public int TotalErrors { get; set; }
        public int ActiveEndpoints { get; set; }
        public int ActiveAlerts { get; set; }
        public double AverageResponseTime { get; set; }
        public List<LogLevelCountDto> LogsByLevel { get; set; } = new();
        public List<ServiceLogCountDto> LogsByService { get; set; } = new();
        public List<HourlyLogCountDto> LogsByHour { get; set; } = new();
    }

    public class LogLevelCountDto
    {
        public LogLevel Level { get; set; }
        public int Count { get; set; }
    }

    public class ServiceLogCountDto
    {
        public string Service { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class HourlyLogCountDto
    {
        public DateTime Hour { get; set; }
        public int Count { get; set; }
    }
}