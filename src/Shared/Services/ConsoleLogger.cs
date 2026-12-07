namespace ScheduleApp.Shared.Services;

/// <summary>
/// Вспомогательный класс для логирования в консоль (используется как фолбэк, если Toast недоступен).
/// </summary>
public static class ConsoleLogger
{
    public static void Info(string message)
    {
        Console.WriteLine($"[INFO] {DateTime.UtcNow:HH:mm:ss} {message}");
    }

    public static void Warn(string message)
    {
        Console.WriteLine($"[WARN] {DateTime.UtcNow:HH:mm:ss} {message}");
    }

    public static void Error(string message, Exception? ex = null)
    {
        Console.WriteLine($"[ERROR] {DateTime.UtcNow:HH:mm:ss} {message}");
        if (ex is not null)
        {
            Console.WriteLine($"       {ex}");
        }
    }
}
