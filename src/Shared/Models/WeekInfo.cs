namespace ScheduleApp.Shared.Models;

/// <summary>
/// Информация о неделе расписания (из JSON сайта kiosk.marsu.ru).
/// </summary>
public sealed class WeekInfo
{
    /// <summary>Номер недели.</summary>
    public int Number { get; set; }

    /// <summary>Дата начала недели (YYYY-MM-DD).</summary>
    public DateOnly Start { get; set; }

    /// <summary>Дата окончания недели (YYYY-MM-DD).</summary>
    public DateOnly End { get; set; }

    /// <summary>Тип недели (красная/синяя).</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Заголовок недели (например, "Расписание с 07 по 13 декабря").</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Период (например, "07.12 - 13.12").</summary>
    public string Period { get; set; } = string.Empty;

    /// <summary>Номер предыдущей недели.</summary>
    public int? Prev { get; set; }

    /// <summary>Номер следующей недели.</summary>
    public int? Next { get; set; }
}
