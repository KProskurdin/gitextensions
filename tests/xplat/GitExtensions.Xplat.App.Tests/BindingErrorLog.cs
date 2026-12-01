using Avalonia.Controls;
using Avalonia.Logging;

namespace GitExtensions.Xplat.App.Tests;

/// <summary>
///  The binding errors Avalonia logs while this is installed as its log sink: the target control's name and the logged
///  values (the property, the binding's path, where it broke, the message). Avalonia logs a path through a null value
///  even with a <c>FallbackValue</c>, and the app shows each such line in its Output tab.
/// </summary>
internal sealed class BindingErrorLog : ILogSink, IDisposable
{
    private readonly ILogSink? _previous;

    public BindingErrorLog()
    {
        _previous = Logger.Sink;
        Logger.Sink = this;
    }

    public List<(string? Control, string Message)> Errors { get; } = [];

    public bool IsEnabled(LogEventLevel level, string area) => area == LogArea.Binding;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
        => Record(area, source, messageTemplate);

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate,
        params object?[] propertyValues)
        => Record(area, source, string.Join(' ', propertyValues));

    public void Dispose() => Logger.Sink = _previous;

    private void Record(string area, object? source, string message)
    {
        if (area == LogArea.Binding)
        {
            Errors.Add(((source as Control)?.Name, message));
        }
    }
}
