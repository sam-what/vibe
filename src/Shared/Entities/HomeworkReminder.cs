using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScheduleApp.Shared.Entities;

/// <summary>
/// Напоминание о домашнем задании по предмету.
/// Связано с форматом напоминания через ReminderFormatId.
/// </summary>
[Table("HomeworkReminders")]
public class HomeworkReminder
{
    [Key]
    public int Id { get; set; }

    /// <summary>Уникальный идентификатор предмета.</summary>
    [Required]
    [MaxLength(200)]
    public string SubjectUid { get; set; } = string.Empty;

    /// <summary>Название предмета (для отображения в уведомлении).</summary>
    [Required]
    [MaxLength(200)]
    public string SubjectTitle { get; set; } = string.Empty;

    /// <summary>Текст домашнего задания.</summary>
    [Required]
    public string HomeworkText { get; set; } = string.Empty;

    /// <summary>Дата и время сдачи домашнего задания.</summary>
    public DateTime DueDate { get; set; }

    /// <summary>За сколько минут до сдачи нужно напомнить.</summary>
    public int RemindBeforeMinutes { get; set; }

    /// <summary>Признак выполнения задания.</summary>
    public bool IsDone { get; set; }

    /// <summary>Дата и время создания напоминания (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Чат пользователя в Telegram (для рассылки напоминаний).</summary>
    public long ChatId { get; set; }

    /// <summary>Идентификатор формата напоминания (ссылка на ReminderSetting).</summary>
    public int? ReminderFormatId { get; set; }

    /// <summary>Навигационное свойство к формату напоминания.</summary>
    [ForeignKey(nameof(ReminderFormatId))]
    public ReminderSetting? ReminderFormat { get; set; }
}
