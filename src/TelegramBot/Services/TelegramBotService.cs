using System.Text.Json;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Entities;
using ScheduleApp.Parser.Services;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using Telegram.Bot.Polling;

namespace ScheduleApp.TelegramBot.Services;

/// <summary>
/// Основной сервис Telegram-бота: только /start и /schedule (парсинг сайта + фото расписания на неделю).
/// </summary>
public class TelegramBotService : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly ScheduleAppDbContext _db;
    private readonly MarsRuScheduleParser _parser;
    private readonly ScheduleImageGenerator _imageGenerator;
    private readonly ILogger<TelegramBotService> _logger;

    public TelegramBotService(
        ITelegramBotClient botClient,
        ScheduleAppDbContext db,
        MarsRuScheduleParser parser,
        ScheduleImageGenerator imageGenerator,
        ILogger<TelegramBotService> logger)
    {
        _botClient = botClient;
        _db = db;
        _parser = parser;
        _imageGenerator = imageGenerator;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await _botClient.GetMe(stoppingToken);
        _logger.LogInformation("Telegram-бот запущен: @{Username} (ID: {Id})", me.Username, me.Id);

        _botClient.StartReceiving(
            new BotUpdateHandler(this),
            cancellationToken: stoppingToken);
    }

    public async Task HandleMessageAsync(Message message, CancellationToken ct)
    {
        if (message.Text is not { } text)
            return;

        var chatId = message.Chat.Id;
        var userName = message.Chat.Username ?? message.Chat.FirstName ?? string.Empty;

        EnsureUser(chatId, userName);

        if (text.StartsWith('/'))
        {
            await HandleCommandAsync(message, text, ct);
            return;
        }

        await _botClient.SendMessage(
            chatId,
            "👋 Используйте кнопку «📅 Расписание на неделю» или напишите /schedule.",
            cancellationToken: ct);
    }

    public async Task HandleCallbackQueryAsync(CallbackQuery callback, CancellationToken ct)
    {
        if (callback.Message is null || callback.Data is null)
            return;

        var chatId = callback.Message.Chat.Id;
        var data = callback.Data;

        await _botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);

        if (data == "menu_schedule")
        {
            await SendWeeklyScheduleAsync(chatId, ct);
        }
    }

    private async Task HandleCommandAsync(Message message, string text, CancellationToken ct)
    {
        var chatId = message.Chat.Id;
        var command = text.Split(' ')[0].ToLowerInvariant();

        switch (command)
        {
            case "/start":
                await SendStartMenuAsync(chatId, ct);
                break;
            case "/schedule":
                await SendWeeklyScheduleAsync(chatId, ct);
                break;
            default:
                await _botClient.SendMessage(
                    chatId,
                    "❓ Неизвестная команда. Напишите /start для справки.",
                    cancellationToken: ct);
                break;
        }
    }

    private async Task SendStartMenuAsync(long chatId, CancellationToken ct)
    {
        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new []
            {
                InlineKeyboardButton.WithCallbackData("📅 Расписание на неделю", "menu_schedule"),
            }
        });

        var text = """
            Добро пожаловать в ScheduleApp Telegram-бот! 👋

            Нажмите кнопку ниже, чтобы получить расписание группы на неделю с сайта университета.
            """;

        await _botClient.SendMessage(chatId, text, replyMarkup: keyboard, cancellationToken: ct);
    }

    private async Task SendWeeklyScheduleAsync(long chatId, CancellationToken ct)
    {
        var user = EnsureUser(chatId, null);
        var groupId = user.GroupId;

        _logger.LogInformation("Парсинг расписания для группы {GroupId} по запросу пользователя {ChatId}", groupId, chatId);

        try
        {
            var groupDto = await _parser.ParseScheduleAsync(int.Parse(groupId), ct);

            var lessons = MapGroupDtoToLessons(groupDto);

            // Сохраняем снимок в БД
            var json = System.Text.Json.JsonSerializer.Serialize(lessons);
            _db.ScheduleSnapshots.Add(new ScheduleSnapshot
            {
                GroupId = groupId,
                JsonData = json,
                LoadedAt = DateTime.UtcNow
            });
            _db.SaveChanges();

            var imageBytes = _imageGenerator.Generate(groupId, lessons);

            using var stream = new MemoryStream(imageBytes);
            await _botClient.SendPhoto(
                chatId,
                new InputFileStream(stream, "schedule.png"),
                caption: $"📅 Расписание группы {groupId} на неделю",
                cancellationToken: ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось загрузить расписание для группы {GroupId}", groupId);
            await _botClient.SendMessage(
                chatId,
                $"⚠ Не удалось загрузить расписание с сайта.\nОшибка: {ex.Message}",
                cancellationToken: ct);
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

    private ScheduleApp.Shared.Entities.TelegramUser EnsureUser(long chatId, string? userName)
    {
        var user = _db.TelegramUsers.FirstOrDefault(u => u.ChatId == chatId);
        if (user is null)
        {
            user = new ScheduleApp.Shared.Entities.TelegramUser
            {
                ChatId = chatId,
                UserName = userName ?? string.Empty,
                GroupId = "1331",
                UpdatedAt = DateTime.UtcNow
            };
            _db.TelegramUsers.Add(user);
            _db.SaveChanges();
        }
        else if (!string.IsNullOrEmpty(userName) && user.UserName != userName)
        {
            user.UserName = userName;
            user.UpdatedAt = DateTime.UtcNow;
            _db.SaveChanges();
        }
        return user;
    }
}

internal class BotUpdateHandler : IUpdateHandler
{
    private readonly TelegramBotService _service;

    public BotUpdateHandler(TelegramBotService service) => _service = service;

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is { } message)
            await _service.HandleMessageAsync(message, cancellationToken);
        else if (update.CallbackQuery is { } callback)
            await _service.HandleCallbackQueryAsync(callback, cancellationToken);
    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource handleErrorSource, CancellationToken cancellationToken)
    {
        Console.WriteLine($"Ошибка поллинга Telegram ({handleErrorSource}): {exception.Message}");
        return Task.CompletedTask;
    }
}
