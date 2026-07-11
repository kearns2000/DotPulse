namespace DotPulse.Abstractions.Time;

/// <summary>Parses duration strings like "5m", "30s", "1h".</summary>
public static class DurationParser
{
    public static bool TryParse(string input, out TimeSpan duration)
    {
        duration = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        input = input.Trim().ToLowerInvariant();
        var multiplier = input[^1] switch
        {
            's' => TimeSpan.FromSeconds(1),
            'm' => TimeSpan.FromMinutes(1),
            'h' => TimeSpan.FromHours(1),
            'd' => TimeSpan.FromDays(1),
            _ => default
        };

        if (multiplier == default)
        {
            return TimeSpan.TryParse(input, out duration);
        }

        var numberPart = input[..^1];
        if (!double.TryParse(numberPart, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        duration = TimeSpan.FromTicks((long)(value * multiplier.Ticks));
        return true;
    }

    public static TimeSpan Parse(string input)
    {
        if (!TryParse(input, out var duration))
        {
            throw new FormatException($"Invalid duration format: '{input}'. Use formats like '30s', '5m', '1h'.");
        }

        return duration;
    }
}
