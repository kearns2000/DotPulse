using System.Diagnostics;
using DotPulse.Abstractions.Processes;

namespace DotPulse.Collectors.Diagnostics.Processes;

/// <summary>Discovers running .NET processes on the local machine.</summary>
public sealed class ProcessLocator : IProcessLocator
{
    public Task<IReadOnlyList<ProcessDescriptor>> ListDotNetProcessesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var processes = GetDotNetProcesses();
        return Task.FromResult<IReadOnlyList<ProcessDescriptor>>(processes);
    }

    public Task<ProcessDescriptor?> GetByIdAsync(int processId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var process = Process.GetProcessById(processId);
            return Task.FromResult<ProcessDescriptor?>(ToDescriptor(process));
        }
        catch (ArgumentException)
        {
            return Task.FromResult<ProcessDescriptor?>(null);
        }
    }

    public Task<IReadOnlyList<ProcessDescriptor>> FindByNameAsync(string processName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = processName.Trim();
        var matches = GetDotNetProcesses()
            .Where(p => p.ProcessName.Contains(normalized, StringComparison.OrdinalIgnoreCase)
                        || (p.MainAssembly?.Contains(normalized, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();
        return Task.FromResult<IReadOnlyList<ProcessDescriptor>>(matches);
    }

    private static List<ProcessDescriptor> GetDotNetProcesses()
    {
        var result = new List<ProcessDescriptor>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (IsLikelyDotNetProcess(process))
                {
                    result.Add(ToDescriptor(process));
                }
            }
            catch
            {
                // Access denied or process exited
            }
            finally
            {
                process.Dispose();
            }
        }

        return result.OrderBy(p => p.ProcessName).ToList();
    }

    private static bool IsLikelyDotNetProcess(Process process)
    {
        try
        {
            var name = process.ProcessName;
            if (name.StartsWith("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var module = process.MainModule;
            if (module is null)
            {
                return false;
            }

            var fileName = module.FileName;
            return fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                   || fileName.Contains("dotnet", StringComparison.OrdinalIgnoreCase)
                   || IsManagedAssembly(fileName);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsManagedAssembly(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            using var stream = File.OpenRead(path);
            if (stream.Length < 64)
            {
                return false;
            }

            var buffer = new byte[512];
            var read = stream.Read(buffer, 0, buffer.Length);
            // PE files with CLR header contain "BSJB" (.NET metadata signature)
            for (var i = 0; i < read - 4; i++)
            {
                if (buffer[i] == 'B' && buffer[i + 1] == 'S' && buffer[i + 2] == 'J' && buffer[i + 3] == 'B')
                {
                    return true;
                }
            }

            return path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                   && (path.Contains("DotPulse", StringComparison.OrdinalIgnoreCase)
                       || path.Contains("SampleApi", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return false;
        }
    }

    private static ProcessDescriptor ToDescriptor(Process process)
    {
        string? mainAssembly = null;
        string? runtimeVersion = null;
        long? workingSet = null;
        DateTimeOffset? startTime = null;

        try
        {
            mainAssembly = process.MainModule?.FileName;
            workingSet = process.WorkingSet64;
            startTime = process.StartTime.ToUniversalTime();
        }
        catch
        {
            // Access denied
        }

        try
        {
            runtimeVersion = Environment.Version.ToString();
        }
        catch
        {
            // ignore
        }

        return new ProcessDescriptor(
            process.Id,
            process.ProcessName,
            mainAssembly,
            runtimeVersion,
            startTime,
            workingSet);
    }
}
