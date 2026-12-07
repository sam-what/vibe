using ScheduleApp.Shared.Entities;
using ScheduleApp.Shared.Models;

namespace ScheduleApp.Shared.DTOs;

/// <summary>
/// DTO для передачи расписания группы между слоями (парсер → репозиторий → UI/бот).
/// Объединяет парсенные занятия с метаинформацией.
/// </summary>
public sealed class ScheduleDto
{
    /// <summary>Идентификатор группы.</summary>
    public string GroupId { get; set; } = string.Empty;

    /// <summary>Название группы.</summary>
    public string GroupTitle { get; set; } = string.Empty;

    /// <summary>Информация о неделе.</summary>
    public WeekInfo Week { get; set; } = new();

    /// <summary>Список занятий (в плоском виде для удобства отображения и рендера фото).</summary>
    public List<LessonDto> Lessons { get; set; } = new();

    /// <summary>Дата и время загрузки данных.</summary>
    public DateTimeOffset FetchedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>URL источника данных.</summary>
    public string SourceUrl { get; set; } = string.Empty;
}

/// <summary>
/// Упрощённое представление занятия для UI и бота.
/// </summary>
public sealed class LessonDto
{
    /// <summary>Дата занятия.</summary>
    public string Date { get; set; } = string.Empty;

    /// <summary>День недели (1=пн, ..., 7=вс).</summary>
    public int DayOfWeek { get; set; }

    /// <summary>Время начала.</summary>
    public string StartTime { get; set; } = string.Empty;

    /// <summary>Время конца.</summary>
    public string EndTime { get; set; } = string.Empty;

    /// <summary>Название предмета.</summary>
    public string SubjectTitle { get; set; } = string.Empty;

    /// <summary>Тип занятия (лекция, лаба, практика).</summary>
    public string LessonType { get; set; } = string.Empty;

    /// <summary>Номер пары.</summary>
    public int LessonNumber { get; set; }

    /// <summary>Аудитория / место.</summary>
    public string Location { get; set; } = string.Empty;

    /// <summary>Преподаватель (ФИО).</summary>
    public string TeacherName { get; set; } = string.Empty;

    /// <summary>Тип группы (0 - основная, 1 - подгруппа 1, 2 - подгруппа 2).</summary>
    public int GroupType { get; set; }
}
