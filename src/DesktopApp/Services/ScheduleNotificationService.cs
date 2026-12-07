using Microsoft.EntityFrameworkCore;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Entities;
using ScheduleApp.Shared.Repositories;
using ScheduleApp.Shared.Services;

namespace ScheduleApp.DesktopApp.Services;

/// <summary>
/// Сервис уведомлений о ближайших парах.
/// При запуске загружает последнее расписание из БД, затем проверяет предстоящие занятия
/// и напоминает за настроенное количество минут до начала.
/// </summary>
public class ScheduleNotificationService
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IReminderSettingsService _settingsService;
    private readonly INotificationService _notificationService;
    private readonly ScheduleAppDbContext _db;

    // Ключи уже показанных уведомлений за текущий сеанс, чтобы не дублировать тосты.
    private readonly HashSet<string> _notifiedLessonKeys = new();

    public ScheduleNotificationService(
        IScheduleRepository scheduleRepository,
        IReminderSettingsService settingsService,
        INotificationService notificationService,
        ScheduleAppDbContext db)
    {
        _scheduleRepository = scheduleRepository;
        _settingsService = settingsService;
        _notificationService = notificationService;
        _db = db;
    }

    /// <summary>
    /// Инициализация при запуске приложения: загружает последнее расписание из БД (если есть).
    /// </summary>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var snapshot = await _scheduleRepository.GetLastSnapshotAsync(ct: ct);
        if (snapshot is null)
        {
            ConsoleLogger.Info("Расписание в БД не найдено. Уведомления о парах недоступны до первой загрузки.");
            return;
        }

        ConsoleLogger.Info($"Загружено расписание из БД (группа: {snapshot.GroupId}, загружено: {snapshot.LoadedAt:yyyy-MM-dd HH:mm}).");
    }

    /// <summary>
    /// Проверить ближайшие пары и показать уведомления за N минут до начала.
    /// Вызывать периодически (например, раз в минуту) из таймера приложения.
    /// </summary>
    public async Task CheckAndNotifyAsync(CancellationToken ct = default)
    {
        var settings = await _settingsService.GetSettingsAsync(ct);
        if (!settings.IsEnabled)
        {
            return;
        }

        var snapshot = await _scheduleRepository.GetLastSnapshotAsync(ct: ct);
        if (snapshot is null)
        {
            return;
        }

        var lessons = ScheduleJsonParser.ParseLessons(snapshot.JsonData).ToList();
        var now = DateTime.UtcNow;

        foreach (var lesson in lessons)
        {
            var minutesUntilStart = (lesson.StartTime - now).TotalMinutes;
            var key = $"{lesson.SubjectUid}:{lesson.StartTime:yyyy-MM-ddTHH:mm}";
            if (minutesUntilStart >= settings.NotifyBeforeMinutes &&
                minutesUntilStart < settings.NotifyBeforeMinutes + 1 &&
                !_notifiedLessonKeys.Contains(key))
            {
                var message = ReminderFormatter.Format(
                    settings.Template,
                    lesson.SubjectTitle,
                    lesson.Location,
                    lesson.StartTime,
                    settings.NotifyBeforeMinutes);

                await _notificationService.ShowAsync("Напоминание о паре", message, ct);

                _notifiedLessonKeys.Add(key);
                ConsoleLogger.Info($"Уведомление отправлено: {message}");
            }
        }
    }
}
