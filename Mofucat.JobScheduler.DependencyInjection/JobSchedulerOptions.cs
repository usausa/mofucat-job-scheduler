namespace Mofucat.JobScheduler.DependencyInjection;

using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

public sealed class JobSchedulerOptions
{
    private static readonly TimeSpan MaxTimeout = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    private readonly IServiceCollection services;

    private readonly SchedulerRegistry registry;

    internal JobSchedulerOptions(IServiceCollection services, SchedulerRegistry registry)
    {
        this.services = services;
        this.registry = registry;
    }

    public void UseJob<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>(string expression, string? name = null, MisfirePolicy misfirePolicy = MisfirePolicy.CatchUp, int maxCatchUp = 0, TimeZoneInfo? timeZone = null, ConcurrencyPolicy concurrencyPolicy = ConcurrencyPolicy.Allow, TimeSpan? timeout = null)
        where T : class, ISchedulerJob
    {
        ValidateRegistration(expression, name, maxCatchUp, timeout);

        var descriptor = FindDescriptor(typeof(T));
        ThrowIfScoped(descriptor);
        if (descriptor is null)
        {
            services.AddSingleton<T>();
        }

        registry.Jobs.Add(new JobRegistration(name, expression, ResolveJob<T>, misfirePolicy, maxCatchUp, timeZone, concurrencyPolicy, timeout));
    }

    private T ResolveJob<T>(IServiceProvider serviceProvider)
        where T : class, ISchedulerJob
    {
        ThrowIfScoped(FindDescriptor(typeof(T)));

        return serviceProvider.GetRequiredService<T>();
    }

    private ServiceDescriptor? FindDescriptor(Type jobType)
    {
        for (var i = services.Count - 1; i >= 0; i--)
        {
            var descriptor = services[i];
            if ((descriptor.ServiceType == jobType) && !descriptor.IsKeyedService)
            {
                return descriptor;
            }
        }

        return null;
    }

    private static void ThrowIfScoped(ServiceDescriptor? descriptor)
    {
        if (descriptor?.Lifetime == ServiceLifetime.Scoped)
        {
            throw new InvalidOperationException($"Job type is already registered as Scoped. UseJob<T>() resolves from the root provider; use UseScopedJob<T>() instead. type=[{descriptor.ServiceType}]");
        }
    }

    public void UseScopedJob<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>(string expression, string? name = null, MisfirePolicy misfirePolicy = MisfirePolicy.CatchUp, int maxCatchUp = 0, TimeZoneInfo? timeZone = null, ConcurrencyPolicy concurrencyPolicy = ConcurrencyPolicy.Allow, TimeSpan? timeout = null)
        where T : class, ISchedulerJob
    {
        ValidateRegistration(expression, name, maxCatchUp, timeout);

        services.TryAddScoped<T>();
        registry.Jobs.Add(new JobRegistration(name, expression, static serviceProvider => new ScopedJobAdapter(serviceProvider, typeof(T)), misfirePolicy, maxCatchUp, timeZone, concurrencyPolicy, timeout));
    }

    public void UseScopedJob(string expression, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type jobType, string? name = null, MisfirePolicy misfirePolicy = MisfirePolicy.CatchUp, int maxCatchUp = 0, TimeZoneInfo? timeZone = null, ConcurrencyPolicy concurrencyPolicy = ConcurrencyPolicy.Allow, TimeSpan? timeout = null)
    {
        ValidateRegistration(expression, name, maxCatchUp, timeout);

        if (!typeof(ISchedulerJob).IsAssignableFrom(jobType))
        {
            throw new ArgumentException($"Type does not implement ISchedulerJob. jobType=[{jobType}]", nameof(jobType));
        }

        services.TryAdd(ServiceDescriptor.Scoped(jobType, jobType));
        registry.Jobs.Add(new JobRegistration(name, expression, serviceProvider => new ScopedJobAdapter(serviceProvider, jobType), misfirePolicy, maxCatchUp, timeZone, concurrencyPolicy, timeout));
    }

    public void UseJob(string expression, ISchedulerJob job, string? name = null, MisfirePolicy misfirePolicy = MisfirePolicy.CatchUp, int maxCatchUp = 0, TimeZoneInfo? timeZone = null, ConcurrencyPolicy concurrencyPolicy = ConcurrencyPolicy.Allow, TimeSpan? timeout = null)
    {
        ValidateRegistration(expression, name, maxCatchUp, timeout);

        registry.Jobs.Add(new JobRegistration(name, expression, _ => job, misfirePolicy, maxCatchUp, timeZone, concurrencyPolicy, timeout));
    }

    public void UseJob(string expression, Func<IServiceProvider, ISchedulerJob> factory, string? name = null, MisfirePolicy misfirePolicy = MisfirePolicy.CatchUp, int maxCatchUp = 0, TimeZoneInfo? timeZone = null, ConcurrencyPolicy concurrencyPolicy = ConcurrencyPolicy.Allow, TimeSpan? timeout = null)
    {
        ValidateRegistration(expression, name, maxCatchUp, timeout);

        registry.Jobs.Add(new JobRegistration(name, expression, factory, misfirePolicy, maxCatchUp, timeZone, concurrencyPolicy, timeout));
    }

    private void ValidateRegistration(string expression, string? name, int maxCatchUp, TimeSpan? timeout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        _ = CronExpression.Parse(expression);
        ArgumentOutOfRangeException.ThrowIfNegative(maxCatchUp);
        if (timeout is { } value)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero, nameof(timeout));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxTimeout, nameof(timeout));
        }

        if ((name is not null) && registry.Jobs.Exists(registration => registration.Name == name))
        {
            throw new ArgumentException($"A job with the same name already exists. name=[{name}]", nameof(name));
        }
    }
}
