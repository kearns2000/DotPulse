namespace DotPulse.Abstractions.Diagnostics;

/// <summary>A diagnostic finding produced by the rule engine.</summary>
public sealed record DiagnosticFinding(
    string Code,
    DiagnosticSeverity Severity,
    string Summary,
    string Explanation,
    IReadOnlyList<MetricEvidence> Evidence,
    IReadOnlyList<SuggestedAction> SuggestedActions);
