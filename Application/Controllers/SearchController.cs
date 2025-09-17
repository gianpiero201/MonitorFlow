using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MonitorFlow.Api.Data;
using MonitorFlow.Api.DTOs.Common;
using MonitorFlow.Api.Domain.Enums;
using System.Security.Claims;
using System.Text.Json;
using LogLevel = MonitorFlow.Api.Domain.Enums.LogLevel;

namespace MonitorFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SearchController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<SearchController> _logger;

        public SearchController(ApplicationDbContext context, ILogger<SearchController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Busca avançada em logs com múltiplos filtros
        /// </summary>
        [HttpPost("logs")]
        public async Task<ActionResult<ApiResponse<SearchResultDto>>> SearchLogs([FromBody] LogSearchRequest request)
        {
            try
            {
                var userId = GetCurrentUserId();

                var query = _context.Logs
                    .Where(l => l.UserId == userId)
                    .Include(l => l.Endpoint)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(request.Query))
                {
                    query = query.Where(l => 
                        (l.Message != null && l.Message.Contains(request.Query)) ||
                        (l.Service != null && l.Service.Contains(request.Query)) ||
                        (l.Source != null && l.Source.Contains(request.Query)) ||
                        l.Meta.Contains(request.Query));
                }

                if (request.Levels != null && request.Levels.Any())
                {
                    query = query.Where(l => request.Levels.Contains(l.Level));
                }

                if (request.Services != null && request.Services.Any())
                {
                    query = query.Where(l => l.Service != null && request.Services.Contains(l.Service));
                }

                if (request.Sources != null && request.Sources.Any())
                {
                    query = query.Where(l => l.Source != null && request.Sources.Contains(l.Source));
                }

                if (request.EndpointIds != null && request.EndpointIds.Any())
                {
                    query = query.Where(l => l.EndpointId != null && request.EndpointIds.Contains(l.EndpointId.Value));
                }

                if (request.StartDate.HasValue)
                {
                    query = query.Where(l => l.Timestamp >= request.StartDate.Value);
                }

                if (request.EndDate.HasValue)
                {
                    query = query.Where(l => l.Timestamp <= request.EndDate.Value);
                }

                // Apply metadata filters
                if (request.MetadataFilters != null && request.MetadataFilters.Any())
                {
                    foreach (var filter in request.MetadataFilters)
                    {
                        query = query.Where(l => l.Meta.Contains($"\"{filter.Key}\":\"{filter.Value}\"") ||
                                               l.Meta.Contains($"\"{filter.Key}\":{filter.Value}"));
                    }
                }

                // Get total count before pagination
                var totalCount = await query.CountAsync();

                // Apply sorting
                switch (request.SortBy?.ToLower())
                {
                    case "level":
                        query = request.SortDirection?.ToLower() == "asc" ? 
                            query.OrderBy(l => l.Level) : query.OrderByDescending(l => l.Level);
                        break;
                    case "service":
                        query = request.SortDirection?.ToLower() == "asc" ? 
                            query.OrderBy(l => l.Service) : query.OrderByDescending(l => l.Service);
                        break;
                    case "timestamp":
                    default:
                        query = request.SortDirection?.ToLower() == "asc" ? 
                            query.OrderBy(l => l.Timestamp) : query.OrderByDescending(l => l.Timestamp);
                        break;
                }

                // Apply pagination
                var logs = await query
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .Select(l => new LogSearchResult
                    {
                        Id = l.Id,
                        Timestamp = l.Timestamp,
                        Level = l.Level,
                        Service = l.Service,
                        Message = l.Message,
                        Source = l.Source,
                        Meta = l.Meta,
                        EndpointId = l.EndpointId,
                        EndpointUrl = l.Endpoint != null ? l.Endpoint.Url : null,
                        Relevance = CalculateRelevance(l, request.Query)
                    })
                    .ToListAsync();

                var totalPages = (int)Math.Ceiling((double)totalCount / request.PageSize);

                var result = new SearchResultDto
                {
                    Logs = logs,
                    TotalCount = totalCount,
                    Page = request.Page,
                    PageSize = request.PageSize,
                    TotalPages = totalPages,
                    Query = request.Query,
                    ExecutionTimeMs = 0, // You can measure this if needed
                    Filters = request
                };

                return Ok(ApiResponse<SearchResultDto>.SuccessResult(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching logs for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<SearchResultDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Busca em endpoints
        /// </summary>
        [HttpPost("endpoints")]
        public async Task<ActionResult<ApiResponse<EndpointSearchResultDto>>> SearchEndpoints([FromBody] EndpointSearchRequest request)
        {
            try
            {
                var userId = GetCurrentUserId();

                var query = _context.Endpoints
                    .Where(e => e.UserId == userId)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(request.Query))
                {
                    query = query.Where(e => 
                        e.Url.Contains(request.Query) ||
                        (e.WebhookUrl != null && e.WebhookUrl.Contains(request.Query)));
                }

                if (request.Statuses != null && request.Statuses.Any())
                {
                    query = query.Where(e => request.Statuses.Contains(e.LastStatus));
                }

                if (request.Methods != null && request.Methods.Any())
                {
                    query = query.Where(e => request.Methods.Contains(e.Method));
                }

                if (request.Enabled.HasValue)
                {
                    query = query.Where(e => e.Enabled == request.Enabled.Value);
                }

                if (request.MinInterval.HasValue)
                {
                    query = query.Where(e => e.IntervalSec >= request.MinInterval.Value);
                }

                if (request.MaxInterval.HasValue)
                {
                    query = query.Where(e => e.IntervalSec <= request.MaxInterval.Value);
                }

                var totalCount = await query.CountAsync();

                // Apply sorting
                switch (request.SortBy?.ToLower())
                {
                    case "url":
                        query = request.SortDirection?.ToLower() == "asc" ? 
                            query.OrderBy(e => e.Url) : query.OrderByDescending(e => e.Url);
                        break;
                    case "status":
                        query = request.SortDirection?.ToLower() == "asc" ? 
                            query.OrderBy(e => e.LastStatus) : query.OrderByDescending(e => e.LastStatus);
                        break;
                    case "lastchecked":
                        query = request.SortDirection?.ToLower() == "asc" ? 
                            query.OrderBy(e => e.LastCheckedAt) : query.OrderByDescending(e => e.LastCheckedAt);
                        break;
                    case "created":
                    default:
                        query = request.SortDirection?.ToLower() == "asc" ? 
                            query.OrderBy(e => e.CreatedAt) : query.OrderByDescending(e => e.CreatedAt);
                        break;
                }

                var endpoints = await query
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .Select(e => new EndpointSearchResult
                    {
                        Id = e.Id,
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
                        UpdatedAt = e.UpdatedAt,
                        Relevance = CalculateEndpointRelevance(e, request.Query)
                    })
                    .ToListAsync();

                var totalPages = (int)Math.Ceiling((double)totalCount / request.PageSize);

                var result = new EndpointSearchResultDto
                {
                    Endpoints = endpoints,
                    TotalCount = totalCount,
                    Page = request.Page,
                    PageSize = request.PageSize,
                    TotalPages = totalPages,
                    Query = request.Query,
                    Filters = request
                };

                return Ok(ApiResponse<EndpointSearchResultDto>.SuccessResult(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching endpoints for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<EndpointSearchResultDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obter sugestões de busca baseadas no histórico do usuário
        /// </summary>
        [HttpGet("suggestions")]
        public async Task<ActionResult<ApiResponse<SearchSuggestionsDto>>> GetSearchSuggestions(
            [FromQuery] string type = "logs",
            [FromQuery] string? prefix = null)
        {
            try
            {
                var userId = GetCurrentUserId();
                var suggestions = new SearchSuggestionsDto();

                if (type.ToLower() == "logs")
                {
                    // Get unique services
                    var services = await _context.Logs
                        .Where(l => l.UserId == userId && l.Service != null)
                        .Select(l => l.Service!)
                        .Distinct()
                        .Where(s => string.IsNullOrEmpty(prefix) || s.Contains(prefix))
                        .Take(10)
                        .ToListAsync();

                    // Get unique sources
                    var sources = await _context.Logs
                        .Where(l => l.UserId == userId && l.Source != null)
                        .Select(l => l.Source!)
                        .Distinct()
                        .Where(s => string.IsNullOrEmpty(prefix) || s.Contains(prefix))
                        .Take(10)
                        .ToListAsync();

                    // Common log patterns
                    var commonPatterns = new List<string>
                    {
                        "level:ERROR",
                        "level:WARN", 
                        "level:INFO",
                        "status:500",
                        "status:404",
                        "timeout",
                        "connection refused",
                        "database",
                        "authentication",
                        "authorization"
                    };

                    if (!string.IsNullOrEmpty(prefix))
                    {
                        commonPatterns = commonPatterns
                            .Where(p => p.Contains(prefix, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                    }

                    suggestions.Services = services;
                    suggestions.Sources = sources;
                    suggestions.CommonPatterns = commonPatterns.Take(10).ToList();
                }
                else if (type.ToLower() == "endpoints")
                {
                    // Get unique domains
                    var domains = await _context.Endpoints
                        .Where(e => e.UserId == userId)
                        .Select(e => e.Url)
                        .ToListAsync();

                    var uniqueDomains = domains
                        .Select(url => {
                            try
                            {
                                var uri = new Uri(url);
                                return uri.Host;
                            }
                            catch
                            {
                                return null;
                            }
                        })
                        .Where(d => d != null && (string.IsNullOrEmpty(prefix) || d!.Contains(prefix)))
                        .Distinct()
                        .Take(10)
                        .ToList();

                    suggestions.Domains = uniqueDomains!;

                    // Common endpoint patterns
                    var endpointPatterns = new List<string>
                    {
                        "status:up",
                        "status:down",
                        "method:GET",
                        "method:POST",
                        "https://",
                        "http://",
                        "/api/",
                        "/health"
                    };

                    if (!string.IsNullOrEmpty(prefix))
                    {
                        endpointPatterns = endpointPatterns
                            .Where(p => p.Contains(prefix, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                    }

                    suggestions.CommonPatterns = endpointPatterns.Take(10).ToList();
                }

                return Ok(ApiResponse<SearchSuggestionsDto>.SuccessResult(suggestions));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting search suggestions for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<SearchSuggestionsDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Salvar uma consulta de busca para reutilização
        /// </summary>
        [HttpPost("saved-queries")]
        public async Task<ActionResult<ApiResponse<SavedQueryDto>>> SaveQuery([FromBody] SaveQueryRequest request)
        {
            try
            {
                var userId = GetCurrentUserId();

                var savedQuery = new MonitorFlow.Api.Domain.Entities.SavedQuery(
                    userId,
                    request.Name,
                    request.Query ?? "",
                    JsonSerializer.Serialize(request.Filters)
                );

                _context.SavedQueries.Add(savedQuery);
                await _context.SaveChangesAsync();

                var result = new SavedQueryDto
                {
                    Id = savedQuery.Id,
                    Name = savedQuery.Name,
                    Query = savedQuery.Query,
                    Filters = savedQuery.Filters,
                    CreatedAt = savedQuery.CreatedAt,
                    UpdatedAt = savedQuery.UpdatedAt
                };

                return CreatedAtAction(
                    nameof(GetSavedQuery),
                    new { id = savedQuery.Id },
                    ApiResponse<SavedQueryDto>.SuccessResult(result, "Query saved successfully")
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving query for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<SavedQueryDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obter consultas salvas do usuário
        /// </summary>
        [HttpGet("saved-queries")]
        public async Task<ActionResult<ApiResponse<List<SavedQueryDto>>>> GetSavedQueries()
        {
            try
            {
                var userId = GetCurrentUserId();

                var queries = await _context.SavedQueries
                    .Where(q => q.UserId == userId)
                    .OrderByDescending(q => q.UpdatedAt)
                    .Select(q => new SavedQueryDto
                    {
                        Id = q.Id,
                        Name = q.Name,
                        Query = q.Query,
                        Filters = q.Filters,
                        CreatedAt = q.CreatedAt,
                        UpdatedAt = q.UpdatedAt
                    })
                    .ToListAsync();

                return Ok(ApiResponse<List<SavedQueryDto>>.SuccessResult(queries));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting saved queries for user {UserId}", GetCurrentUserId());
                return StatusCode(500, ApiResponse<List<SavedQueryDto>>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Obter uma consulta salva específica
        /// </summary>
        [HttpGet("saved-queries/{id}")]
        public async Task<ActionResult<ApiResponse<SavedQueryDto>>> GetSavedQuery(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var query = await _context.SavedQueries
                    .FirstOrDefaultAsync(q => q.Id == id && q.UserId == userId);

                if (query == null)
                {
                    return NotFound(ApiResponse<SavedQueryDto>.ErrorResult("Saved query not found"));
                }

                var result = new SavedQueryDto
                {
                    Id = query.Id,
                    Name = query.Name,
                    Query = query.Query,
                    Filters = query.Filters,
                    CreatedAt = query.CreatedAt,
                    UpdatedAt = query.UpdatedAt
                };

                return Ok(ApiResponse<SavedQueryDto>.SuccessResult(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting saved query {QueryId}", id);
                return StatusCode(500, ApiResponse<SavedQueryDto>.ErrorResult("Internal server error"));
            }
        }

        /// <summary>
        /// Deletar uma consulta salva
        /// </summary>
        [HttpDelete("saved-queries/{id}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteSavedQuery(Guid id)
        {
            try
            {
                var userId = GetCurrentUserId();

                var query = await _context.SavedQueries
                    .FirstOrDefaultAsync(q => q.Id == id && q.UserId == userId);

                if (query == null)
                {
                    return NotFound(ApiResponse<object>.ErrorResult("Saved query not found"));
                }

                _context.SavedQueries.Remove(query);
                await _context.SaveChangesAsync();

                return Ok(ApiResponse<object>.SuccessResult(null, "Saved query deleted successfully"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting saved query {QueryId}", id);
                return StatusCode(500, ApiResponse<object>.ErrorResult("Internal server error"));
            }
        }

        #region Private Methods

        private Guid GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                            User.FindFirst("sub")?.Value;
            return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException("User ID not found in token"));
        }

        private double CalculateRelevance(MonitorFlow.Api.Domain.Entities.LogEntry log, string? query)
        {
            if (string.IsNullOrEmpty(query))
                return 1.0;

            double relevance = 0.0;
            var queryLower = query.ToLower();

            // Message relevance (highest weight)
            if (!string.IsNullOrEmpty(log.Message) && log.Message.ToLower().Contains(queryLower))
                relevance += 2.0;

            // Service relevance
            if (!string.IsNullOrEmpty(log.Service) && log.Service.ToLower().Contains(queryLower))
                relevance += 1.5;

            // Source relevance
            if (!string.IsNullOrEmpty(log.Source) && log.Source.ToLower().Contains(queryLower))
                relevance += 1.0;

            // Meta relevance
            if (log.Meta.ToLower().Contains(queryLower))
                relevance += 0.5;

            return relevance;
        }

        private double CalculateEndpointRelevance(MonitorFlow.Api.Domain.Entities.Endpoint endpoint, string? query)
        {
            if (string.IsNullOrEmpty(query))
                return 1.0;

            double relevance = 0.0;
            var queryLower = query.ToLower();

            // URL relevance (highest weight)
            if (endpoint.Url.ToLower().Contains(queryLower))
                relevance += 2.0;

            // Method relevance
            if (endpoint.Method.ToLower().Contains(queryLower))
                relevance += 1.0;

            // Webhook URL relevance
            if (!string.IsNullOrEmpty(endpoint.WebhookUrl) && endpoint.WebhookUrl.ToLower().Contains(queryLower))
                relevance += 1.0;

            return relevance;
        }

        #endregion
    }

    #region DTOs

    public class LogSearchRequest
    {
        public string? Query { get; set; }
        public List<LogLevel>? Levels { get; set; }
        public List<string>? Services { get; set; }
        public List<string>? Sources { get; set; }
        public List<Guid>? EndpointIds { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public Dictionary<string, string>? MetadataFilters { get; set; }
        public string? SortBy { get; set; } = "timestamp";
        public string? SortDirection { get; set; } = "desc";
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class EndpointSearchRequest
    {
        public string? Query { get; set; }
        public List<EndpointStatus>? Statuses { get; set; }
        public List<string>? Methods { get; set; }
        public bool? Enabled { get; set; }
        public int? MinInterval { get; set; }
        public int? MaxInterval { get; set; }
        public string? SortBy { get; set; } = "created";
        public string? SortDirection { get; set; } = "desc";
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class SearchResultDto
    {
        public List<LogSearchResult> Logs { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public string? Query { get; set; }
        public double ExecutionTimeMs { get; set; }
        public LogSearchRequest Filters { get; set; } = new();
    }

    public class LogSearchResult
    {
        public long Id { get; set; }
        public DateTime Timestamp { get; set; }
        public LogLevel Level { get; set; }
        public string? Service { get; set; }
        public string? Message { get; set; }
        public string? Source { get; set; }
        public string Meta { get; set; } = string.Empty;
        public Guid? EndpointId { get; set; }
        public string? EndpointUrl { get; set; }
        public double Relevance { get; set; }
    }

    public class EndpointSearchResultDto
    {
        public List<EndpointSearchResult> Endpoints { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public string? Query { get; set; }
        public EndpointSearchRequest Filters { get; set; } = new();
    }

    public class EndpointSearchResult
    {
        public Guid Id { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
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
        public double Relevance { get; set; }
    }

    public class SearchSuggestionsDto
    {
        public List<string> Services { get; set; } = new();
        public List<string> Sources { get; set; } = new();
        public List<string> Domains { get; set; } = new();
        public List<string> CommonPatterns { get; set; } = new();
    }

    public class SaveQueryRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Query { get; set; }
        public object? Filters { get; set; }
    }

    public class SavedQueryDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Query { get; set; } = string.Empty;
        public string Filters { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    #endregion
}