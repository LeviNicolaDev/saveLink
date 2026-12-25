using System.Globalization;
using Serilog.Core;
using Serilog.Events;

namespace SaveLink.App.Services;

public sealed class InMemoryLogSink : ILogEventSink
{
    private const int MaximumEntries = 250;
    private readonly object _sync = new();
    private readonly Queue<SystemLogEntry> _entries = new();

    public IReadOnlyList<SystemLogEntry> GetSnapshot()
    {
        lock (_sync)
        {
            return _entries.ToArray();
        }
    }

    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        var message = logEvent.RenderMessage(CultureInfo.CurrentCulture);

        if (logEvent.Exception is not null)
        {
            message = $"{message} {logEvent.Exception}";
        }

        var entry = new SystemLogEntry(logEvent.Timestamp, logEvent.Level.ToString(), message);

        lock (_sync)
        {
            _entries.Enqueue(entry);

            while (_entries.Count > MaximumEntries)
            {
                _entries.Dequeue();
            }
        }
    }
}

public sealed record SystemLogEntry(DateTimeOffset Timestamp, string Level, string Message);
