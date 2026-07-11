using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using DotPulse.Abstractions.Collectors;
using DotPulse.Abstractions.Metrics;
using DotPulse.Collectors.Diagnostics.Mapping;
using Microsoft.Diagnostics.NETCore.Client;
using Microsoft.Diagnostics.Tracing;

namespace DotPulse.Collectors.Diagnostics;

/// <summary>Collects runtime metrics from a .NET process via EventPipe and process APIs.</summary>
public sealed class EventPipeMetricCollector : IRuntimeMetricCollector
{
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async IAsyncEnumerable<MetricSample> CollectAsync(
        int processId,
        TimeSpan interval,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(processId);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException($"Process with PID {processId} was not found.", ex);
        }

        using (process)
        {
            DiagnosticsClient client;
            try
            {
                client = new DiagnosticsClient(processId);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or COMException or InvalidOperationException)
            {
                throw new InvalidOperationException(
                    $"Unable to attach diagnostics to process {processId}. Ensure you have permission to trace the process.", ex);
            }

            var intervalSec = Math.Max(1, (int)interval.TotalSeconds).ToString();
            var providers = new[]
            {
                new EventPipeProvider("System.Runtime", System.Diagnostics.Tracing.EventLevel.Informational,
                    arguments: new Dictionary<string, string> { ["EventCounterIntervalSec"] = intervalSec })
            };

            using var session = client.StartEventPipeSession(providers, requestRundown: false);
            var counterChannel = Channel.CreateBounded<(MetricKind Metric, double Value)>(new BoundedChannelOptions(256)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });

            var source = new EventPipeEventSource(session.EventStream);
            source.Dynamic.All += evt =>
            {
                if (evt.EventName == "EventCounters")
                {
                    ParseEventCounterPayload(evt, counterChannel.Writer);
                }
            };

            var parseTask = Task.Run(() =>
            {
                try
                {
                    source.Process();
                }
                catch (Exception)
                {
                    // Stream closed on shutdown
                }
            }, cancellationToken);

            var counterValues = new Dictionary<MetricKind, double>();
            var lastCpuTime = process.TotalProcessorTime;
            var lastCpuTimestamp = DateTimeOffset.UtcNow;

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (process.HasExited)
                    {
                        throw new InvalidOperationException($"Process {processId} has exited.");
                    }

                    while (counterChannel.Reader.TryRead(out var item))
                    {
                        counterValues[item.Metric] = item.Value;
                    }

                    var now = DateTimeOffset.UtcNow;
                    var samples = CollectProcessMetrics(process, ref lastCpuTime, ref lastCpuTimestamp, now, counterValues);

                    foreach (var sample in samples)
                    {
                        yield return sample;
                    }

                    await Task.Delay(interval, cancellationToken);
                }
            }
            finally
            {
                try
                {
                    session.Stop();
                    source.StopProcessing();
                    await parseTask;
                }
                catch
                {
                    // Cleanup on shutdown
                }
            }
        }
    }

    private static List<MetricSample> CollectProcessMetrics(
        Process process,
        ref TimeSpan lastCpuTime,
        ref DateTimeOffset lastCpuTimestamp,
        DateTimeOffset now,
        Dictionary<MetricKind, double> counterValues)
    {
        var samples = new List<MetricSample>();

        if (process.HasExited)
        {
            throw new InvalidOperationException($"Process {process.Id} has exited.");
        }

        var currentCpuTime = process.TotalProcessorTime;
        var elapsed = (now - lastCpuTimestamp).TotalSeconds;
        if (elapsed > 0)
        {
            var cpuPercent = (currentCpuTime - lastCpuTime).TotalMilliseconds
                             / (elapsed * 1000 * Environment.ProcessorCount) * 100;
            samples.Add(new MetricSample(now, MetricKind.CpuUsage, Math.Clamp(cpuPercent, 0, 100), "%"));
            lastCpuTime = currentCpuTime;
            lastCpuTimestamp = now;
        }

        samples.Add(new MetricSample(now, MetricKind.WorkingSet, process.WorkingSet64, "bytes"));
        var uptime = (now - process.StartTime.ToUniversalTime()).TotalSeconds;
        samples.Add(new MetricSample(now, MetricKind.ProcessUptimeSeconds, uptime, "s"));

        foreach (var (metric, value) in counterValues)
        {
            samples.Add(new MetricSample(now, metric, value, CounterNameMapper.GetUnit(metric)));
        }

        return samples;
    }

    private static void ParseEventCounterPayload(TraceEvent evt, ChannelWriter<(MetricKind, double)> writer)
    {
        try
        {
            if (evt.PayloadNames.Length == 0)
            {
                return;
            }

            var payloadIndex = evt.EventName == "EventCounters" ? 0 : -1;
            if (payloadIndex < 0 || payloadIndex >= evt.PayloadNames.Length)
            {
                return;
            }

            var payloadText = evt.PayloadValue(payloadIndex)?.ToString();
            if (payloadText is null)
            {
                return;
            }

            foreach (var counter in ExtractCounters(payloadText))
            {
                if (CounterNameMapper.TryMap(counter.Name, out var metric))
                {
                    writer.TryWrite((metric, counter.Value));
                }
            }
        }
        catch
        {
            // Unknown counter format - ignore without crashing
        }
    }

    private static IEnumerable<(string Name, double Value)> ExtractCounters(string payload)
    {
        var results = new List<(string, double)>();
        var nameIdx = payload.IndexOf("Name", StringComparison.Ordinal);
        while (nameIdx >= 0)
        {
            var nameStart = payload.IndexOf(':', nameIdx) + 1;
            var nameEnd = payload.IndexOf(',', nameStart);
            if (nameEnd < 0)
            {
                nameEnd = payload.IndexOf('}', nameStart);
            }

            if (nameStart <= 0 || nameEnd <= nameStart)
            {
                break;
            }

            var name = payload[nameStart..nameEnd].Trim().Trim('"');

            double value = 0;
            foreach (var key in new[] { "Mean", "Increment", "CounterValue" })
            {
                var keyIdx = payload.IndexOf(key, nameEnd, StringComparison.Ordinal);
                if (keyIdx >= 0 && keyIdx < nameIdx + 200)
                {
                    var valStart = payload.IndexOf(':', keyIdx) + 1;
                    var valEnd = payload.IndexOfAny([',', '}'], valStart);
                    if (valEnd > valStart && double.TryParse(payload[valStart..valEnd].Trim(),
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out value))
                    {
                        break;
                    }
                }
            }

            if (!string.IsNullOrEmpty(name))
            {
                results.Add((name, value));
            }

            nameIdx = payload.IndexOf("Name", nameEnd, StringComparison.Ordinal);
        }

        return results;
    }
}
