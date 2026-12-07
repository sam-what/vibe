namespace ScheduleApp.Shared.Models;

/// <summary>
/// Информация о группе (из JSON сайта kiosk.marsu.ru).
/// </summary>
public sealed class GroupInfo
{
    /// <summary>Идентификатор группы (например, "1331").</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Название группы (например, "ПЕ-31").</summary>
    public string Title { get; set; } = string.Empty;
}
