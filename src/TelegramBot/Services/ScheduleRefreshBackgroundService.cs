using System.Text.Json;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Entities;
using ScheduleApp.Parser.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ScheduleApp.TelegramBot.Services;

/// <summary>
/// Фоновый сервис: раз в час парсит расписание с сайта (с ротацией прокси)
/// и сохраняет снимок в SQLite. Бот использует этот снимок для генерации фото.
/// </summary>
public class ScheduleRefreshBackgroundService : BackgroundService
{
    private readonly MarsRuScheduleParser _parser;
    private readonly ScheduleAppDbContext _db;
    private readonly ILogger<ScheduleRefreshBackgroundService> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(1);

    public ScheduleRefreshBackgroundService(
        MarsRuScheduleParser parser,
        ScheduleAppDbContext db,
        ILogger<ScheduleRefreshBackgroundService> logger)
    {
        _parser = parser;
        _db = db;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Фоновый сервис обновления расписания запущен. Интервал: {Interval}", _interval);

        // Сразу делаем первую попытку при запуске
        await TryRefreshAsync(stoppingToken);

        using var timer = new PeriodicTimer(_interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
                await TryRefreshAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка в цикле обновления расписания");
            }
        }
    }

    private async Task TryRefreshAsync(CancellationToken ct)
    {
        var groupId = "1331";
        _logger.LogInformation("Начало обновления расписания группы {GroupId}", groupId);

        try
        {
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

            _logger.LogInformation("Расписание обновлено: {Count} занятий, группа {GroupId}", lessons.Count, groupId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось обновить расписание группы {GroupId}. Будет использовано последнее сохранённое.", groupId);
        }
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
