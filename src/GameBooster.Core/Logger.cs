namespace GameBooster.Core;

/// <summary>Append-only text log; keeps the file under ~1 MB by rotating once.</summary>
public sealed class Logger
{
    private readonly object _lock = new();
    public string FilePath { get; }

    public Logger(string filePath) => FilePath = filePath;

    public void Info(string message)
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 1_000_000) File.Move(FilePath, FilePath + ".old", overwrite: true);
                File.AppendAllText(FilePath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch (IOException)
            {
                // logging must never crash the app
            }
        }
    }
}
