using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScheduleApp.Shared.Entities;

/// <summary>
/// Формат напоминания (шаблон текста, время уведомления до начала пары, включено/выключено).
/// Пользователь может настроить внешний вид уведомления, например:
/// "Через {N} мин: {Subject} в {Location}".
/// </summary>
[Table("ReminderSettings")]
public class ReminderSetting
{
    [Key]
    public int Id { get; set; }

    /// <summary>Название формата (например, "По умолчанию", "Кратко").</summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Шаблон текста уведомления. Поддерживаемые плейсхолдеры:
    /// {N} — минуты до начала, {Subject} — предмет, {Location} — аудитория, {Time} — время начала.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Template { get; set; } = "Через {N} мин: {Subject} в {Location}";

    /// <summary>За сколько минут до начала пары отправлять уведомление.</summary>
    public int NotifyBeforeMinutes { get; set; } = 10;

    /// <summary>Включены ли уведомления для этого формата.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Напоминания о домашнем задании, использующие этот формат.</summary>
    public ICollection<HomeworkReminder> HomeworkReminders { get; set; } = new List<HomeworkReminder>();
}
