namespace ScheduleApp.Shared.Models;

/// <summary>
/// Занятия на один день (из JSON сайта kiosk.marsu.ru).
/// </summary>
public sealed class DayLesson
{
    /// <summary>Дата занятий (YYYY-MM-DD).</summary>
    public string Date { get; set; } = string.Empty;

    /// <summary>Заголовок дня (например, "07 дек., пн").</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Список занятий в этот день.</summary>
    public List<ParsedLesson> Lessons { get; set; } = new();
}

/// <summary>
/// Одно занятие (урок) из JSON сайта kiosk.marsu.ru.
/// </summary>
public sealed class ParsedLesson
{
    /// <summary>Дата занятия.</summary>
    public string Date { get; set; } = string.Empty;

    /// <summary>Номер дня недели (1=пн, ..., 7=вс).</summary>
    public int Day { get; set; }

    /// <summary>Время занятия (начало / конец).</summary>
    public LessonTime Time { get; set; } = new();

    /// <summary>Информация о паре (номер, тип).</summary>
    public ParsedLessonInfo Lesson { get; set; } = new();

    /// <summary>Группы, для которых предназначено занятие.</summary>
    public List<GroupRef> Groups { get; set; } = new();

    /// <summary>Предмет.</summary>
    public Subject Subject { get; set; } = new();

    /// <summary>Место проведения (аудитория).</summary>
    public Location Location { get; set; } = new();

    /// <summary>Преподаватель.</summary>
    public Teacher Teacher { get; set; } = new();
}

/// <summary>
/// Краткая информация о паре (номер и тип занятия).
/// </summary>
public sealed class ParsedLessonInfo
{
    /// <summary>Ярлык пары (например, "first", "second").</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Номер пары (1, 2, 3, ...).</summary>
    public int Number { get; set; }

    /// <summary>Тип занятия.</summary>
    public LessonType Type { get; set; } = new();
}


