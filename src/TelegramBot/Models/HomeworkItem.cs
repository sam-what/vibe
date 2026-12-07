namespace ScheduleApp.TelegramBot.Models;

/// <summary>
/// Модель домашнего задания для отображения в боте (не является EF-сущностью).
/// Используется HomeworkService для формирования списка с кнопками "Сделано"/"Не сделано".
/// </summary>
public class HomeworkItem
{
    /// <summary>Идентификатор напоминания о ДЗ.</summary>
    public int Id { get; set; }

    /// <summary>Название предмета.</summary>
    public string SubjectTitle { get; set; } = string.Empty;

    /// <summary>Текст домашнего задания.</summary>
    public string HomeworkText { get; set; } = string.Empty;

    /// <summary>Дедлайн сдачи.</summary>
    public DateTime DueDate { get; set; }

    /// <summary>Признак выполнения задания.</summary>
    public bool IsDone { get; set; }

    /// <summary>Чат пользователя (для фильтрации, если нужно).</summary>
    public long ChatId { get; set; }

    /// <summary>Отображаемый статус задания.</summary>
    public string StatusText => IsDone ? "✅ Сделано" : "❌ Не сделано";
}
