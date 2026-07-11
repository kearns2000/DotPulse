using DotPulse.Terminal.Pipeline;
using Microsoft.Extensions.DependencyInjection;

namespace DotPulse.Terminal;

/// <summary>Dependency injection registration for terminal services.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDotPulseTerminal(this IServiceCollection services)
    {
        services.AddSingleton<MetricPipeline>();
        services.AddTransient<TerminalDashboard>();
        return services;
    }
}
