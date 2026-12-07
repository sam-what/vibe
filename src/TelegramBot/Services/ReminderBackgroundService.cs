using System.Text.Json;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Entities;
using ScheduleApp.Parser.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace ScheduleApp.TelegramBot.Services;

/// <summary>
/// Фоновый сервис напоминаний: каждую минуту проверяет ближайшие пары
/// и славет уведомления пользователям за N минут до начала.
/// Также раз в сутки обновляет расписание с сайта.
/// </summary>
public class ReminderBackgroundService : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly ScheduleAppDbContext _db;
    private readonly HomeworkService _homeworkService;
    private readonly MarsRuScheduleParser _parser;
    private readonly ILogger<ReminderBackgroundService> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(1);

    public ReminderBackgroundService(
        ITelegramBotClient botClient,
        ScheduleAppDbContext db,
        HomeworkService homeworkService,
        MarsRuScheduleParser parser,
        ILogger<ReminderBackgroundService> logger)
    {
        _botClient = botClient;
        _db = db;
        _homeworkService = homeworkService;
        _parser = parser;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Фоновый сервис напоминаний запущен.");

        // Периодическая проверка напоминаний
        using var timer = new PeriodicTimer(_checkInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckUpcomingLessonsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при проверке ближайших пар");
            }

            try
            {
                await CheckPendingHomeworkAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при проверке невыполненного ДЗ");
            }

            // Автообновление расписания раз в 24 часа (в фоновом режиме)
            try
            {
                await AutoRefreshScheduleAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при автообновлении расписания");
            }

            await timer.WaitForNextTickAsync(stoppingToken);
        }
    }

    /// <summary>
    /// Проверить ближайшие пары и отправить уведомления за N минут до начала.
    /// </summary>
    private async Task CheckUpcomingLessonsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var today = DateTime.Today;

        // Получаем все снимки расписания из БД
        var snapshots = _db.ScheduleSnapshots
            .OrderByDescending(s => s.LoadedAt)
            .Take(5)
            .ToList();

        if (snapshots.Count == 0)
            return;

        var latestSnapshot = snapshots.First();
        List<Lesson> lessons;
        try
        {
            lessons = JsonSerializer.Deserialize<List<Lesson>>(latestSnapshot.JsonData) ?? new List<Lesson>();
        }
        catch
        {
            return;
        }

        if (lessons.Count == 0)
            return;

        // Находим пары, которые начнутся в ближайшее время (в окне уведомлений)
        var upcomingLessons = lessons
            .Where(l => l.StartTime > now && l.StartTime <= now.AddMinutes(60))
            .OrderBy(l => l.StartTime)
            .ToList();

        foreach (var lesson in upcomingLessons)
        {
            // Получаем всех пользователей этой группы
            var users = _db.TelegramUsers
                .Where(u => u.GroupId == latestSnapshot.GroupId && u.NotificationsEnabled)
                .ToList();

            foreach (var user in users)
            {
                int notifyBefore = user.NotifyBeforeMinutes;
                var minutesBeforeStart = (lesson.StartTime - now).TotalMinutes;

                // Уведомляем за NotifyBeforeMinutes минут до начала
                if (minutesBeforeStart <= notifyBefore && minutesBeforeStart > notifyBefore - 1)
                {
                    await SendLessonReminderAsync(user.ChatId, lesson, notifyBefore, ct);
                }
            }
        }
    }

    /// <summary>
    /// Проверить невыполненное ДЗ и напомнить о дедлайне.
    /// </summary>
    private async Task CheckPendingHomeworkAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var tomorrow = now.AddDays(1).Date;

        // ДЗ, которое нужно сдать сегодня или завтра, и ещё не сделано
        var pendingHw = _db.HomeworkReminders
            .Where(h => !h.IsDone && h.DueDate.Date >= now.Date && h.DueDate.Date <= tomorrow)
            .ToList();

        foreach (var hw in pendingHw)
        {
            var user = _db.TelegramUsers.FirstOrDefault(u => u.ChatId == hw.ChatId);
            if (user is null || !user.NotificationsEnabled)
                continue;

            var hoursLeft = (hw.DueDate - now).TotalHours;

            // Напоминаем за 24 часа и за 1 час до дедлайна
            if (hoursLeft > 23 && hoursLeft < 25)
            {
                await _botClient.SendMessage(
                    hw.ChatId,
                    $"⏰ Напоминание о ДЗ!\n\n" +
                    $"📚 Предмет: {hw.SubjectTitle}\n" +
                    $"📝 Задание: {hw.HomeworkText}\n" +
                    $"📅 Сдача: {hw.DueDate:dd.MM.yyyy HH:mm}\n\n" +
                    $"Не забудьте подготовиться!",
                    cancellationToken: ct);
            }
            else if (hoursLeft > 0.9 && hoursLeft < 1.1)
            {
                await _botClient.SendMessage(
                    hw.ChatId,
                    $"🚨 ДЗ через 1 час!\n\n" +
                    $"📚 Предмет: {hw.SubjectTitle}\n" +
                    $"📝 Задание: {hw.HomeworkText}\n" +
                    $"📅 Сдача: {hw.DueDate:dd.MM.yyyy HH:mm}",
                    cancellationToken: ct);
            }
        }
    }

    /// <summary>
    /// Автообновление расписания с сайта раз в 24 часа.
    /// </summary>
    private async Task AutoRefreshScheduleAsync(CancellationToken ct)
    {
        var lastSnapshot = _db.ScheduleSnapshots
            .OrderByDescending(s => s.LoadedAt)
            .FirstOrDefault();

        // Обновляем только если снимка нет или он старше 24 часов
        if (lastSnapshot is not null && 
            (DateTime.UtcNow - lastSnapshot.LoadedAt).TotalHours < 24)
        {
            return;
        }

        var groupId = lastSnapshot?.GroupId ?? "1331";

        try
        {
            _logger.LogInformation("Автообновление расписания для группы {GroupId}", groupId);
            var groupDto = await _parser.ParseScheduleAsync(int.Parse(groupId), ct);

            var lessons = MapGroupDtoToLessons(groupDto);
            var json = JsonSerializer.Serialize(lessons);

            _db.ScheduleSnapshots.Add(new ScheduleSnapshot
            {
                GroupId = groupId,
                JsonData = json,
                LoadedAt = DateTime.UtcNow
            });
            _db.SaveChanges();

            _logger.LogInformation("Расписание автоматически обновлено: {Count} занятий", lessons.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось автоматически обновить расписание");
        }
    }

    /// <summary>
    /// Отправить уведомление о ближайшей паре пользователю.
    /// </summary>
    private async Task SendLessonReminderAsync(long chatId, ScheduleApp.Shared.Entities.Lesson lesson, int notifyBeforeMinutes, CancellationToken ct)
    {
        var dayName = lesson.StartTime.DayOfWeek switch
        {
            DayOfWeek.Monday => "понедельник",
            DayOfWeek.Tuesday => "вторник",
            DayOfWeek.Wednesday => "среда",
            DayOfWeek.Thursday => "четверг",
            DayOfWeek.Friday => "пятница",
            DayOfWeek.Saturday => "суббота",
            DayOfWeek.Sunday => "воскресенье",
            _ => "неизвестный день"
        };

        var text = $"🔔 Начало пары через {notifyBeforeMinutes} мин!\n\n" +
                   $"📚 {lesson.SubjectTitle}\n" +
                   $"🕒 {lesson.StartTime:HH:mm} – {lesson.EndTime:HH:mm}\n" +
                   $"📍 {lesson.Location}\n" +
                   $"👨‍🏫 {lesson.TeacherName}\n" +
                   $"📅 {dayName}, {lesson.StartTime:dd.MM}";

        if (!string.IsNullOrEmpty(lesson.LessonType))
            text += $"\n📋 {lesson.LessonType}";

        // Добавляем информацию о ДЗ если есть
        var hw = _db.HomeworkReminders
            .FirstOrDefault(h => !h.IsDone && h.SubjectTitle == lesson.SubjectTitle && h.DueDate.Date == lesson.StartTime.Date);
        if (hw is not null)
        {
            text += $"\n\n⚠ ДЗ: {hw.HomeworkText}";
        }

        await _botClient.SendMessage(chatId, text, cancellationToken: ct);
    }

    private static List<ScheduleApp.Shared.Entities.Lesson> MapGroupDtoToLessons(ScheduleApp.Shared.Models.GroupScheduleDto dto)
    {
        var lessons = new List<ScheduleApp.Shared.Entities.Lesson>();
        foreach (var day in dto.WeekLessons)
        {
            if (!DateOnly.TryParse(day.Date, out var lessonDate)) continue;
            int dayOfWeekInt = (int)lessonDate.DayOfWeek == 0 ? 7 : (int)lessonDate.DayOfWeek;
            var dow = (DayOfWeek)dayOfWeekInt;

            foreach (var lesson in day.Lessons)
            {
                TimeSpan startTime = TimeSpan.Parse(lesson.Time.Start);
                TimeSpan endTime = TimeSpan.Parse(lesson.Time.End);

                lessons.Add(new ScheduleApp.Shared.Entities.Lesson
                {
                    SubjectUid = lesson.Subject.Uid,
                    SubjectTitle = lesson.Subject.Title,
                    Location = lesson.Location?.Title ?? string.Empty,
                    StartTime = lessonDate.ToDateTime(TimeOnly.FromTimeSpan(startTime)),
                    EndTime = lessonDate.ToDateTime(TimeOnly.FromTimeSpan(endTime)),
                    DayOfWeek = dow,
                    GroupId = dto.Group.Id,
                    TeacherName = lesson.Teacher?.FullName ?? string.Empty,
                    LessonType = lesson.Lesson?.Type?.Title ?? string.Empty
                });
            }
        }
        return lessons;
    }
}
