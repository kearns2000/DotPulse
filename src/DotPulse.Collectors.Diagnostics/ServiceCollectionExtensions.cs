using DotPulse.Abstractions.Collectors;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;
using DotPulse.Collectors.Diagnostics.Processes;
using Microsoft.Extensions.DependencyInjection;

namespace DotPulse.Collectors.Diagnostics;

/// <summary>Dependency injection registration for collector services.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDotPulseCollectors(this IServiceCollection services)
    {
        services.AddSingleton<IProcessLocator, ProcessLocator>();
        services.AddSingleton<IRuntimeMetricCollector, EventPipeMetricCollector>();
        return services;
    }
}
