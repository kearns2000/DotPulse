using DotPulse.Abstractions.Configuration;
using DotPulse.Abstractions.Diagnostics;
using DotPulse.Diagnostics.Rules;
using Microsoft.Extensions.DependencyInjection;

namespace DotPulse.Diagnostics;

/// <summary>Dependency injection registration for diagnostics services.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDotPulseDiagnostics(this IServiceCollection services)
    {
        services.AddSingleton<IDiagnosticEngine, DiagnosticEngine>();
        services.AddSingleton<IDiagnosticRule, ThreadPoolStarvationRule>();
        services.AddSingleton<IDiagnosticRule, AllocationPressureRule>();
        services.AddSingleton<IDiagnosticRule, MemoryRetentionRule>();
        services.AddSingleton<IDiagnosticRule, ExceptionStormRule>();
        services.AddSingleton<IDiagnosticRule, GcPressureRule>();
        services.AddSingleton<IDiagnosticRule, LockContentionRule>();
        services.AddSingleton<IDiagnosticRule, IdleProcessRule>();
        services.AddSingleton<IDiagnosticRule, ProcessMemoryGrowthRule>();
        services.AddSingleton<IConfigurationLoader, JsonConfigurationLoader>();
        services.AddSingleton(new DiagnosticConfiguration());
        return services;
    }
}
