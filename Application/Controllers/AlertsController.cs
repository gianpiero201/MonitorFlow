using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MonitorFlow.Api.Data;
using MonitorFlow.Api.Domain.Entities;
using MonitorFlow.Api.DTOs.Common;
using MonitorFlow.Api.DTOs.Alerts;
using MonitorFlow.Api.Domain.Enums;
using System.Security.Claims;
using System.Text.Json;
using LogLevel = MonitorFlow.Api.Domain.Enums.LogLevel;

namespace MonitorFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class AlertsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AlertsController> _logger;

        public AlertsController(ApplicationDbContext context, ILogger<AlertsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Obtém todas as regras de alerta do usuário
        /// </summary>
        [HttpGet("rules")]
        public async Task<ActionResult<ApiResponse<PaginatedResponse<AlertRuleDto>>>> GetAlertRules(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] bool? enabled = null,
            [FromQuery] AlertSeverity? severity = null)
        {
            try
            {
                var userId = GetCurrentUserId();

                var query = _context.AlertRules
                    .Where(r => r.UserId == userId)
                    .AsQueryable();

                // Apply filters
                if (enabled.HasValue)
                    query = query.Where(r => r.Enabled == enabled.Value);

                if (severity.HasValue)
                    query = query.Where(r => r.Severity == severity.Value);

                var totalCount = await query.CountAsync();

                var rules = await query
                    .OrderByDescending(r => r.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(r => new AlertRuleDto
                    {
                        Id = r.Id,
                        UserId = r.UserId,
                        Name = r.Name,
                        Query = r.Query,
                        Severity = r.Severity,
                        Enabled = r.Enabled,
                        ThrottleSeconds = r.ThrottleSeconds,
                        CreatedAt = r.CreatedAt,
                        UpdatedAt = r.UpdatedAt
                    })
                    .ToListAsync();

                var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

                var result = new PaginatedResponse<AlertRuleDto>
                {
                    Items = rules,
                    Page = page,
                    PageSize = pageSize,
                    Total = totalCount,
                    TotalPages = totalPages
                };

                return Ok(ApiResponse<PaginatedResponse<AlertRuleDto>>.SuccessResult(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting alert rules for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<PaginatedResponse<AlertRuleDto>>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém uma regra de alerta específica por ID
        /// </summary>
        [HttpGet("rules/{id}")]
        public async Task<ActionResult<ApiResponse<AlertRuleDto>>> GetAlertRule(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var rule = await _context.AlertRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                if (rule == null)
                {
                    return NotFound(ApiResponse<AlertRuleDto>.ErrorResult("Alert rule not found"));
                }

                var ruleDto = new AlertRuleDto
                {
                    Id = rule.Id,
                    UserId = rule.UserId,
                    Name = rule.Name,
                    Query = rule.Query,
                    Severity = rule.Severity,
                    Enabled = rule.Enabled,
                    ThrottleSeconds = rule.ThrottleSeconds,
                    CreatedAt = rule.CreatedAt,
                    UpdatedAt = rule.UpdatedAt
                };

                return Ok(ApiResponse<AlertRuleDto>.SuccessResult(ruleDto));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting alert rule {RuleId}", id);
                return StatusCode(500, ApiResponse<AlertRuleDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Cria uma nova regra de alerta
        /// </summary>
        [HttpPost("rules")]
        public async Task<ActionResult<ApiResponse<AlertRuleDto>>> CreateAlertRule([FromBody] CreateAlertRuleDto createDto)
        {
            try
            {
                var userId = GetCurrentUserId();

                // Check if user has reached the maximum number of rules
                var existingRulesCount = await _context.AlertRules
                    .CountAsync(r => r.UserId == userId);

                if (existingRulesCount >= 100) // From appsettings MaxRulesPerUser
                {
                    return BadRequest(ApiResponse<AlertRuleDto>.ErrorResult("Maximum number of alert rules reached"));
                }

                var rule = new AlertRule(
                    userId,
                    createDto.Name,
                    createDto.Query,
                    createDto.Severity ?? AlertSeverity.warning,
                    createDto.ThrottleSeconds ?? 300
                );

                _context.AlertRules.Add(rule);
                await _context.SaveChangesAsync();

                var ruleDto = new AlertRuleDto
                {
                    Id = rule.Id,
                    UserId = rule.UserId,
                    Name = rule.Name,
                    Query = rule.Query,
                    Severity = rule.Severity,
                    Enabled = rule.Enabled,
                    ThrottleSeconds = rule.ThrottleSeconds,
                    CreatedAt = rule.CreatedAt,
                    UpdatedAt = rule.UpdatedAt
                };

                // Log the creation
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.INFO,
                    $"Alert rule created: {createDto.Name}",
                    "AlertService",
                    "System",
                    null,
                    $"{{\"ruleId\":\"{rule.Id}\",\"severity\":\"{rule.Severity}\"}}"
                );
                _context.Logs.Add(logEntry);
                await _context.SaveChangesAsync();

                return CreatedAtAction(
                    nameof(GetAlertRule),
                    new { id = rule.Id },
                    ApiResponse<AlertRuleDto>.SuccessResult(ruleDto, "Alert rule created successfully")
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating alert rule for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<AlertRuleDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Atualiza uma regra de alerta existente
        /// </summary>
        [HttpPut("rules/{id}")]
        public async Task<ActionResult<ApiResponse<AlertRuleDto>>> UpdateAlertRule(Guid id, [FromBody] UpdateAlertRuleDto updateDto)
        {
            try
            {
                var userId = GetCurrentUserId();

                var rule = await _context.AlertRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                if (rule == null)
                {
                    return NotFound(ApiResponse<AlertRuleDto>.ErrorResult("Alert rule not found"));
                }

                rule.UpdateRule(
                    updateDto.Name ?? rule.Name,
                    updateDto.Query,
                    updateDto.Severity ?? rule.Severity,
                    updateDto.Enabled ?? rule.Enabled,
                    updateDto.ThrottleSeconds ?? rule.ThrottleSeconds
                );

                await _context.SaveChangesAsync();

                var ruleDto = new AlertRuleDto
                {
                    Id = rule.Id,
                    UserId = rule.UserId,
                    Name = rule.Name,
                    Query = rule.Query,
                    Severity = rule.Severity,
                    Enabled = rule.Enabled,
                    ThrottleSeconds = rule.ThrottleSeconds,
                    CreatedAt = rule.CreatedAt,
                    UpdatedAt = rule.UpdatedAt
                };

                // Log the update
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.INFO,
                    $"Alert rule updated: {rule.Name}",
                    "AlertService",
                    "System",
                    null,
                    $"{{\"ruleId\":\"{rule.Id}\",\"enabled\":{rule.Enabled}}}"
                );
                _context.Logs.Add(logEntry);
                await _context.SaveChangesAsync();

                return Ok(ApiResponse<AlertRuleDto>.SuccessResult(ruleDto, "Alert rule updated successfully"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating alert rule {RuleId}", id);
                return StatusCode(500, ApiResponse<AlertRuleDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Remove uma regra de alerta
        /// </summary>
        [HttpDelete("rules/{id}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteAlertRule(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var rule = await _context.AlertRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                if (rule == null)
                {
                    return NotFound(ApiResponse<object>.ErrorResult("Alert rule not found"));
                }

                // Log the deletion before removing
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.WARN,
                    $"Alert rule deleted: {rule.Name}",
                    "AlertService",
                    "System",
                    null,
                    $"{{\"ruleId\":\"{rule.Id}\"}}"
                );
                _context.Logs.Add(logEntry);

                _context.AlertRules.Remove(rule);
                await _context.SaveChangesAsync();

                return Ok(ApiResponse<object>.SuccessResult(null, "Alert rule deleted successfully"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting alert rule {RuleId}", id);
                return StatusCode(500, ApiResponse<object>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Testa uma regra de alerta
        /// </summary>
        [HttpPost("rules/{id}/test")]
        public async Task<ActionResult<ApiResponse<AlertTestResult>>> TestAlertRule(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var rule = await _context.AlertRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                if (rule == null)
                {
                    return NotFound(ApiResponse<AlertTestResult>.ErrorResult("Alert rule not found"));
                }

                var testResult = await ExecuteAlertRuleTest(rule);

                // Create test event
                var testEvent = new AlertEvent(
                    rule.Id,
                    null,
                    $"Test execution of rule '{rule.Name}'",
                    JsonSerializer.Serialize(testResult)
                );
                testEvent.Resolve(); // Mark as resolved immediately since it's a test

                _context.AlertEvents.Add(testEvent);

                // Log the test
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.INFO,
                    $"Alert rule tested: {rule.Name}",
                    "AlertService",
                    "Test",
                    null,
                    $"{{\"ruleId\":\"{rule.Id}\",\"matches\":{testResult.MatchCount}}}"
                );
                _context.Logs.Add(logEntry);

                await _context.SaveChangesAsync();

                return Ok(ApiResponse<AlertTestResult>.SuccessResult(testResult, "Alert rule test completed"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error testing alert rule {RuleId}", id);
                return StatusCode(500, ApiResponse<AlertTestResult>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém eventos de alerta com paginação e filtros
        /// </summary>
        [HttpGet("events")]
        public async Task<ActionResult<ApiResponse<PaginatedResponse<AlertEventDto>>>> GetAlertEvents(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] AlertStatus? status = null,
            [FromQuery] Guid? ruleId = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var userId = GetCurrentUserId();

                var query = _context.AlertEvents
                    .Include(e => e.Rule)
                    .Include(e => e.Endpoint)
                    .Where(e => e.Rule.UserId == userId)
                    .AsQueryable();

                // Apply filters
                if (status.HasValue)
                    query = query.Where(e => e.Status == status.Value);

                if (ruleId.HasValue)
                    query = query.Where(e => e.RuleId == ruleId.Value);

                if (startDate.HasValue)
                    query = query.Where(e => e.OccurredAt >= startDate.Value);

                if (endDate.HasValue)
                    query = query.Where(e => e.OccurredAt <= endDate.Value);

                var totalCount = await query.CountAsync();

                var events = await query
                    .OrderByDescending(e => e.OccurredAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(e => new AlertEventDto
                    {
                        Id = e.Id,
                        RuleId = e.RuleId,
                        RuleName = e.Rule.Name,
                        EndpointId = e.EndpointId,
                        EndpointUrl = e.Endpoint != null ? e.Endpoint.Url : null,
                        OccurredAt = e.OccurredAt,
                        Status = e.Status,
                        Message = e.Message,
                        Payload = e.Payload,
                        ResolvedAt = e.ResolvedAt,
                        Severity = e.Rule.Severity
                    })
                    .ToListAsync();

                var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

                var result = new PaginatedResponse<AlertEventDto>
                {
                    Items = events,
                    Page = page,
                    PageSize = pageSize,
                    Total = totalCount,
                    TotalPages = totalPages
                };

                return Ok(ApiResponse<PaginatedResponse<AlertEventDto>>.SuccessResult(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting alert events for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<PaginatedResponse<AlertEventDto>>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Resolve um evento de alerta
        /// </summary>
        [HttpPost("events/{id}/resolve")]
        public async Task<ActionResult<ApiResponse<AlertEventDto>>> ResolveAlertEvent(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var alertEvent = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .Include(e => e.Endpoint)
                    .FirstOrDefaultAsync(e => e.Id == id && e.Rule.UserId == userId);

                if (alertEvent == null)
                {
                    return NotFound(ApiResponse<AlertEventDto>.ErrorResult("Alert event not found"));
                }

                if (alertEvent.Status == AlertStatus.resolved)
                {
                    return BadRequest(ApiResponse<AlertEventDto>.ErrorResult("Alert event is already resolved"));
                }

                alertEvent.Resolve();
                await _context.SaveChangesAsync();

                var eventDto = new AlertEventDto
                {
                    Id = alertEvent.Id,
                    RuleId = alertEvent.RuleId,
                    RuleName = alertEvent.Rule.Name,
                    EndpointId = alertEvent.EndpointId,
                    EndpointUrl = alertEvent.Endpoint?.Url,
                    OccurredAt = alertEvent.OccurredAt,
                    Status = alertEvent.Status,
                    Message = alertEvent.Message,
                    Payload = alertEvent.Payload,
                    ResolvedAt = alertEvent.ResolvedAt,
                    Severity = alertEvent.Rule.Severity
                };

                // Log the resolution
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.INFO,
                    $"Alert event resolved: {alertEvent.Rule.Name}",
                    "AlertService",
                    "Resolution",
                    alertEvent.EndpointId,
                    $"{{\"eventId\":\"{alertEvent.Id}\",\"ruleId\":\"{alertEvent.RuleId}\"}}"
                );
                _context.Logs.Add(logEntry);
                await _context.SaveChangesAsync();

                return Ok(ApiResponse<AlertEventDto>.SuccessResult(eventDto, "Alert event resolved successfully"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resolving alert event {EventId}", id);
                return StatusCode(500, ApiResponse<AlertEventDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém estatísticas de alertas
        /// </summary>
        [HttpGet("stats")]
        public async Task<ActionResult<ApiResponse<AlertStatsDto>>> GetAlertStats(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var userId = GetCurrentUserId();
                var start = startDate ?? DateTime.UtcNow.AddDays(-30);
                var end = endDate ?? DateTime.UtcNow;

                var totalRules = await _context.AlertRules
                    .CountAsync(r => r.UserId == userId);

                var enabledRules = await _context.AlertRules
                    .CountAsync(r => r.UserId == userId && r.Enabled);

                var totalEvents = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .CountAsync(e => e.Rule.UserId == userId && 
                               e.OccurredAt >= start && 
                               e.OccurredAt <= end);

                var activeEvents = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .CountAsync(e => e.Rule.UserId == userId && 
                               e.Status == AlertStatus.active &&
                               e.OccurredAt >= start && 
                               e.OccurredAt <= end);

                var resolvedEvents = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .CountAsync(e => e.Rule.UserId == userId && 
                               e.Status == AlertStatus.resolved &&
                               e.OccurredAt >= start && 
                               e.OccurredAt <= end);

                var eventsBySeverity = await _context.AlertEvents
                    .Include(e => e.Rule)
                    .Where(e => e.Rule.UserId == userId && 
                               e.OccurredAt >= start && 
                               e.OccurredAt <= end)
                    .GroupBy(e => e.Rule.Severity)
                    .Select(g => new AlertSeverityCount
                    {
                        Severity = g.Key,
                        Count = g.Count()
                    })
                    .ToListAsync();

                var stats = new AlertStatsDto
                {
                    TotalRules = totalRules,
                    EnabledRules = enabledRules,
                    TotalEvents = totalEvents,
                    ActiveEvents = activeEvents,
                    ResolvedEvents = resolvedEvents,
                    EventsBySeverity = eventsBySeverity,
                    StartDate = start,
                    EndDate = end
                };

                return Ok(ApiResponse<AlertStatsDto>.SuccessResult(stats));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting alert stats for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<AlertStatsDto>.ErrorResult("Internal server error"));
            }
        }

        #region Private Methods

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                            User.FindFirst("sub")?.Value;
            return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException("User ID not found in token"));
        }

        private async Task<AlertTestResult> ExecuteAlertRuleTest(AlertRule rule)
        {
            var result = new AlertTestResult
            {
                RuleId = rule.Id,
                RuleName = rule.Name,
                ExecutedAt = DateTime.UtcNow
            };

            try
            {
                // Simple query execution - this is a basic implementation
                // In a real scenario, you'd have a more sophisticated query engine
                var query = _context.Logs
                    .Where(l => l.UserId == rule.UserId);

                if (!string.IsNullOrEmpty(rule.Query))
                {
                    // Parse and apply the query - simplified version
                    // You could implement a more advanced query parser here
                    if (rule.Query.Contains("level:ERROR"))
                    {
                        query = query.Where(l => l.Level == LogLevel.ERROR);
                    }
                    else if (rule.Query.Contains("level:WARN"))
                    {
                        query = query.Where(l => l.Level == LogLevel.WARN);
                    }
                }

                // Get logs from the last hour for testing
                var testPeriod = DateTime.UtcNow.AddHours(-1);
                var matchingLogs = await query
                    .Where(l => l.Timestamp >= testPeriod)
                    .CountAsync();

                result.MatchCount = matchingLogs;
                result.Success = true;
                result.Message = $"Found {matchingLogs} matching logs in the last hour";
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Error = ex.Message;
                result.Message = "Error executing alert rule test";
            }

            return result;
        }

        #endregion
    }

    #region DTOs

    public class CreateAlertRuleDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Query { get; set; }
        public AlertSeverity? Severity { get; set; }
        public int? ThrottleSeconds { get; set; }
    }

    public class UpdateAlertRuleDto
    {
        public string? Name { get; set; }
        public string? Query { get; set; }
        public AlertSeverity? Severity { get; set; }
        public bool? Enabled { get; set; }
        public int? ThrottleSeconds { get; set; }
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
        public string RuleName { get; set; } = string.Empty;
        public Guid? EndpointId { get; set; }
        public string? EndpointUrl { get; set; }
        public DateTime OccurredAt { get; set; }
        public AlertStatus Status { get; set; }
        public string? Message { get; set; }
        public string? Payload { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public AlertSeverity Severity { get; set; }
    }

    public class AlertTestResult
    {
        public Guid RuleId { get; set; }
        public string RuleName { get; set; } = string.Empty;
        public DateTime ExecutedAt { get; set; }
        public bool Success { get; set; }
        public int MatchCount { get; set; }
        public string? Message { get; set; }
        public string? Error { get; set; }
    }

    public class AlertStatsDto
    {
        public int TotalRules { get; set; }
        public int EnabledRules { get; set; }
        public int TotalEvents { get; set; }
        public int ActiveEvents { get; set; }
        public int ResolvedEvents { get; set; }
        public List<AlertSeverityCount> EventsBySeverity { get; set; } = new();
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
    }

    public class AlertSeverityCount
    {
        public AlertSeverity Severity { get; set; }
        public int Count { get; set; }
    }

    #endregion
}