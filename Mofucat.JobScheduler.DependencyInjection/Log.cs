namespace Mofucat.JobScheduler.DependencyInjection;

using Microsoft.Extensions.Logging;

internal static partial class Log
{
    // Scheduler

    [LoggerMessage(Level = LogLevel.Information, Message = "Scheduler started.")]
    public static partial void InfoSchedulerStarted(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scheduler stopped.")]
    public static partial void InfoSchedulerStopped(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scheduler stop timeout.")]
    public static partial void WarnSchedulerStopTimeout(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scheduler job has no next execution. jobName=[{jobName}], expression=[{expression}]")]
    public static partial void WarnSchedulerJobNoNextExecution(this ILogger logger, string jobName, string expression);

    [LoggerMessage(Level = LogLevel.Error, Message = "Scheduler job failed. jobName=[{jobName}]")]
    public static partial void ErrorSchedulerJobFailed(this ILogger logger, Exception exception, string? jobName);
}
