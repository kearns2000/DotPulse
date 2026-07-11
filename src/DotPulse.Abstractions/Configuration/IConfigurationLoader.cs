using DotPulse.Abstractions.Diagnostics;

namespace DotPulse.Abstractions.Configuration;

/// <summary>Loads diagnostic configuration from JSON files.</summary>
public interface IConfigurationLoader
{
    DiagnosticConfiguration Load(string? configPath);
}
