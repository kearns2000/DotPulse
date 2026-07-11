namespace DotPulse.Abstractions.Diagnostics;

/// <summary>Suggested investigation action for a diagnostic finding.</summary>
public sealed record SuggestedAction(
    string Title,
    string? Command,
    string Explanation);
