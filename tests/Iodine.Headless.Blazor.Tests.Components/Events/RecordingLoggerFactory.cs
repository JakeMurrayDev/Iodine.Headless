using Microsoft.Extensions.Logging;

// The namespace is the project's root: a namespace named after a family would hide the part's type.
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>A logger factory whose every logger records its entries (category, level, exception) for the test to read.</summary>
public sealed class RecordingLoggerFactory : ILoggerFactory
{
    /// <summary>Gets the entries written through any logger of the factory, in order.</summary>
    public List<(string Category, LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    /// <inheritdoc />
    public void AddProvider(ILoggerProvider provider)
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }

    private sealed class Logger(RecordingLoggerFactory factory, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (factory.Entries)
            {
                factory.Entries.Add((category, logLevel, exception, formatter(state, exception)));
            }
        }
    }
}
