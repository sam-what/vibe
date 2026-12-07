namespace ScheduleApp.Shared.Models;

/// <summary>
/// Место проведения занятия (аудитория / лаборатория / другое).
/// </summary>
public sealed class Location
{
    /// <summary>Идентификатора места (может быть null).</summary>
    public int? Id { get; set; }

    /// <summary>Название места (например, "Аудитория Д-206 им. Г.Ю. Стручко - 176 мест").</summary>
    public string Title { get; set; } = string.Empty;
}
