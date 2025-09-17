namespace MonitorFlow.Configuration
{
    public class JwtSettings
    {
        public const string SectionName = "JwtSettings";

        public string SecretKey { get; set; } = string.Empty;
        public string Issuer { get; set; } = string.Empty;
        public string Audience { get; set; } = string.Empty;
        public int AccessTokenExpirationMinutes { get; set; } = 60; // 1 hour
        public int RefreshTokenExpirationDays { get; set; } = 7; // 7 days
        public int PasswordResetTokenExpirationMinutes { get; set; } = 15; // 15 minutes
        public int EmailVerificationTokenExpirationHours { get; set; } = 24; // 24 hours
        public bool ValidateIssuer { get; set; } = true;
        public bool ValidateAudience { get; set; } = true;
        public bool ValidateLifetime { get; set; } = true;
        public bool ValidateIssuerSigningKey { get; set; } = true;
        public int ClockSkewMinutes { get; set; } = 5; // 5 minutes clock skew tolerance
    }

    public class AuthSettings
    {
        public const string SectionName = "AuthSettings";

        public bool RequireEmailVerification { get; set; } = false;
        public bool AllowSelfRegistration { get; set; } = true;
        public int MaxLoginAttempts { get; set; } = 5;
        public int LockoutDurationMinutes { get; set; } = 30;
        public int SessionTimeoutMinutes { get; set; } = 1440; // 24 hours
        public bool RequireUniqueEmail { get; set; } = true;
        public bool EnablePasswordReset { get; set; } = true;
        public string DefaultAvatarUrl { get; set; } = "/assets/default-avatar.png";
    }

    public class SecuritySettings
    {
        public const string SectionName = "SecuritySettings";

        public int MinPasswordLength { get; set; } = 8;
        public bool RequireUppercase { get; set; } = true;
        public bool RequireLowercase { get; set; } = true;
        public bool RequireDigit { get; set; } = true;
        public bool RequireSpecialCharacter { get; set; } = true;
        public int PasswordHistoryLimit { get; set; } = 5;
        public int MaxRefreshTokensPerUser { get; set; } = 5;
        public bool EnableBruteForceProtection { get; set; } = true;
        public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
        public bool EnableRateLimiting { get; set; } = true;
        public int RateLimitRequests { get; set; } = 100;
        public int RateLimitWindowMinutes { get; set; } = 15;
    }
}