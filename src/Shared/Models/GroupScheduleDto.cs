namespace ScheduleApp.Shared.Models;

/// <summary>
/// Полный DTO расписания группы, десериализуемый из JSON сайта kiosk.marsu.ru.
/// </summary>
public sealed class GroupScheduleDto
{
    /// <summary>Информация о группе.</summary>
    public GroupInfo Group { get; set; } = new();

    /// <summary>Информация о неделе.</summary>
    public WeekInfo Week { get; set; } = new();

    /// <summary>Список подгрупп.</summary>
    public List<SubgroupInfo> Subgroups { get; set; } = new();

    /// <summary>Занятия по дням недели.</summary>
    public List<DayLesson> WeekLessons { get; set; } = new();

    /// <summary>Дата и время загрузки данных.</summary>
    public DateTimeOffset FetchedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>URL источника данных.</summary>
    public string SourceUrl { get; set; } = string.Empty;
}

/// <summary>
/// Информация о подгруппе.
/// </summary>
public sealed class SubgroupInfo
{
    /// <summary>Идентификатор подгруппы.</summary>
    public int Id { get; set; }

    /// <summary>Название подгруппы (например, "1 подгруппа").</summary>
    public string Title { get; set; } = string.Empty;
}
