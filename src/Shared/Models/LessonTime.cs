namespace ScheduleApp.Shared.Models;

/// <summary>
/// Время начала и конца занятия.
/// </summary>
public sealed class LessonTime
{
    /// <summary>Время начала (например, "11:20").</summary>
    public string Start { get; set; } = string.Empty;

    /// <summary>Время конца (например, "12:50").</summary>
    public string End { get; set; } = string.Empty;
}
