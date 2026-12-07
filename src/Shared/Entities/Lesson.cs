namespace ScheduleApp.Shared.Entities;

/// <summary>
/// Занятие из расписания. Используется сервисом уведомлений при проверке ближайших пар.
/// Десериализуется из JSON, хранящегося в ScheduleSnapshot (не является отдельной таблицей).
/// </summary>
public class Lesson
{
    /// <summary>Уникальный идентификатор предмета.</summary>
    public string SubjectUid { get; set; } = string.Empty;

    /// <summary>Название предмета.</summary>
    public string SubjectTitle { get; set; } = string.Empty;

    /// <summary>Аудитория / место проведения.</summary>
    public string Location { get; set; } = string.Empty;

    /// <summary>Время начала занятия.</summary>
    public DateTime StartTime { get; set; }

    /// <summary>Время окончания занятия.</summary>
    public DateTime EndTime { get; set; }

    /// <summary>День недели.</summary>
    public DayOfWeek DayOfWeek { get; set; }

    /// <summary>Идентификатор группы.</summary>
    public string GroupId { get; set; } = string.Empty;

    /// <summary>Имя преподавателя.</summary>
    public string TeacherName { get; set; } = string.Empty;

    /// <summary>Тип занятия (лекция, лаба, практика).</summary>
    public string LessonType { get; set; } = string.Empty;
}
