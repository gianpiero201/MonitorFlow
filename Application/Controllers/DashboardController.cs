using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MonitorFlow.Api.Data;
using MonitorFlow.Api.Domain.Entities;
using MonitorFlow.Api.DTOs.Common;
using MonitorFlow.Api.Domain.Enums;
using System.Security.Claims;
using LogLevel = MonitorFlow.Api.Domain.Enums.LogLevel;

namespace MonitorFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DashboardController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<DashboardController> _logger;

        public DashboardController(ApplicationDbContext context, ILogger<DashboardController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Obtém métricas gerais do dashboard
        /// </summary>
        [HttpGet("metrics")]
        public async Task<ActionResult<ApiResponse<DashboardMetricsDto>>> GetDashboardMetrics()
        {
            try
            {
                var userId = GetCurrentUserId();
                var now = DateTime.UtcNow;
                var last24Hours = now.AddHours(-24);
                var last7Days = now.AddDays(-7);
                var last30Days = now.AddDays(-30);

                // Basic counts
                var totalEndpoints = await _context.Endpoints
                    .CountAsync(e => e.UserId == userId);

                var activeEndpoints = await _context.Endpoints
                    .CountAsync(e => e.UserId == userId && e.Enabled);

                var totalAlertRules = await _context.AlertRules
                    .CountAsync(r => r.UserId == userId);

                var activeAlertRules = await _context.AlertRules
                    .CountAsync(r => r.UserId == userId && r.Enabled);

                // Logs metrics
                var totalLogs = await _context.Logs
                    .CountAsync(l => l.UserId == userId);

                var logsLast24h = await _context.Logs
                    .CountAsync(l => l.UserId == userId && l.Timestamp >= last24Hours);

                var errorLogsLast24h = await _context.Logs
                    .CountAsync(l => l.UserId == userId && l.Timestamp >= last24Hours && l.Level == LogLevel.ERROR);

                var warningLogsLast24h = await _context.Logs
                    .CountAsync(l => l.UserId == userId && l.Timestamp >= last24Hours && l.Level == LogLevel.WARN);

                // Endpoint status summary
                var endpointStatusCounts = await _context.Endpoints
                    .Where(e => e.UserId == userId)
                    .GroupBy(e => e.LastStatus)
                    .Select(g => new EndpointStatusCount
                    {
                        Status = g.Key,
                        Count = g.Count()
                    })
                    .ToListAsync();

                // Alert events
                var activeAlerts = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .CountAsync(e => e.Rule.UserId == userId && e.Status == AlertStatus.active);

                var alertsLast24h = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .CountAsync(e => e.Rule.UserId == userId && e.OccurredAt >= last24Hours);

                // Recent activity
                var recentLogs = await _context.Logs
                    .Where(l => l.UserId == userId)
                    .OrderByDescending(l => l.Timestamp)
                    .Take(10)
                    .Select(l => new RecentLogDto
                    {
                        Id = l.Id,
                        Timestamp = l.Timestamp,
                        Level = l.Level,
                        Service = l.Service,
                        Message = l.Message,
                        Source = l.Source
                    })
                    .ToListAsync();

                var metrics = new DashboardMetricsDto
                {
                    TotalEndpoints = totalEndpoints,
                    ActiveEndpoints = activeEndpoints,
                    TotalAlertRules = totalAlertRules,
                    ActiveAlertRules = activeAlertRules,
                    TotalLogs = totalLogs,
                    LogsLast24h = logsLast24h,
                    ErrorLogsLast24h = errorLogsLast24h,
                    WarningLogsLast24h = warningLogsLast24h,
                    EndpointStatusCounts = endpointStatusCounts,
                    ActiveAlerts = activeAlerts,
                    AlertsLast24h = alertsLast24h,
                    RecentLogs = recentLogs,
                    LastUpdated = now
                };

                return Ok(ApiResponse<DashboardMetricsDto>.SuccessResult(metrics));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting dashboard metrics for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<DashboardMetricsDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém dados para gráficos de logs por período
        /// </summary>
        [HttpGet("logs/chart")]
        public async Task<ActionResult<ApiResponse<LogChartDataDto>>> GetLogsChartData(
            [FromQuery] string period = "24h",
            [FromQuery] LogLevel? level = null)
        {
            try
            {
                var userId = GetCurrentUserId();
                var now = DateTime.UtcNow;
                DateTime startDate;
                string groupFormat;
                int intervalMinutes;

                switch (period.ToLower())
                {
                    case "1h":
                        startDate = now.AddHours(-1);
                        groupFormat = "yyyy-MM-dd HH:mm";
                        intervalMinutes = 5;
                        break;
                    case "24h":
                        startDate = now.AddHours(-24);
                        groupFormat = "yyyy-MM-dd HH";
                        intervalMinutes = 60;
                        break;
                    case "7d":
                        startDate = now.AddDays(-7);
                        groupFormat = "yyyy-MM-dd";
                        intervalMinutes = 1440;
                        break;
                    case "30d":
                        startDate = now.AddDays(-30);
                        groupFormat = "yyyy-MM-dd";
                        intervalMinutes = 1440;
                        break;
                    default:
                        startDate = now.AddHours(-24);
                        groupFormat = "yyyy-MM-dd HH";
                        intervalMinutes = 60;
                        break;
                }

                var query = _context.Logs
                    .Where(l => l.UserId == userId && l.Timestamp >= startDate);

                if (level.HasValue)
                {
                    query = query.Where(l => l.Level == level.Value);
                }

                var logs = await query.ToListAsync();

                // Group logs by time intervals
                var groupedData = logs
                    .GroupBy(l => new DateTime(
                        l.Timestamp.Year,
                        l.Timestamp.Month,
                        l.Timestamp.Day,
                        period == "1h" ? l.Timestamp.Hour : (period == "24h" ? l.Timestamp.Hour : 0),
                        period == "1h" ? (l.Timestamp.Minute / 5) * 5 : 0,
                        0
                    ))
                    .Select(g => new LogChartPoint
                    {
                        Timestamp = g.Key,
                        Count = g.Count(),
                        ErrorCount = g.Count(l => l.Level == LogLevel.ERROR),
                        WarnCount = g.Count(l => l.Level == LogLevel.WARN),
                        InfoCount = g.Count(l => l.Level == LogLevel.INFO),
                        DebugCount = g.Count(l => l.Level == LogLevel.DEBUG)
                    })
                    .OrderBy(x => x.Timestamp)
                    .ToList();

                // Fill gaps in time series
                var filledData = FillTimeGaps(groupedData, startDate, now, intervalMinutes);

                var chartData = new LogChartDataDto
                {
                    Period = period,
                    StartDate = startDate,
                    EndDate = now,
                    DataPoints = filledData,
                    TotalCount = logs.Count,
                    Level = level
                };

                return Ok(ApiResponse<LogChartDataDto>.SuccessResult(chartData));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting logs chart data for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<LogChartDataDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém dados para gráfico de status de endpoints
        /// </summary>
        [HttpGet("endpoints/chart")]
        public async Task<ActionResult<ApiResponse<EndpointChartDataDto>>> GetEndpointsChartData(
            [FromQuery] string period = "24h")
        {
            try
            {
                var userId = GetCurrentUserId();
                var now = DateTime.UtcNow;
                DateTime startDate;

                switch (period.ToLower())
                {
                    case "1h":
                        startDate = now.AddHours(-1);
                        break;
                    case "24h":
                        startDate = now.AddHours(-24);
                        break;
                    case "7d":
                        startDate = now.AddDays(-7);
                        break;
                    case "30d":
                        startDate = now.AddDays(-30);
                        break;
                    default:
                        startDate = now.AddHours(-24);
                        break;
                }

                // Get endpoint status over time from logs
                var endpointLogs = await _context.Logs
                    .Where(l => l.UserId == userId && 
                               l.EndpointId != null && 
                               l.Timestamp >= startDate &&
                               l.Source == "HealthCheck")
                    .Include(l => l.Endpoint)
                    .OrderBy(l => l.Timestamp)
                    .ToListAsync();

                var endpointData = endpointLogs
                    .Where(l => l.Endpoint != null)
                    .GroupBy(l => new { l.EndpointId, l.Endpoint!.Url })
                    .Select(g => new EndpointStatusHistory
                    {
                        EndpointId = g.Key.EndpointId!.Value,
                        EndpointUrl = g.Key.Url,
                        StatusHistory = g.OrderBy(l => l.Timestamp)
                            .Select(l => new EndpointStatusPoint
                            {
                                Timestamp = l.Timestamp,
                                Status = ExtractStatusFromMeta(l.Meta),
                                ResponseTime = ExtractResponseTimeFromMeta(l.Meta)
                            })
                            .ToList()
                    })
                    .ToList();

                var chartData = new EndpointChartDataDto
                {
                    Period = period,
                    StartDate = startDate,
                    EndDate = now,
                    EndpointData = endpointData
                };

                return Ok(ApiResponse<EndpointChartDataDto>.SuccessResult(chartData));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting endpoints chart data for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<EndpointChartDataDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém estatísticas de performance dos endpoints
        /// </summary>
        [HttpGet("endpoints/performance")]
        public async Task<ActionResult<ApiResponse<EndpointPerformanceDto>>> GetEndpointPerformance(
            [FromQuery] string period = "24h")
        {
            try
            {
                var userId = GetCurrentUserId();
                var now = DateTime.UtcNow;
                DateTime startDate;

                switch (period.ToLower())
                {
                    case "1h":
                        startDate = now.AddHours(-1);
                        break;
                    case "24h":
                        startDate = now.AddHours(-24);
                        break;
                    case "7d":
                        startDate = now.AddDays(-7);
                        break;
                    case "30d":
                        startDate = now.AddDays(-30);
                        break;
                    default:
                        startDate = now.AddHours(-24);
                        break;
                }

                var endpoints = await _context.Endpoints
                    .Where(e => e.UserId == userId)
                    .ToListAsync();

                var performanceData = new List<EndpointPerformanceItem>();

                foreach (var endpoint in endpoints)
                {
                    var healthCheckLogs = await _context.Logs
                        .Where(l => l.EndpointId == endpoint.Id && 
                                   l.Timestamp >= startDate &&
                                   l.Source == "HealthCheck")
                        .ToListAsync();

                    var responseTimes = new List<int>();
                    var uptimeChecks = 0;
                    var totalChecks = healthCheckLogs.Count;

                    foreach (var log in healthCheckLogs)
                    {
                        try
                        {
                            var meta = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(log.Meta);
                            if (meta != null)
                            {
                                if (meta.ContainsKey("status") && meta["status"].ToString() == "up")
                                {
                                    uptimeChecks++;
                                }

                                if (meta.ContainsKey("responseTime") && 
                                    int.TryParse(meta["responseTime"].ToString(), out var responseTime))
                                {
                                    responseTimes.Add(responseTime);
                                }
                            }
                        }
                        catch
                        {
                            // Ignore JSON parsing errors
                        }
                    }

                    var uptimePercentage = totalChecks > 0 ? (double)uptimeChecks / totalChecks * 100 : 0;
                    var avgResponseTime = responseTimes.Count > 0 ? responseTimes.Average() : 0;
                    var minResponseTime = responseTimes.Count > 0 ? responseTimes.Min() : 0;
                    var maxResponseTime = responseTimes.Count > 0 ? responseTimes.Max() : 0;

                    performanceData.Add(new EndpointPerformanceItem
                    {
                        EndpointId = endpoint.Id,
                        Url = endpoint.Url,
                        UptimePercentage = uptimePercentage,
                        AverageResponseTime = avgResponseTime,
                        MinResponseTime = minResponseTime,
                        MaxResponseTime = maxResponseTime,
                        TotalChecks = totalChecks,
                        SuccessfulChecks = uptimeChecks,
                        LastStatus = endpoint.LastStatus,
                        LastCheckedAt = endpoint.LastCheckedAt
                    });
                }

                var performance = new EndpointPerformanceDto
                {
                    Period = period,
                    StartDate = startDate,
                    EndDate = now,
                    Endpoints = performanceData.OrderByDescending(e => e.UptimePercentage).ToList(),
                    OverallUptimePercentage = performanceData.Count > 0 ? 
                        performanceData.Average(e => e.UptimePercentage) : 0,
                    AverageResponseTime = performanceData.Count > 0 ? 
                        performanceData.Average(e => e.AverageResponseTime) : 0
                };

                return Ok(ApiResponse<EndpointPerformanceDto>.SuccessResult(performance));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting endpoint performance for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<EndpointPerformanceDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém resumo das atividades recentes
        /// </summary>
        [HttpGet("activity")]
        public async Task<ActionResult<ApiResponse<ActivitySummaryDto>>> GetActivitySummary(
            [FromQuery] int limit = 50)
        {
            try
            {
                var userId = GetCurrentUserId();
                var last24Hours = DateTime.UtcNow.AddHours(-24);

                // Recent logs
                var recentLogs = await _context.Logs
                    .Where(l => l.UserId == userId && l.Timestamp >= last24Hours)
                    .OrderByDescending(l => l.Timestamp)
                    .Take(limit)
                    .Include(l => l.Endpoint)
                    .Select(l => new ActivityItem
                    {
                        Id = l.Id.ToString(),
                        Type = "log",
                        Timestamp = l.Timestamp,
                        Title = l.Service ?? "System",
                        Description = l.Message ?? "",
                        Level = l.Level.ToString(),
                        Source = l.Source,
                        EndpointUrl = l.Endpoint != null ? l.Endpoint.Url : null
                    })
                    .ToListAsync();

                // Recent alert events
                var recentAlerts = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .Include(e => e.Endpoint)
                    .Where(e => e.Rule.UserId == userId && e.OccurredAt >= last24Hours)
                    .OrderByDescending(e => e.OccurredAt)
                    .Take(limit)
                    .Select(e => new ActivityItem
                    {
                        Id = e.Id.ToString(),
                        Type = "alert",
                        Timestamp = e.OccurredAt,
                        Title = e.Rule.Name,
                        Description = e.Message ?? "",
                        Level = e.Rule.Severity.ToString(),
                        Source = "AlertSystem",
                        EndpointUrl = e.Endpoint != null ? e.Endpoint.Url : null,
                        Status = e.Status.ToString()
                    })
                    .ToListAsync();

                // Combine and sort all activities
                var allActivities = recentLogs.Concat(recentAlerts)
                    .OrderByDescending(a => a.Timestamp)
                    .Take(limit)
                    .ToList();

                var summary = new ActivitySummaryDto
                {
                    Activities = allActivities,
                    TotalActivities = allActivities.Count,
                    Period = "24h",
                    LastUpdated = DateTime.UtcNow
                };

                return Ok(ApiResponse<ActivitySummaryDto>.SuccessResult(summary));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting activity summary for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<ActivitySummaryDto>.ErrorResult("Internal server error"));
            }
        }

        #region Private Methods

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                            User.FindFirst("sub")?.Value;
            return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException("User ID not found in token"));
        }

        private List<LogChartPoint> FillTimeGaps(List<LogChartPoint> data, DateTime start, DateTime end, int intervalMinutes)
        {
            var result = new List<LogChartPoint>();
            var current = start;

            while (current <= end)
            {
                var existing = data.FirstOrDefault(d => d.Timestamp == current);
                if (existing != null)
                {
                    result.Add(existing);
                }
                else
                {
                    result.Add(new LogChartPoint
                    {
                        Timestamp = current,
                        Count = 0,
                        ErrorCount = 0,
                        WarnCount = 0,
                        InfoCount = 0,
                        DebugCount = 0
                    });
                }

                current = current.AddMinutes(intervalMinutes);
            }

            return result;
        }

        private string ExtractStatusFromMeta(string meta)
        {
            try
            {
                var metaObj = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(meta);
                return metaObj?.ContainsKey("status") == true ? metaObj["status"].ToString() ?? "unknown" : "unknown";
            }
            catch
            {
                return "unknown";
            }
        }

        private int? ExtractResponseTimeFromMeta(string meta)
        {
            try
            {
                var metaObj = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(meta);
                if (metaObj?.ContainsKey("responseTime") == true && 
                    int.TryParse(metaObj["responseTime"].ToString(), out var responseTime))
                {
                    return responseTime;
                }
            }
            catch
            {
                // Ignore parsing errors
            }
            return null;
        }

        #endregion
    }

    #region DTOs

    public class DashboardMetricsDto
    {
        public int TotalEndpoints { get; set; }
        public int ActiveEndpoints { get; set; }
        public int TotalAlertRules { get; set; }
        public int ActiveAlertRules { get; set; }
        public int TotalLogs { get; set; }
        public int LogsLast24h { get; set; }
        public int ErrorLogsLast24h { get; set; }
        public int WarningLogsLast24h { get; set; }
        public List<EndpointStatusCount> EndpointStatusCounts { get; set; } = new();
        public int ActiveAlerts { get; set; }
        public int AlertsLast24h { get; set; }
        public List<RecentLogDto> RecentLogs { get; set; } = new();
        public DateTime LastUpdated { get; set; }
    }

    public class EndpointStatusCount
    {
        public EndpointStatus Status { get; set; }
        public int Count { get; set; }
    }

    public class RecentLogDto
    {
        public long Id { get; set; }
        public DateTime Timestamp { get; set; }
        public LogLevel Level { get; set; }
        public string? Service { get; set; }
        public string? Message { get; set; }
        public string? Source { get; set; }
    }

    public class LogChartDataDto
    {
        public string Period { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<LogChartPoint> DataPoints { get; set; } = new();
        public int TotalCount { get; set; }
        public LogLevel? Level { get; set; }
    }

    public class LogChartPoint
    {
        public DateTime Timestamp { get; set; }
        public int Count { get; set; }
        public int ErrorCount { get; set; }
        public int WarnCount { get; set; }
        public int InfoCount { get; set; }
        public int DebugCount { get; set; }
    }

    public class EndpointChartDataDto
    {
        public string Period { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<EndpointStatusHistory> EndpointData { get; set; } = new();
    }

    public class EndpointStatusHistory
    {
        public Guid EndpointId { get; set; }
        public string EndpointUrl { get; set; } = string.Empty;
        public List<EndpointStatusPoint> StatusHistory { get; set; } = new();
    }

    public class EndpointStatusPoint
    {
        public DateTime Timestamp { get; set; }
        public string Status { get; set; } = string.Empty;
        public int? ResponseTime { get; set; }
    }

    public class EndpointPerformanceDto
    {
        public string Period { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<EndpointPerformanceItem> Endpoints { get; set; } = new();
        public double OverallUptimePercentage { get; set; }
        public double AverageResponseTime { get; set; }
    }

    public class EndpointPerformanceItem
    {
        public Guid EndpointId { get; set; }
        public string Url { get; set; } = string.Empty;
        public double UptimePercentage { get; set; }
        public double AverageResponseTime { get; set; }
        public double MinResponseTime { get; set; }
        public double MaxResponseTime { get; set; }
        public int TotalChecks { get; set; }
        public int SuccessfulChecks { get; set; }
        public EndpointStatus LastStatus { get; set; }
        public DateTime? LastCheckedAt { get; set; }
    }

    public class ActivitySummaryDto
    {
        public List<ActivityItem> Activities { get; set; } = new();
        public int TotalActivities { get; set; }
        public string Period { get; set; } = string.Empty;
        public DateTime LastUpdated { get; set; }
    }

    public class ActivityItem
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty; // "log", "alert", "endpoint"
        public DateTime Timestamp { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public string? Source { get; set; }
        public string? EndpointUrl { get; set; }
        public string? Status { get; set; }
    }

    #endregion
}