using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScheduleApp.Shared.Entities;

/// <summary>
/// Пользователь Telegram: chatId, группа, шаблон уведомлений и настройки.
/// Хранится в SQLite (общая БД Shared).
/// </summary>
[Table("TelegramUsers")]
public class TelegramUser
{
    [Key]
    public int Id { get; set; }

    [Required]
    public long ChatId { get; set; }

    [Required]
    [MaxLength(200)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string GroupId { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string FormatTemplate { get; set; } = "\u0427\u0435\u0440\u0435\u0437 {subject}\n\u0412\u0440\u0435\u043c\u044f {time}\n\u0410\u0443\u0434\u0438\u0442\u043e\u0440\u0438\u044f {location}";

    public bool NotificationsEnabled { get; set; } = true;

    public int NotifyBeforeMinutes { get; set; } = 10;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
