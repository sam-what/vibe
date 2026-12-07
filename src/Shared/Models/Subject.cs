namespace ScheduleApp.Shared.Models;

/// <summary>
/// Предмет (из JSON сайта kiosk.marsu.ru).
/// </summary>
public sealed class Subject
{
    /// <summary>Уникальный идентификатор предмета.</summary>
    public string Uid { get; set; } = string.Empty;

    /// <summary>Название предмета.</summary>
    public string Title { get; set; } = string.Empty;
}
