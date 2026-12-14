namespace Mop.Core.Logging;

/// <summary>Günlük dosyalara yazan basit, iş parçacığı güvenli log.</summary>
public static class Log
{
    private static readonly Lock Gate = new();

    /// <summary>Testlerde başka bir klasöre yönlendirmek için değiştirilebilir.</summary>
    public static string Directory { get; set; } = AppPaths.LogDir;

    public static string CurrentFile => Path.Combine(Directory, $"mop-{DateTime.Now:yyyyMMdd}.log");

    public static void Info(string message) => Write("INFO ", message);

    public static void Warn(string message) => Write("WARN ", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}{Environment.NewLine}{ex}");

    private static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] [pid {Environment.ProcessId}] {message}{Environment.NewLine}";
        try
        {
            lock (Gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                File.AppendAllText(CurrentFile, line);
            }
        }
        catch (IOException)
        {
            // Log yazılamaması uygulamayı durdurmamalı (ör. dosya başka süreçte kilitli).
        }
    }
}
