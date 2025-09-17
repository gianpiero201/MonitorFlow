using System.ComponentModel.DataAnnotations;

namespace MonitorFlow.Api.Domain.Enums
{
    public enum LogLevel
    {
        DEBUG,
        INFO,
        WARN,
        ERROR
    }

    public enum AlertSeverity
    {
        info,
        warning,
        critical
    }

    public enum AlertStatus
    {
        active,
        resolved
    }

    public enum EndpointStatus
    {
        up,
        down,
        unknown
    }
}