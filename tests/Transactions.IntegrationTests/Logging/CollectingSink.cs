using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace Transactions.IntegrationTests.Logging;

internal sealed class CollectingSink : ILogEventSink
{
    private ConcurrentQueue<LogEvent> _events = new();

    public int Count => _events.Count;

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    public void Forget() => _events = new ConcurrentQueue<LogEvent>();

    public string Describe() => string.Join(" | ", _events.Select(logEvent => logEvent.MessageTemplate.Text));

    public IReadOnlyList<string> EventsMissing(string property, string value) =>
    [
        .. _events
            .Where(logEvent => !Carries(logEvent, property, value))
            .Select(logEvent => $"[{logEvent.Level}] {logEvent.MessageTemplate.Text} :: {string.Join(",", logEvent.Properties.Keys)}")
    ];

    private static bool Carries(LogEvent logEvent, string property, string value) =>
        logEvent.Properties.TryGetValue(property, out var captured) && captured.ToString().Trim('"') == value;
}
