using Microsoft.Extensions.Logging;
using System.Text;

namespace Modbus_Stand_Connector.Logging;

/// <summary>
/// Провайдер логирования в файл. Файл всегда создаётся заново при запуске,
/// а размер проверяется не чаще чем раз в 100 записей.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    public const long DefaultMaxFileSizeBytes = 10 * 1024 * 1024;
    public static readonly TimeSpan DefaultMaxFileAge = TimeSpan.FromHours(24);
    public const int DefaultCheckInterval = 100;

    private readonly string _logsDirectory;
    private readonly LogLevel _minimumLevel;
    private readonly long _maxFileSizeBytes;
    private readonly TimeSpan _maxFileAge;
    private readonly int _checkInterval;
    private readonly TimeProvider _timeProvider;
    private readonly object _sync = new();

    private StreamWriter? _writer;
    private string? _currentFilePath;
    private DateTimeOffset _currentFileCreatedUtc;
    private int _entriesUntilCheck;
    private bool _disposed;

    public FileLoggerProvider(string logsDirectory, LogLevel minimumLevel = LogLevel.Information)
        : this(logsDirectory, minimumLevel, DefaultMaxFileSizeBytes, DefaultMaxFileAge, DefaultCheckInterval, TimeProvider.System)
    {
    }

    internal FileLoggerProvider(
        string logsDirectory,
        LogLevel minimumLevel,
        long maxFileSizeBytes,
        TimeSpan maxFileAge,
        int checkInterval,
        TimeProvider timeProvider)
    {
        if (string.IsNullOrWhiteSpace(logsDirectory))
            throw new ArgumentException("Папка логов не задана.", nameof(logsDirectory));
        if (maxFileSizeBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFileSizeBytes));
        if (maxFileAge <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(maxFileAge));
        if (checkInterval <= 0)
            throw new ArgumentOutOfRangeException(nameof(checkInterval));

        _logsDirectory = logsDirectory;
        _minimumLevel = minimumLevel;
        _maxFileSizeBytes = maxFileSizeBytes;
        _maxFileAge = maxFileAge;
        _checkInterval = checkInterval;
        _timeProvider = timeProvider;
        _entriesUntilCheck = checkInterval;

        Directory.CreateDirectory(_logsDirectory);
        OpenNewFile();
    }

    public string? CurrentFilePath
    {
        get { lock (_sync) return _currentFilePath; }
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public bool IsEnabled(LogLevel logLevel) =>
        logLevel != LogLevel.None && logLevel >= _minimumLevel;

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void Write(string categoryName, LogLevel logLevel, string message, Exception? exception)
    {
        if (!IsEnabled(logLevel)) return;

        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            DateTimeOffset nowLocal = _timeProvider.GetLocalNow();
            DateTimeOffset nowUtc = nowLocal.ToUniversalTime();

            _entriesUntilCheck--;
            bool checkSize = _entriesUntilCheck <= 0;
            if (checkSize)
                _entriesUntilCheck = _checkInterval;

            if (ShouldRotateByAge(nowUtc) || (checkSize && ShouldRotateBySize()))
                OpenNewFile(nowLocal);

            string timestamp = nowLocal.ToString("yyyy-MM-dd HH:mm:ss.fff");
            _writer!.Write(timestamp);
            _writer.Write(" [");
            _writer.Write(logLevel);
            _writer.Write("] ");
            _writer.Write(categoryName);
            _writer.Write(": ");
            _writer.WriteLine(message);
            if (exception is not null)
                _writer.WriteLine(exception.ToString());
            _writer.Flush();
        }
    }

    private bool ShouldRotateByAge(DateTimeOffset nowUtc) =>
        _currentFilePath is null || nowUtc - _currentFileCreatedUtc > _maxFileAge;

    private bool ShouldRotateBySize() =>
        _currentFilePath is null || new FileInfo(_currentFilePath).Length > _maxFileSizeBytes;

    private void OpenNewFile(DateTimeOffset? nowLocal = null)
    {
        _writer?.Dispose();
        Directory.CreateDirectory(_logsDirectory);
        _entriesUntilCheck = _checkInterval;

        DateTimeOffset localTime = nowLocal ?? _timeProvider.GetLocalNow();
        string baseName = localTime.ToString("yyyy-MM-dd_HH-mm-ss");
        string path = Path.Combine(_logsDirectory, baseName + ".log");
        int suffix = 1;
        while (File.Exists(path))
            path = Path.Combine(_logsDirectory, $"{baseName}_{suffix++}.log");

        _writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        {
            AutoFlush = true
        };
        _currentFilePath = path;
        _currentFileCreatedUtc = localTime.ToUniversalTime();
    }

    private sealed class FileLogger(FileLoggerProvider owner, string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => owner.IsEnabled(logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            owner.Write(categoryName, logLevel, formatter(state, exception), exception);
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();
            public void Dispose() { }
        }
    }
}
