namespace ScheduleApp.Shared.Models;

/// <summary>
/// Краткая информация о группе, посещающей занятие (поле "groups" в JSON).
/// </summary>
public class GroupRef
{
    /// <summary>Идентификатор группы.</summary>
    public int Id { get; set; }

    /// <summary>Название группы, например "ПЕ-31".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Тип группы (0 — основная, иначе подгруппа).</summary>
    public int Type { get; set; }
}
