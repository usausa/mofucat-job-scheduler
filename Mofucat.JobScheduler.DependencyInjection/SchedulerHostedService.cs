namespace Mofucat.JobScheduler.DependencyInjection;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class SchedulerHostedService : IHostedService
{
    private readonly ILogger<SchedulerHostedService> log;

    private readonly IServiceProvider serviceProvider;

    private readonly JobScheduler scheduler;

    private readonly SchedulerRegistry registry;

    private EventHandler<JobErrorEventArgs>? errorHandler;

    private bool registered;

    public SchedulerHostedService(ILogger<SchedulerHostedService> log, IServiceProvider serviceProvider, JobScheduler scheduler, SchedulerRegistry registry)
    {
        this.log = log;
        this.serviceProvider = serviceProvider;
        this.scheduler = scheduler;
        this.registry = registry;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!registered)
        {
            foreach (var registration in registry.Jobs)
            {
                scheduler.AddJob(registration.CronExpression, registration.Factory(serviceProvider), registration.Name, registration.MisfirePolicy, registration.MaxCatchUp, registration.TimeZone, registration.ConcurrencyPolicy, registration.Timeout);
            }

            registered = true;
        }

        if (errorHandler is null)
        {
            errorHandler = (_, arguments) => log.ErrorSchedulerJobFailed(arguments.Exception, arguments.JobName);
            scheduler.JobError += errorHandler;
        }

        await scheduler.StartAsync().ConfigureAwait(false);

        log.InfoSchedulerStarted();

        var handles = scheduler.JobHandles;
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var i = 0; i < handles.Count; i++)
        {
            var handle = handles[i];
            if ((handle.NextExecutionTime is null) && (handle.State != JobState.Paused))
            {
                log.WarnSchedulerJobNoNextExecution(handle.Name, handle.CronExpression);
            }
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var stopped = await scheduler.StopAsync(cancellationToken).ConfigureAwait(false);

        if (stopped)
        {
            if (errorHandler is not null)
            {
                scheduler.JobError -= errorHandler;
                errorHandler = null;
            }

            log.InfoSchedulerStopped();
        }
        else
        {
            log.WarnSchedulerStopTimeout();
        }
    }
}
