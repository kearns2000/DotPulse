namespace DotPulse.Abstractions.Diagnostics;

/// <summary>A single diagnostic rule that evaluates metric trends.</summary>
public interface IDiagnosticRule
{
    string Code { get; }

    DiagnosticFinding? Evaluate(DiagnosticContext context);
}
