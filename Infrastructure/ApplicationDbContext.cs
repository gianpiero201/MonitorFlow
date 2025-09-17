using Microsoft.EntityFrameworkCore;
using MonitorFlow.Api.Domain.Entities;
using MonitorFlow.Api.Domain.Enums;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace MonitorFlow.Api.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        // DbSets
        public DbSet<User> Users { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<Domain.Entities.Endpoint> Endpoints { get; set; }
        public DbSet<LogEntry> Logs { get; set; }
        public DbSet<AlertRule> AlertRules { get; set; }
        public DbSet<AlertEvent> AlertEvents { get; set; }
        public DbSet<SavedQuery> SavedQueries { get; set; }
        public DbSet<UserSettings> UserSettings { get; set; }
        public DbSet<WebhookDelivery> WebhookDeliveries { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure Enums as PostgreSQL enums
            modelBuilder.HasPostgresEnum<Domain.Enums.LogLevel>("log_level");
            modelBuilder.HasPostgresEnum<AlertSeverity>("alert_severity");
            modelBuilder.HasPostgresEnum<AlertStatus>("alert_status");
            modelBuilder.HasPostgresEnum<EndpointStatus>("endpoint_status");

            modelBuilder.Entity<RefreshToken>(entity =>
            {
                entity.ToTable("refresh_token");
            });

            // Profile Configuration
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("user");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.DisplayName).HasColumnName("display_name");
                entity.Property(e => e.AvatarUrl).HasColumnName("avatar_url");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

                // One-to-Many relationships
                entity.HasMany(e => e.Endpoints)
                      .WithOne(e => e.User)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(e => e.LogEntries)
                      .WithOne(e => e.User)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(e => e.AlertRules)
                      .WithOne(e => e.User)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(e => e.SavedQueries)
                      .WithOne(e => e.User)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                // One-to-One relationship
                entity.HasOne(e => e.UserSettings)
                      .WithOne(e => e.User)
                      .HasForeignKey<UserSettings>(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Endpoint Configuration
            modelBuilder.Entity<Domain.Entities.Endpoint>(entity =>
            {
                entity.ToTable("endpoints");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.Url).HasColumnName("url").IsRequired();
                entity.Property(e => e.Method).HasColumnName("method").HasDefaultValue("GET");
                entity.Property(e => e.IntervalSec).HasColumnName("interval_sec").HasDefaultValue(60);
                entity.Property(e => e.WebhookUrl).HasColumnName("webhook_url");
                entity.Property(e => e.Enabled).HasColumnName("enabled").HasDefaultValue(true);
                entity.Property(e => e.LastStatus).HasColumnName("last_status").HasDefaultValue(EndpointStatus.unknown);
                entity.Property(e => e.LastStatusCode).HasColumnName("last_status_code");
                entity.Property(e => e.LastLatencyMs).HasColumnName("last_latency_ms");
                entity.Property(e => e.LastCheckedAt).HasColumnName("last_checked_at");
                entity.Property(e => e.Error).HasColumnName("error");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

                // Indexes
                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_endpoints_user");

                // Relationships
                entity.HasMany(e => e.Logs)
                      .WithOne(e => e.Endpoint)
                      .HasForeignKey(e => e.EndpointId)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasMany(e => e.AlertEvents)
                      .WithOne(e => e.Endpoint)
                      .HasForeignKey(e => e.EndpointId)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasMany(e => e.WebhookDeliveries)
                      .WithOne(e => e.Endpoint)
                      .HasForeignKey(e => e.EndpointId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // LogEntry Configuration
            modelBuilder.Entity<LogEntry>(entity =>
            {
                entity.ToTable("logs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.EndpointId).HasColumnName("endpoint_id");
                entity.Property(e => e.Timestamp).HasColumnName("timestamp").HasDefaultValueSql("now()");
                entity.Property(e => e.Level).HasColumnName("level");
                entity.Property(e => e.Service).HasColumnName("service");
                entity.Property(e => e.Message).HasColumnName("message");
                entity.Property(e => e.Source).HasColumnName("source");
                entity.Property(e => e.Meta).HasColumnName("meta").HasColumnType("jsonb").HasDefaultValue("{}");

                // Indexes
                entity.HasIndex(e => new { e.UserId, e.Timestamp }).HasDatabaseName("idx_logs_user_time");
                entity.HasIndex(e => e.Level).HasDatabaseName("idx_logs_level");
                entity.HasIndex(e => e.Service).HasDatabaseName("idx_logs_service");
                entity.HasIndex(e => e.Meta).HasDatabaseName("idx_logs_meta_gin").HasMethod("gin");
            });

            // AlertRule Configuration
            modelBuilder.Entity<AlertRule>(entity =>
            {
                entity.ToTable("alert_rules");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.Name).HasColumnName("name").IsRequired();
                entity.Property(e => e.Query).HasColumnName("query");
                entity.Property(e => e.Severity).HasColumnName("severity").HasDefaultValue(AlertSeverity.warning);
                entity.Property(e => e.Enabled).HasColumnName("enabled").HasDefaultValue(true);
                entity.Property(e => e.ThrottleSeconds).HasColumnName("throttle_seconds").HasDefaultValue(300);
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

                // Indexes
                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_alert_rules_user");

                // Relationships
                entity.HasMany(e => e.AlertEvents)
                      .WithOne(e => e.Rule)
                      .HasForeignKey(e => e.RuleId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // AlertEvent Configuration
            modelBuilder.Entity<AlertEvent>(entity =>
            {
                entity.ToTable("alert_events");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.RuleId).HasColumnName("rule_id");
                entity.Property(e => e.EndpointId).HasColumnName("endpoint_id");
                entity.Property(e => e.OccurredAt).HasColumnName("occurred_at").HasDefaultValueSql("now()");
                entity.Property(e => e.Status).HasColumnName("status").HasDefaultValue(AlertStatus.active);
                entity.Property(e => e.Message).HasColumnName("message");
                entity.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb");
                entity.Property(e => e.ResolvedAt).HasColumnName("resolved_at");

                // Indexes
                entity.HasIndex(e => new { e.RuleId, e.OccurredAt }).HasDatabaseName("idx_alert_events_rule_time");
            });

            // SavedQuery Configuration
            modelBuilder.Entity<SavedQuery>(entity =>
            {
                entity.ToTable("saved_queries");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.Name).HasColumnName("name").IsRequired();
                entity.Property(e => e.Query).HasColumnName("query").IsRequired();
                entity.Property(e => e.Filters).HasColumnName("filters").HasColumnType("jsonb").HasDefaultValue("{}");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

                // Indexes
                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_saved_queries_user");
            });

            // UserSettings Configuration
            modelBuilder.Entity<UserSettings>(entity =>
            {
                entity.ToTable("user_settings");
                entity.HasKey(e => e.UserId);

                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.AutoRefresh).HasColumnName("auto_refresh").HasDefaultValue(true);
                entity.Property(e => e.RefreshInterval).HasColumnName("refresh_interval").HasDefaultValue(30);
                entity.Property(e => e.Theme).HasColumnName("theme").HasDefaultValue("system");
                entity.Property(e => e.Timezone).HasColumnName("timezone").HasDefaultValue("UTC");
                entity.Property(e => e.LogRetentionDays).HasColumnName("log_retention_days").HasDefaultValue(30);
                entity.Property(e => e.MaxLogSizeMb).HasColumnName("max_log_size_mb").HasDefaultValue(100);
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            });

            // WebhookDelivery Configuration
            modelBuilder.Entity<WebhookDelivery>(entity =>
            {
                entity.ToTable("webhook_deliveries");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.EndpointId).HasColumnName("endpoint_id");
                entity.Property(e => e.TargetUrl).HasColumnName("target_url").IsRequired();
                entity.Property(e => e.Success).HasColumnName("success");
                entity.Property(e => e.StatusCode).HasColumnName("status_code");
                entity.Property(e => e.ResponseMs).HasColumnName("response_ms");
                entity.Property(e => e.Error).HasColumnName("error");
                entity.Property(e => e.SentAt).HasColumnName("sent_at").HasDefaultValueSql("now()");
                entity.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb");

                // Indexes
                entity.HasIndex(e => e.EndpointId).HasDatabaseName("idx_webhook_deliveries_endpoint");
            });
        }

        public override int SaveChanges()
        {
            UpdateTimestamps();
            return base.SaveChanges();
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            UpdateTimestamps();
            return await base.SaveChangesAsync(cancellationToken);
        }

        private void UpdateTimestamps()
        {
            var entries = ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Modified && e.Entity.GetType().GetProperty("UpdatedAt") != null);

            foreach (var entry in entries)
            {
                entry.Property("UpdatedAt").CurrentValue = DateTime.UtcNow;
            }
        }
    }
}