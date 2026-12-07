namespace ScheduleApp.Shared.Services;

/// <summary>
/// Абстракция показа уведомления пользователю.
/// Реализация может использовать Windows Toast, консоль или лог.
/// </summary>
public interface INotificationService
{
    /// <summary>Показать уведомление с заголовком и текстом.</summary>
    Task ShowAsync(string title, string text, CancellationToken ct = default);
}

/// <summary>
/// Форматировщик текста напоминания по шаблону.
/// Поддерживаемые плейсхолдеры:
///   {N}          — минуты до начала пары / до сдачи ДЗ
///   {Subject}    — название предмета
///   {Location}   — аудитория / место
///   {Time}       — время начала (HH:mm)
/// </summary>
public static class ReminderFormatter
{
    /// <summary>Сформировать текст уведомления по шаблону с подстановкой значений.</summary>
    public static string Format(
        string template,
        string subject,
        string location,
        DateTime startTime,
        int minutesBefore)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            template = "Через {N} мин: {Subject} в {Location}";
        }

        var result = template
            .Replace("{N}", minutesBefore.ToString())
            .Replace("{Subject}", string.IsNullOrWhiteSpace(subject) ? "предмет" : subject)
            .Replace("{Location}", string.IsNullOrWhiteSpace(location) ? "аудитория не указана" : location)
            .Replace("{Time}", startTime.ToString("HH:mm"));

        return result;
    }
}
