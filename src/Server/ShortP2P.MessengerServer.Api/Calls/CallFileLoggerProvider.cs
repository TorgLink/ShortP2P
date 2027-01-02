using System.Text;
using Microsoft.Extensions.Logging;

namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>
///     Minimal file logger for voice-call diagnostics. Keeps call-signaling and relay events next to the
///     server binaries, plus warnings/errors from every category. No external logging package is required.
/// </summary>
public sealed class CallFileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly object _gate = new();
    private StreamWriter? _writer;
    private DateTime _writerDate;
    private bool _disposed;

    public CallFileLoggerProvider(string directory)
    {
        _directory = directory;
    }

    public ILogger CreateLogger(string categoryName) => new CallFileLogger(this, categoryName);

    internal bool IsEnabled(LogLevel level, string category)
    {
        if (level < LogLevel.Information)
            return false;
        if (category.StartsWith("ShortP2P.MessengerServer.Api.Calls", StringComparison.Ordinal))
            return true;
        return level >= LogLevel.Warning;
    }

    internal void Write(DateTime timestamp, LogLevel level, string category, string message, Exception? exception)
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            try
            {
                var date = timestamp.Date;
                if (_writer is null || _writerDate != date)
                {
                    _writer?.Dispose();
                    Directory.CreateDirectory(_directory);
                    var path = Path.Combine(_directory, $"server-{date:yyyy-MM-dd}.log");
                    _writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite),
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { AutoFlush = true };
                    _writerDate = date;
                }

                var line = $"{timestamp:yyyy-MM-dd HH:mm:ss.ffff}|{LevelText(level)}|{category}|{message}";
                if (exception is not null)
                    line += $"|{exception}";
                _writer.WriteLine(line);
            }
            catch
            {
                // Diagnostics must never take a call or the server down.
            }
        }
    }

    private static string LevelText(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRACE",
        LogLevel.Debug => "DEBUG",
        LogLevel.Information => "INFO",
        LogLevel.Warning => "WARN",
        LogLevel.Error => "ERROR",
        LogLevel.Critical => "FATAL",
        _ => "INFO"
    };

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _writer?.Dispose();
            _writer = null;
        }
    }

    private sealed class CallFileLogger(CallFileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => provider.IsEnabled(logLevel, category);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            provider.Write(DateTime.Now, logLevel, category, formatter(state, exception), exception);
        }
    }
}
