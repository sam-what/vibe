using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScheduleApp.Shared.Entities;

/// <summary>
/// Снимок последних скачанных данных расписания с сайта.
/// Хранит сырые JSON-данные, дату загрузки и идентификатор группы.
/// </summary>
[Table("ScheduleSnapshots")]
public class ScheduleSnapshot
{
    [Key]
    public int Id { get; set; }

    /// <summary>Идентификатор группы, для которой загружено расписание.</summary>
    [Required]
    [MaxLength(100)]
    public string GroupId { get; set; } = string.Empty;

    /// <summary>Сырые JSON-данные расписания, полученные с сайта.</summary>
    [Required]
    public string JsonData { get; set; } = string.Empty;

    /// <summary>Дата и время загрузки данных (UTC).</summary>
    public DateTime LoadedAt { get; set; } = DateTime.UtcNow;
}
