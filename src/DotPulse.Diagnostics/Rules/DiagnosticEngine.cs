using DotPulse.Abstractions.Diagnostics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Evaluates all registered diagnostic rules.</summary>
public sealed class DiagnosticEngine(IEnumerable<IDiagnosticRule> rules) : IDiagnosticEngine
{
    public IReadOnlyList<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var findings = new List<DiagnosticFinding>();
        foreach (var rule in rules)
        {
            var finding = rule.Evaluate(context);
            if (finding is not null)
            {
                findings.Add(finding);
            }
        }

        return findings;
    }
}
