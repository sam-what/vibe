namespace ScheduleApp.Shared.Models;

using System.Text.Json.Serialization;

/// <summary>
/// Одно занятие в расписании дня.
/// </summary>
public class Lesson
{
    /// <summary>Дата занятия.</summary>
    public DateOnly Date { get; set; }

    /// <summary>День недели (1 — понедельник, ..., 7 — воскресенье).</summary>
    public int Day { get; set; }

    /// <summary>Время начала и конца занятия.</summary>
    public LessonTime Time { get; set; } = new();

    /// <summary>Информация о занятии (слот, номер, тип). Поле "lesson" в JSON.</summary>
    [JsonPropertyName("lesson")]
    public LessonInfo LessonInfo { get; set; } = new();

    /// <summary>Группы, для которых проведено занятие (тип 0 — основная, иначе подгруппа).</summary>
    public List<GroupRef> Groups { get; set; } = new();

    /// <summary>Предмет.</summary>
    public Subject Subject { get; set; } = new();

    /// <summary>Аудитория / место проведения.</summary>
    public Location Location { get; set; } = new();

    /// <summary>Преподаватель.</summary>
    public Teacher Teacher { get; set; } = new();
}
