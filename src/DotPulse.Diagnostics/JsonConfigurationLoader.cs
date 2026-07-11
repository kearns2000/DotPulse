using System.Text.Json;
using DotPulse.Abstractions.Configuration;
using DotPulse.Abstractions.Diagnostics;

namespace DotPulse.Diagnostics;

/// <summary>Loads diagnostic configuration from a JSON file.</summary>
public sealed class JsonConfigurationLoader : IConfigurationLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public DiagnosticConfiguration Load(string? configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath))
        {
            return new DiagnosticConfiguration();
        }

        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException($"Configuration file not found: {configPath}");
        }

        var json = File.ReadAllText(configPath);
        var root = JsonSerializer.Deserialize<ConfigRoot>(json, Options)
            ?? throw new InvalidOperationException($"Failed to parse configuration file: {configPath}");

        return root.Diagnostics ?? new DiagnosticConfiguration();
    }

    private sealed class ConfigRoot
    {
        public DiagnosticConfiguration? Diagnostics { get; init; }
    }
}
