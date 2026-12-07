namespace ScheduleApp.Shared.Models;

/// <summary>
/// Информация о занятии из вложенного поля "lesson" JSON (слот, номер, тип).
/// </summary>
public class LessonInfo
{
    /// <summary>Слаг занятия, например "third".</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Номер занятия по расписанию (1, 2, 3 ...).</summary>
    public int Number { get; set; }

    /// <summary>Тип занятия.</summary>
    public LessonType Type { get; set; } = new();
}
