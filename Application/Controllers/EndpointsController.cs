using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MonitorFlow.Api.Data;
using MonitorFlow.Api.Domain.Entities;
using MonitorFlow.Api.DTOs.Common;
using MonitorFlow.Api.DTOs.Endpoints;
using MonitorFlow.Api.Domain.Enums;
using System.Security.Claims;
using System.Net.NetworkInformation;
using System.Diagnostics;
using Endpoint = MonitorFlow.Api.Domain.Entities.Endpoint;
using LogLevel = MonitorFlow.Api.Domain.Enums.LogLevel;

namespace MonitorFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class EndpointsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<EndpointsController> _logger;
        private readonly HttpClient _httpClient;

        public EndpointsController(
            ApplicationDbContext context, 
            ILogger<EndpointsController> logger,
            HttpClient httpClient)
        {
            _context = context;
            _logger = logger;
            _httpClient = httpClient;
        }

        /// <summary>
        /// Obtém todos os endpoints do usuário com paginação e filtros
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ApiResponse<PaginatedResponse<EndpointDto>>>> GetEndpoints(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] string? status = null,
            [FromQuery] bool? enabled = null,
            [FromQuery] string? search = null)
        {
            try
            {
                var userId = GetCurrentUserId();

                var query = _context.Endpoints
                    .Where(e => e.UserId == userId)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(status) && Enum.TryParse<EndpointStatus>(status, out var statusEnum))
                    query = query.Where(e => e.LastStatus == statusEnum);

                if (enabled.HasValue)
                    query = query.Where(e => e.Enabled == enabled.Value);

                if (!string.IsNullOrEmpty(search))
                    query = query.Where(e => e.Url.Contains(search));

                var totalCount = await query.CountAsync();

                var endpoints = await query
                    .OrderByDescending(e => e.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(e => new EndpointDto
                    {
                        Id = e.Id,
                        UserId = e.UserId,
                        Url = e.Url,
                        Method = e.Method,
                        IntervalSec = e.IntervalSec,
                        WebhookUrl = e.WebhookUrl,
                        Enabled = e.Enabled,
                        LastStatus = e.LastStatus,
                        LastStatusCode = e.LastStatusCode,
                        LastLatencyMs = e.LastLatencyMs,
                        LastCheckedAt = e.LastCheckedAt,
                        Error = e.Error,
                        CreatedAt = e.CreatedAt,
                        UpdatedAt = e.UpdatedAt
                    })
                    .ToListAsync();

                var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

                var result = new PaginatedResponse<EndpointDto>
                {
                    Items = endpoints,
                    Page = page,
                    PageSize = pageSize,
                    Total = totalCount,
                    TotalPages = totalPages
                };

                return Ok(ApiResponse<PaginatedResponse<EndpointDto>>.SuccessResult(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting endpoints for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<PaginatedResponse<EndpointDto>>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém um endpoint específico por ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<ApiResponse<EndpointDto>>> GetEndpoint(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var endpoint = await _context.Endpoints
                    .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

                if (endpoint == null)
                {
                    return NotFound(ApiResponse<EndpointDto>.ErrorResult("Endpoint not found"));
                }

                var endpointDto = new EndpointDto
                {
                    Id = endpoint.Id,
                    UserId = endpoint.UserId,
                    Url = endpoint.Url,
                    Method = endpoint.Method,
                    IntervalSec = endpoint.IntervalSec,
                    WebhookUrl = endpoint.WebhookUrl,
                    Enabled = endpoint.Enabled,
                    LastStatus = endpoint.LastStatus,
                    LastStatusCode = endpoint.LastStatusCode,
                    LastLatencyMs = endpoint.LastLatencyMs,
                    LastCheckedAt = endpoint.LastCheckedAt,
                    Error = endpoint.Error,
                    CreatedAt = endpoint.CreatedAt,
                    UpdatedAt = endpoint.UpdatedAt
                };

                return Ok(ApiResponse<EndpointDto>.SuccessResult(endpointDto));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting endpoint {EndpointId}", id);
                return StatusCode(500, ApiResponse<EndpointDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Cria um novo endpoint para monitoramento
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<ApiResponse<EndpointDto>>> CreateEndpoint([FromBody] CreateEndpointDto createDto)
        {
            try
            {
                var userId = GetCurrentUserId();

                // Validate URL
                if (!Uri.TryCreate(createDto.Url, UriKind.Absolute, out var uri))
                {
                    return BadRequest(ApiResponse<EndpointDto>.ErrorResult("Invalid URL format"));
                }

                var endpoint = new Endpoint(
                    userId,
                    createDto.Url,
                    createDto.Method ?? "GET",
                    createDto.IntervalSec ?? 60,
                    createDto.WebhookUrl
                );

                _context.Endpoints.Add(endpoint);
                await _context.SaveChangesAsync();

                var endpointDto = new EndpointDto
                {
                    Id = endpoint.Id,
                    UserId = endpoint.UserId,
                    Url = endpoint.Url,
                    Method = endpoint.Method,
                    IntervalSec = endpoint.IntervalSec,
                    WebhookUrl = endpoint.WebhookUrl,
                    Enabled = endpoint.Enabled,
                    LastStatus = endpoint.LastStatus,
                    LastStatusCode = endpoint.LastStatusCode,
                    LastLatencyMs = endpoint.LastLatencyMs,
                    LastCheckedAt = endpoint.LastCheckedAt,
                    Error = endpoint.Error,
                    CreatedAt = endpoint.CreatedAt,
                    UpdatedAt = endpoint.UpdatedAt
                };

                // Log the creation
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.INFO,
                    $"Endpoint created: {createDto.Url}",
                    "EndpointService",
                    "System",
                    endpoint.Id,
                    $"{{\"method\":\"{createDto.Method}\",\"interval\":{createDto.IntervalSec}}}"
                );
                _context.Logs.Add(logEntry);
                await _context.SaveChangesAsync();

                return CreatedAtAction(
                    nameof(GetEndpoint), 
                    new { id = endpoint.Id }, 
                    ApiResponse<EndpointDto>.SuccessResult(endpointDto, "Endpoint created successfully")
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating endpoint for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<EndpointDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Atualiza um endpoint existente
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult<ApiResponse<EndpointDto>>> UpdateEndpoint(Guid id, [FromBody] UpdateEndpointDto updateDto)
        {
            try
            {
                var userId = GetCurrentUserId();

                var endpoint = await _context.Endpoints
                    .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

                if (endpoint == null)
                {
                    return NotFound(ApiResponse<EndpointDto>.ErrorResult("Endpoint not found"));
                }

                // Validate URL if provided
                if (!string.IsNullOrEmpty(updateDto.Url) && !Uri.TryCreate(updateDto.Url, UriKind.Absolute, out var uri))
                {
                    return BadRequest(ApiResponse<EndpointDto>.ErrorResult("Invalid URL format"));
                }

                endpoint.UpdateEndpoint(
                    updateDto.Url ?? endpoint.Url,
                    updateDto.Method ?? endpoint.Method,
                    updateDto.IntervalSec ?? endpoint.IntervalSec,
                    updateDto.WebhookUrl,
                    updateDto.Enabled ?? endpoint.Enabled
                );

                await _context.SaveChangesAsync();

                var endpointDto = new EndpointDto
                {
                    Id = endpoint.Id,
                    UserId = endpoint.UserId,
                    Url = endpoint.Url,
                    Method = endpoint.Method,
                    IntervalSec = endpoint.IntervalSec,
                    WebhookUrl = endpoint.WebhookUrl,
                    Enabled = endpoint.Enabled,
                    LastStatus = endpoint.LastStatus,
                    LastStatusCode = endpoint.LastStatusCode,
                    LastLatencyMs = endpoint.LastLatencyMs,
                    LastCheckedAt = endpoint.LastCheckedAt,
                    Error = endpoint.Error,
                    CreatedAt = endpoint.CreatedAt,
                    UpdatedAt = endpoint.UpdatedAt
                };

                // Log the update
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.INFO,
                    $"Endpoint updated: {endpoint.Url}",
                    "EndpointService",
                    "System",
                    endpoint.Id,
                    $"{{\"enabled\":{endpoint.Enabled}}}"
                );
                _context.Logs.Add(logEntry);
                await _context.SaveChangesAsync();

                return Ok(ApiResponse<EndpointDto>.SuccessResult(endpointDto, "Endpoint updated successfully"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating endpoint {EndpointId}", id);
                return StatusCode(500, ApiResponse<EndpointDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Remove um endpoint
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteEndpoint(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var endpoint = await _context.Endpoints
                    .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

                if (endpoint == null)
                {
                    return NotFound(ApiResponse<object>.ErrorResult("Endpoint not found"));
                }

                // Log the deletion before removing
                var logEntry = new LogEntry(
                    userId,
                    LogLevel.WARN,
                    $"Endpoint deleted: {endpoint.Url}",
                    "EndpointService",
                    "System",
                    endpoint.Id
                );
                _context.Logs.Add(logEntry);

                _context.Endpoints.Remove(endpoint);
                await _context.SaveChangesAsync();

                return Ok(ApiResponse<object>.SuccessResult(null, "Endpoint deleted successfully"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting endpoint {EndpointId}", id);
                return StatusCode(500, ApiResponse<object>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Executa uma verificação manual de um endpoint
        /// </summary>
        [HttpPost("{id}/check")]
        public async Task<ActionResult<ApiResponse<EndpointCheckResult>>> CheckEndpoint(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var endpoint = await _context.Endpoints
                    .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

                if (endpoint == null)
                {
                    return NotFound(ApiResponse<EndpointCheckResult>.ErrorResult("Endpoint not found"));
                }

                var result = await PerformHealthCheck(endpoint);

                // Update endpoint status
                endpoint.UpdateStatus(
                    result.Status,
                    result.StatusCode,
                    result.ResponseTimeMs,
                    result.Error
                );

                // Log the check
                var logLevel = result.Status == EndpointStatus.up ? LogLevel.INFO : LogLevel.ERROR;
                var logEntry = new LogEntry(
                    userId,
                    logLevel,
                    $"Endpoint check: {endpoint.Url} - Status: {result.Status}",
                    "EndpointService",
                    "HealthCheck",
                    endpoint.Id,
                    $"{{\"statusCode\":{result.StatusCode},\"responseTime\":{result.ResponseTimeMs},\"status\":\"{result.Status}\"}}"
                );
                _context.Logs.Add(logEntry);

                await _context.SaveChangesAsync();

                return Ok(ApiResponse<EndpointCheckResult>.SuccessResult(result, "Endpoint check completed"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking endpoint {EndpointId}", id);
                return StatusCode(500, ApiResponse<EndpointCheckResult>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obtém estatísticas de um endpoint
        /// </summary>
        [HttpGet("{id}/stats")]
        public async Task<ActionResult<ApiResponse<EndpointStatsDto>>> GetEndpointStats(
            Guid id,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var userId = GetCurrentUserId();

                var endpoint = await _context.Endpoints
                    .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

                if (endpoint == null)
                {
                    return NotFound(ApiResponse<EndpointStatsDto>.ErrorResult("Endpoint not found"));
                }

                var start = startDate ?? DateTime.UtcNow.AddDays(-7);
                var end = endDate ?? DateTime.UtcNow;

                // Get logs for this endpoint in the date range
                var logs = await _context.Logs
                    .Where(l => l.EndpointId == id && 
                               l.Timestamp >= start && 
                               l.Timestamp <= end)
                    .OrderByDescending(l => l.Timestamp)
                    .ToListAsync();

                var totalChecks = logs.Count;
                var upChecks = logs.Count(l => l.Meta.Contains("\"status\":\"up\""));
                var downChecks = logs.Count(l => l.Meta.Contains("\"status\":\"down\""));

                var stats = new EndpointStatsDto
                {
                    EndpointId = id,
                    TotalChecks = totalChecks,
                    UpChecks = upChecks,
                    DownChecks = downChecks,
                    UptimePercentage = totalChecks > 0 ? (double)upChecks / totalChecks * 100 : 0,
                    AverageResponseTime = CalculateAverageResponseTime(logs),
                    StartDate = start,
                    EndDate = end
                };

                return Ok(ApiResponse<EndpointStatsDto>.SuccessResult(stats));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting stats for endpoint {EndpointId}", id);
                return StatusCode(500, ApiResponse<EndpointStatsDto>.ErrorResult("Internal server error"));
            }
        }

        #region Private Methods

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                            User.FindFirst("sub")?.Value;
            return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException("User ID not found in token"));
        }

        private async Task<EndpointCheckResult> PerformHealthCheck(Endpoint endpoint)
        {
            var result = new EndpointCheckResult();
            var stopwatch = Stopwatch.StartNew();

            try
            {
                _httpClient.Timeout = TimeSpan.FromSeconds(30);

                var request = new HttpRequestMessage(
                    new HttpMethod(endpoint.Method.ToUpper()),
                    endpoint.Url
                );

                var response = await _httpClient.SendAsync(request);
                stopwatch.Stop();

                result.StatusCode = (int)response.StatusCode;
                result.ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds;
                result.Status = response.IsSuccessStatusCode ? EndpointStatus.up : EndpointStatus.down;

                if (!response.IsSuccessStatusCode)
                {
                    result.Error = $"HTTP {result.StatusCode}: {response.ReasonPhrase}";
                }
            }
            catch (HttpRequestException ex)
            {
                stopwatch.Stop();
                result.Status = EndpointStatus.down;
                result.ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds;
                result.Error = ex.Message;
            }
            catch (TaskCanceledException ex)
            {
                stopwatch.Stop();
                result.Status = EndpointStatus.down;
                result.ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds;
                result.Error = ex.InnerException is TimeoutException ? "Request timeout" : "Request cancelled";
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result.Status = EndpointStatus.unknown;
                result.ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds;
                result.Error = ex.Message;
            }

            return result;
        }

        private double CalculateAverageResponseTime(List<LogEntry> logs)
        {
            var responseTimes = new List<int>();

            foreach (var log in logs)
            {
                try
                {
                    var meta = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(log.Meta);
                    if (meta != null && meta.ContainsKey("responseTime"))
                    {
                        if (int.TryParse(meta["responseTime"].ToString(), out var responseTime))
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

            return responseTimes.Count > 0 ? responseTimes.Average() : 0;
        }

        #endregion
    }

    #region DTOs

    public class CreateEndpointDto
    {
        public string Url { get; set; } = string.Empty;
        public string? Method { get; set; }
        public int? IntervalSec { get; set; }
        public string? WebhookUrl { get; set; }
    }

    public class UpdateEndpointDto
    {
        public string? Url { get; set; }
        public string? Method { get; set; }
        public int? IntervalSec { get; set; }
        public string? WebhookUrl { get; set; }
        public bool? Enabled { get; set; }
    }

    public class EndpointCheckResult
    {
        public EndpointStatus Status { get; set; }
        public int? StatusCode { get; set; }
        public int? ResponseTimeMs { get; set; }
        public string? Error { get; set; }
    }

    public class EndpointStatsDto
    {
        public Guid EndpointId { get; set; }
        public int TotalChecks { get; set; }
        public int UpChecks { get; set; }
        public int DownChecks { get; set; }
        public double UptimePercentage { get; set; }
        public double AverageResponseTime { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
    }

    #endregion
}