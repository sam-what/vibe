namespace ScheduleApp.Shared.Models;

/// <summary>
/// Тип занятия (лекция, лабораторная, практика и т.д.).
/// </summary>
public sealed class LessonType
{
    /// <summary>Идентификатор типа занятия.</summary>
    public int Id { get; set; }

    /// <summary>Название типа занятия (например, "Лекция", "Лабораторное занятие").</summary>
    public string Title { get; set; } = string.Empty;
}
