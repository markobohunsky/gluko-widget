using System.Text;

namespace GlukoWidget;

/// <summary>
/// Jednoduchý diagnostický log v %LOCALAPPDATA%\GlukoWidget\log.txt (max. ~512 kB, jedna záloha).
/// Zapisuje se jen druh operace a chyby – nikdy e-mail, heslo, token ani hodnoty glukózy.
/// </summary>
public static class Log
{
    private const long MaxBytes = 512 * 1024;
    private static readonly object Gate = new();

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlukoWidget");
    public static string FilePath => Path.Combine(Dir, "log.txt");

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string context, Exception ex) =>
        Write("ERROR", $"{context}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");

    public static void Warn(string message) => Write("WARN", message);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Dir);
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > MaxBytes)
                    File.Move(FilePath, FilePath + ".1", overwrite: true);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {message}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch { /* log nesmí nikdy shodit program */ }
    }
}
