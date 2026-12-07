namespace ScheduleApp.Shared.Models;

/// <summary>
/// Преподаватель (из JSON сайта kiosk.marsu.ru).
/// </summary>
public sealed class Teacher
{
    /// <summary>Уникальный идентификатор преподавателя.</summary>
    public string Uid { get; set; } = string.Empty;

    /// <summary>ФИО преподавателя.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Должность.</summary>
    public string Post { get; set; } = string.Empty;

    /// <summary>Кафедра / подразделение.</summary>
    public string Unit { get; set; } = string.Empty;
}
