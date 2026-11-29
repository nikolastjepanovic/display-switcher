using System.Globalization;
using System.Text;

namespace DisplaySwitcher.Infrastructure;

/// <summary>
/// Small thread-safe daily log file writer. Keeps the last 7 days.
/// Logs contain hardware names and Windows error codes only, never personal data.
/// </summary>
public sealed class FileLogger
{
    private readonly string _directory;
    private readonly object _gate = new();

    public FileLogger(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
        Cleanup();
    }

    public bool Verbose { get; set; }

    public string LogDirectory => _directory;

    public string CurrentFile => Path.Combine(_directory, $"displayswitcher-{DateTime.Now:yyyyMMdd}.log");

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    public void Error(string message, Exception? ex = null) => Write("ERROR", ex is null ? message : $"{message}{Environment.NewLine}{ex}");

    public void Debug(string message)
    {
        if (Verbose)
        {
            Write("DEBUG", message);
        }
    }

    private void Write(string level, string message)
    {
        string line = $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{level}] {message}{Environment.NewLine}";
        lock (_gate)
        {
            try
            {
                File.AppendAllText(CurrentFile, line, Encoding.UTF8);
            }
            catch (IOException)
            {
                // Logging must never crash the app.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private void Cleanup()
    {
        try
        {
            foreach (var file in new DirectoryInfo(_directory).GetFiles("displayswitcher-*.log"))
            {
                if (file.LastWriteTime < DateTime.Now.AddDays(-7))
                {
                    file.Delete();
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
