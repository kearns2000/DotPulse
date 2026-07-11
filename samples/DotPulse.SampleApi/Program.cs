// DotPulse.SampleApi — Demo API for generating observable runtime conditions.
// WARNING: Endpoints deliberately create CPU load, allocations, exceptions,
// ThreadPool blocking, lock contention, and memory retention for demonstration.
// All behaviour is bounded and intended for local development only.

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var demoState = new DemoState();

app.MapGet("/healthy", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow }));

app.MapGet("/cpu", () =>
{
    // Bounded CPU work: spin for ~500ms
    var end = Environment.TickCount64 + 500;
    var result = 0.0;
    while (Environment.TickCount64 < end)
    {
        result += Math.Sin(result + 1);
    }

    return Results.Ok(new { status = "cpu-load", result });
});

app.MapGet("/allocate", () =>
{
    // Creates ~50MB of short-lived allocations per request (bounded)
    var lists = new List<byte[]>();
    for (var i = 0; i < 50; i++)
    {
        lists.Add(new byte[1024 * 1024]);
    }

    return Results.Ok(new { status = "allocated", megabytes = 50, surviving = 0 });
});

app.MapGet("/exceptions", () =>
{
    // Generates handled exceptions at a controlled rate
    var count = 0;
    for (var i = 0; i < 100; i++)
    {
        try
        {
            throw new InvalidOperationException($"Demo exception #{demoState.ExceptionCounter++}");
        }
        catch (InvalidOperationException)
        {
            count++;
        }
    }

    return Results.Ok(new { status = "exceptions-generated", count });
});

app.MapGet("/blocking", async () =>
{
    // Deliberate sync-over-async: blocks ThreadPool threads
    // This can trigger ThreadPool starvation diagnostics in DotPulse
    var tasks = new List<Task>();
    for (var i = 0; i < 20; i++)
    {
        tasks.Add(Task.Run(async () =>
        {
            await Task.Delay(100);
            // Sync-over-async: blocks a thread pool thread
            Task.Delay(2000).GetAwaiter().GetResult();
        }));
    }

    await Task.WhenAll(tasks);
    return Results.Ok(new { status = "blocking-complete", threadsBlocked = 20 });
});

app.MapGet("/contention", () =>
{
    // Creates lock contention on a shared object
    var lockObj = demoState.ContentionLock;
    var threads = new Thread[10];
    var barrier = new Barrier(10);

    for (var i = 0; i < 10; i++)
    {
        threads[i] = new Thread(() =>
        {
            barrier.SignalAndWait();
            for (var j = 0; j < 1000; j++)
            {
                lock (lockObj)
                {
                    Thread.SpinWait(100);
                }
            }
        });
        threads[i].Start();
    }

    foreach (var t in threads)
    {
        t.Join();
    }

    return Results.Ok(new { status = "contention-complete" });
});

app.MapGet("/retention", () =>
{
    // Stores objects in a bounded in-memory collection (max 100 entries)
    for (var i = 0; i < 10; i++)
    {
        demoState.RetainedObjects.Add(new byte[1024 * 1024]); // 1MB each
    }

    while (demoState.RetainedObjects.Count > 100)
    {
        demoState.RetainedObjects.RemoveAt(0);
    }

    return Results.Ok(new { status = "retained", count = demoState.RetainedObjects.Count, megabytes = demoState.RetainedObjects.Count });
});

app.MapPost("/reset", () =>
{
    demoState.Reset();
    GC.Collect();
    return Results.Ok(new { status = "reset" });
});

app.Run();

/// <summary>Shared demo state with bounded retention.</summary>
sealed class DemoState
{
    public int ExceptionCounter;
    public readonly object ContentionLock = new();
    public readonly List<byte[]> RetainedObjects = [];

    public void Reset()
    {
        ExceptionCounter = 0;
        RetainedObjects.Clear();
    }
}
