using System.Collections.Concurrent;
using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Services;

public sealed class LoggingService
{
    private readonly string _logDirectory;
    private readonly string _currentLogFile;
    private readonly object _fileLock = new();
    private readonly ConcurrentQueue<LogEntry> _recentEntries = new();
    private const int MaxRecent = 250;

    public LoggingService(string? baseDataDirectory = null)
    {
        var root = baseDataDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ConsoleOS");
        _logDirectory = Path.Combine(root, "logs");
        Directory.CreateDirectory(_logDirectory);
        _currentLogFile = Path.Combine(_logDirectory, $"consoleos-{DateTime.UtcNow:yyyyMMdd}.log");
    }

    public string LogDirectory => _logDirectory;

    public void Info(string component, string message) => Write("INFO", component, message);
    public void Warn(string component, string message) => Write("WARN", component, message);
    public void Error(string component, string message, Exception? ex = null)
    {
        var full = ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}";
        Write("ERROR", component, full);
    }

    public IReadOnlyList<LogEntry> GetRecentEntries() => _recentEntries.Reverse().ToList();

    private void Write(string level, string component, string message)
    {
        var entry = new LogEntry
        {
            TimestampUtc = DateTime.UtcNow,
            Level = level,
            Component = component,
            Message = message
        };

        _recentEntries.Enqueue(entry);
        while (_recentEntries.Count > MaxRecent && _recentEntries.TryDequeue(out _)) { }

        var line = $"[{entry.TimestampUtc:yyyy-MM-dd HH:mm:ss.fff}] [{level}] [{component}] {message}{Environment.NewLine}";
        lock (_fileLock)
        {
            try
            {
                File.AppendAllText(_currentLogFile, line);
            }
            catch
            {
                // Avoid cascading failures if log disk write is temporarily locked.
            }
        }
    }
}
