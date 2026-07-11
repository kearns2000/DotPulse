using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Detects exception storms when exception rate exceeds thresholds.</summary>
public sealed class ExceptionStormRule : IDiagnosticRule
{
    public string Code => "DOTPULSE004";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.ExceptionStorm;
        if (!config.Enabled || !RuleHelpers.HasMetric(context, MetricKind.ExceptionRate))
        {
            return null;
        }

        var exceptionRate = RuleHelpers.GetValue(context, MetricKind.ExceptionRate);
        var trend = context.Trends[MetricKind.ExceptionRate];

        var exceedsThreshold = exceptionRate >= config.ExceptionsPerMinute;
        var sharpIncrease = trend.PercentageChange >= config.PercentageIncreaseThreshold;

        if (!exceedsThreshold && !sharpIncrease)
        {
            return null;
        }

        var severity = exceptionRate >= config.ExceptionsPerMinute * 2
            ? DiagnosticSeverity.Critical
            : DiagnosticSeverity.Warning;

        return new DiagnosticFinding(
            Code,
            severity,
            "Exception storm detected",
            $"Exception rate is {exceptionRate:F0}/min (threshold: {config.ExceptionsPerMinute}/min). " +
            $"Rate changed by {trend.PercentageChange:F0}% compared to the previous window.",
            [
                new MetricEvidence(MetricKind.ExceptionRate, exceptionRate, config.ExceptionsPerMinute,
                    "Exception rate exceeds threshold"),
            ],
            [
                new SuggestedAction("Check application logs", null,
                    "Review recent log entries for exception types and stack traces."),
                new SuggestedAction("Capture an event trace", "dotnet-trace collect --providers Microsoft-DotNETCore-SampleProfiler",
                    "Collect a trace during the exception storm."),
                new SuggestedAction("Review recent deployments", null,
                    "Check if a recent change introduced the exception pattern.")
            ]);
    }
}
