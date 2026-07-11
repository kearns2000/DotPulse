namespace DotPulse.Abstractions.Diagnostics;

/// <summary>Evaluates all registered diagnostic rules against current metrics.</summary>
public interface IDiagnosticEngine
{
    IReadOnlyList<DiagnosticFinding> Evaluate(DiagnosticContext context);
}
