using DotPulse.Abstractions.Recording;
using Microsoft.Extensions.DependencyInjection;

namespace DotPulse.Recording;

/// <summary>Dependency injection registration for recording services.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDotPulseRecording(this IServiceCollection services)
    {
        services.AddSingleton<ISessionRecorder, SessionRecorder>();
        services.AddSingleton<ISessionReader, SessionReader>();
        services.AddSingleton<ISessionReplayer, SessionReplayer>();
        services.AddSingleton<IRecordingComparer, RecordingComparer>();
        return services;
    }
}
