using ScheduleApp.Shared.Entities;

namespace ScheduleApp.Shared.Repositories;

/// <summary>
/// Репозиторий снимков расписания.
/// </summary>
public interface IScheduleRepository
{
    /// <summary>Сохранить новый снимок расписания.</summary>
    Task SaveSnapshotAsync(ScheduleSnapshot snapshot, CancellationToken ct = default);

    /// <summary>Получить последний снимок для группы (или общий dernier, если groupId не задан).</summary>
    Task<ScheduleSnapshot?> GetLastSnapshotAsync(string? groupId = null, CancellationToken ct = default);
}

/// <summary>
/// Репозиторий заметок по предметам.
/// </summary>
public interface INoteRepository
{
    /// <summary>Добавить новую заметку.</summary>
    Task AddNoteAsync(SubjectNote note, CancellationToken ct = default);

    /// <summary>Получить заметку по идентификатору предмета.</summary>
    Task<SubjectNote?> GetNoteAsync(string subjectUid, CancellationToken ct = default);

    /// <summary>Обновить существующую заметку.</summary>
    Task UpdateNoteAsync(SubjectNote note, CancellationToken ct = default);
}

/// <summary>
/// Репозиторий напоминаний о домашнем задании.
/// </summary>
public interface IHomeworkRepository
{
    /// <summary>Добавить новое напоминание.</summary>
    Task AddReminderAsync(HomeworkReminder reminder, CancellationToken ct = default);

    /// <summary>Получить активные (не выполненные) напоминания.</summary>
    Task<IEnumerable<HomeworkReminder>> GetActiveRemindersAsync(CancellationToken ct = default);

    /// <summary>Пометить напоминание как выполненное по идентификатору.</summary>
    Task MarkDoneAsync(int reminderId, CancellationToken ct = default);
}

/// <summary>
/// Сервис настроек формата уведомления.
/// </summary>
public interface IReminderSettingsService
{
    /// <summary>Получить текущие настройки формата уведомления.</summary>
    Task<ReminderSetting> GetSettingsAsync(CancellationToken ct = default);

    /// <summary>Установить шаблон текста уведомления.</summary>
    Task SetTemplateAsync(string template, CancellationToken ct = default);

    /// <summary>Установить время уведомления до начала пары (минуты).</summary>
    Task SetNotifyBeforeMinutesAsync(int minutes, CancellationToken ct = default);

    /// <summary>Включить/выключить уведомления.</summary>
    Task SetEnabledAsync(bool isEnabled, CancellationToken ct = default);
}
