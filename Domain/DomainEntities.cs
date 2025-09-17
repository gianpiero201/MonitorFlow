using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using MonitorFlow.Api.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using LogLevel = MonitorFlow.Api.Domain.Enums.LogLevel;

namespace MonitorFlow.Api.Domain.Entities
{
    [Index(nameof(Email), IsUnique = true)]
    public class User
    {
        public User()
        {
            Id = Guid.NewGuid();
        }

        public Guid Id { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(255)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        public string PasswordHash { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? DisplayName { get; set; }

        [MaxLength(500)]
        public string? AvatarUrl { get; set; }

        public bool IsEmailVerified { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastLoginAt { get; set; }

        public bool IsActive { get; set; } = true;

        // Password reset
        public string? PasswordResetToken { get; set; }
        public DateTime? PasswordResetTokenExpires { get; set; }

        // Email verification
        public string? EmailVerificationToken { get; set; }
        public DateTime? EmailVerificationTokenExpires { get; set; }

        // Navigation properties
        public virtual UserSettings? UserSettings { get; set; }
        public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
        public virtual ICollection<LogEntry> LogEntries { get; set; } = new List<LogEntry>();
        public virtual ICollection<AlertRule> AlertRules { get; set; } = new List<AlertRule>();
        public virtual ICollection<Endpoint> Endpoints { get; set; } = new List<Endpoint>();
        public virtual ICollection<SavedQuery> SavedQueries { get; set; } = new List<SavedQuery>();
    }

    [Index(nameof(Token), IsUnique = true)]
    [Index(nameof(UserId))]
    public class RefreshToken
    {
        public RefreshToken()
        {
            Id = Guid.NewGuid();
        }

        public Guid Id { get; set; }

        [Required]
        public string Token { get; set; } = string.Empty;

        [Required]
        public Guid UserId { get; set; }

        public DateTime ExpiresAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsRevoked { get; set; } = false;

        public DateTime? RevokedAt { get; set; }

        public string? RevokedByIp { get; set; }

        public string? CreatedByIp { get; set; }

        // Navigation property
        public virtual User User { get; set; } = null!;

        // Helper properties
        [NotMapped]
        public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
        public bool IsActive => !IsRevoked && !IsExpired;
    }

    public class UserSession
    {
        public UserSession()
        {
            Id = Guid.NewGuid();
        }

        public Guid Id { get; set; }

        [Required]
        public Guid UserId { get; set; }

        [Required]
        [MaxLength(255)]
        public string SessionToken { get; set; } = string.Empty;

        [MaxLength(45)]
        public string? IpAddress { get; set; }

        [MaxLength(500)]
        public string? UserAgent { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAt { get; set; }

        public DateTime? LastAccessedAt { get; set; }

        public bool IsActive { get; set; } = true;

        // Navigation property
        public virtual User User { get; set; } = null!;

        // Helper properties
        public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
        public bool IsValid => IsActive && !IsExpired;
    }

    public class Endpoint
    {
        [Key]
        public Guid Id { get; private set; }
        public Guid UserId { get; private set; }
        [Required]
        public string Url { get; private set; } = string.Empty;
        public string Method { get; private set; } = "GET";
        public int IntervalSec { get; private set; } = 60;
        public string? WebhookUrl { get; private set; }
        public bool Enabled { get; private set; } = true;
        public EndpointStatus LastStatus { get; private set; } = EndpointStatus.unknown;
        public int? LastStatusCode { get; private set; }
        public int? LastLatencyMs { get; private set; }
        public DateTime? LastCheckedAt { get; private set; }
        public string? Error { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public DateTime UpdatedAt { get; private set; }

        // Navigation Properties
        public virtual User User { get; private set; } = null!;
        public virtual ICollection<LogEntry> Logs { get; private set; } = new List<LogEntry>();
        public virtual ICollection<AlertEvent> AlertEvents { get; private set; } = new List<AlertEvent>();
        public virtual ICollection<WebhookDelivery> WebhookDeliveries { get; private set; } = new List<WebhookDelivery>();

        private Endpoint() { } // EF Core

        public Endpoint(Guid userId, string url, string method = "GET", int intervalSec = 60, string? webhookUrl = null)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Url = url ?? throw new ArgumentNullException(nameof(url));
            Method = method;
            IntervalSec = intervalSec >= 5 ? intervalSec : throw new ArgumentException("Interval must be >= 5 seconds");
            WebhookUrl = webhookUrl;
            CreatedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
        }

        public void UpdateStatus(EndpointStatus status, int? statusCode = null, int? latencyMs = null, string? error = null)
        {
            LastStatus = status;
            LastStatusCode = statusCode;
            LastLatencyMs = latencyMs;
            LastCheckedAt = DateTime.UtcNow;
            Error = error;
            UpdatedAt = DateTime.UtcNow;
        }

        public void UpdateEndpoint(string url, string method, int intervalSec, string? webhookUrl, bool enabled)
        {
            Url = url ?? throw new ArgumentNullException(nameof(url));
            Method = method;
            IntervalSec = intervalSec >= 5 ? intervalSec : throw new ArgumentException("Interval must be >= 5 seconds");
            WebhookUrl = webhookUrl;
            Enabled = enabled;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public class LogEntry
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Id { get; private set; }
        public Guid UserId { get; private set; }
        public Guid? EndpointId { get; private set; }
        public DateTime Timestamp { get; private set; }
        public LogLevel Level { get; private set; }
        public string? Service { get; private set; }
        public string? Message { get; private set; }
        public string? Source { get; private set; }
        public string Meta { get; private set; } = "{}"; // JSON as string

        // Navigation Properties
        public virtual User User { get; private set; } = null!;
        public virtual Endpoint? Endpoint { get; private set; }

        private LogEntry() { } // EF Core

        public LogEntry(Guid userId, LogLevel level, string? message = null, string? service = null, string? source = null, Guid? endpointId = null, string meta = "{}")
        {
            UserId = userId;
            EndpointId = endpointId;
            Timestamp = DateTime.UtcNow;
            Level = level;
            Service = service;
            Message = message;
            Source = source;
            Meta = meta;
        }
    }

    public class AlertRule
    {
        [Key]
        public Guid Id { get; private set; }
        public Guid UserId { get; private set; }
        [Required]
        public string Name { get; private set; } = string.Empty;
        public string? Query { get; private set; }
        public AlertSeverity Severity { get; private set; } = AlertSeverity.warning;
        public bool Enabled { get; private set; } = true;
        public int ThrottleSeconds { get; private set; } = 300;
        public DateTime CreatedAt { get; private set; }
        public DateTime UpdatedAt { get; private set; }

        // Navigation Properties
        public virtual User User { get; private set; } = null!;
        public virtual ICollection<AlertEvent> AlertEvents { get; private set; } = new List<AlertEvent>();

        private AlertRule() { } // EF Core

        public AlertRule(Guid userId, string name, string? query = null, AlertSeverity severity = AlertSeverity.warning, int throttleSeconds = 300)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Query = query;
            Severity = severity;
            ThrottleSeconds = throttleSeconds;
            CreatedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
        }

        public void UpdateRule(string name, string? query, AlertSeverity severity, bool enabled, int throttleSeconds)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Query = query;
            Severity = severity;
            Enabled = enabled;
            ThrottleSeconds = throttleSeconds;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public class AlertEvent
    {
        [Key]
        public Guid Id { get; private set; }
        public Guid RuleId { get; private set; }
        public Guid? EndpointId { get; private set; }
        public DateTime OccurredAt { get; private set; }
        public AlertStatus Status { get; private set; } = AlertStatus.active;
        public string? Message { get; private set; }
        public string? Payload { get; private set; } // JSON as string
        public DateTime? ResolvedAt { get; private set; }

        // Navigation Properties
        public virtual AlertRule Rule { get; private set; } = null!;
        public virtual Endpoint? Endpoint { get; private set; }

        private AlertEvent() { } // EF Core

        public AlertEvent(Guid ruleId, Guid? endpointId = null, string? message = null, string? payload = null)
        {
            Id = Guid.NewGuid();
            RuleId = ruleId;
            EndpointId = endpointId;
            OccurredAt = DateTime.UtcNow;
            Message = message;
            Payload = payload;
        }

        public void Resolve()
        {
            Status = AlertStatus.resolved;
            ResolvedAt = DateTime.UtcNow;
        }
    }

    public class SavedQuery
    {
        [Key]
        public Guid Id { get; private set; }
        public Guid UserId { get; private set; }
        [Required]
        public string Name { get; private set; } = string.Empty;
        [Required]
        public string Query { get; private set; } = string.Empty;
        public string Filters { get; private set; } = "{}"; // JSON as string
        public DateTime CreatedAt { get; private set; }
        public DateTime UpdatedAt { get; private set; }

        // Navigation Properties
        public virtual User User { get; private set; } = null!;

        private SavedQuery() { } // EF Core

        public SavedQuery(Guid userId, string name, string query, string filters = "{}")
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Query = query ?? throw new ArgumentNullException(nameof(query));
            Filters = filters;
            CreatedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
        }

        public void UpdateQuery(string name, string query, string filters)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Query = query ?? throw new ArgumentNullException(nameof(query));
            Filters = filters;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public class UserSettings
    {
        [Key]
        public Guid UserId { get; private set; }
        public bool AutoRefresh { get; private set; } = true;
        public int RefreshInterval { get; private set; } = 30;
        public string Theme { get; private set; } = "system";
        public string Timezone { get; private set; } = "UTC";
        public int LogRetentionDays { get; private set; } = 30;
        public int MaxLogSizeMb { get; private set; } = 100;
        public DateTime CreatedAt { get; private set; }
        public DateTime UpdatedAt { get; private set; }

        // Navigation Properties
        public virtual User User { get; private set; } = null!;

        private UserSettings() { } // EF Core

        public UserSettings(Guid userId)
        {
            UserId = userId;
            CreatedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
        }

        public void UpdateSettings(bool autoRefresh, int refreshInterval, string theme, string timezone, int logRetentionDays, int maxLogSizeMb)
        {
            if (refreshInterval < 5) throw new ArgumentException("Refresh interval must be >= 5 seconds");
            if (logRetentionDays < 0) throw new ArgumentException("Log retention days must be >= 0");
            if (maxLogSizeMb < 1) throw new ArgumentException("Max log size must be >= 1 MB");

            AutoRefresh = autoRefresh;
            RefreshInterval = refreshInterval;
            Theme = theme;
            Timezone = timezone;
            LogRetentionDays = logRetentionDays;
            MaxLogSizeMb = maxLogSizeMb;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public class WebhookDelivery
    {
        [Key]
        public Guid Id { get; private set; }
        public Guid EndpointId { get; private set; }
        [Required]
        public string TargetUrl { get; private set; } = string.Empty;
        public bool? Success { get; private set; }
        public int? StatusCode { get; private set; }
        public int? ResponseMs { get; private set; }
        public string? Error { get; private set; }
        public DateTime SentAt { get; private set; }
        public string? Payload { get; private set; } // JSON as string

        // Navigation Properties
        public virtual Endpoint Endpoint { get; private set; } = null!;

        private WebhookDelivery() { } // EF Core

        public WebhookDelivery(Guid endpointId, string targetUrl, string? payload = null)
        {
            Id = Guid.NewGuid();
            EndpointId = endpointId;
            TargetUrl = targetUrl ?? throw new ArgumentNullException(nameof(targetUrl));
            Payload = payload;
            SentAt = DateTime.UtcNow;
        }

        public void SetResult(bool success, int? statusCode = null, int? responseMs = null, string? error = null)
        {
            Success = success;
            StatusCode = statusCode;
            ResponseMs = responseMs;
            Error = error;
        }
    }
}