using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScheduleApp.Shared.Entities;

/// <summary>
/// Состояние приложения (хранится как пары ключ-значение).
/// Используется для отслеживания последней загрузки и флага первого запуска.
/// </summary>
[Table("AppStates")]
public class AppState
{
    [Key]
    public int Id { get; set; }

    /// <summary>Ключ состояния (например, "LastLoadAt" или "IsFirstRun").</summary>
    [Required]
    [MaxLength(100)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Значение состояния.</summary>
    [Required]
    public string Value { get; set; } = string.Empty;

    /// <summary>Дата последнего обновления записи (UTC).</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
