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
/// Основной сервис Telegram-бота: приём команд, inline-кнопки (callback_query),
/// генерация изображения расписания, управление ДЗ, настройки формата уведомлений.
/// Работает через долгое поллинг-соединение (Receiving updates).
/// </summary>
public class TelegramBotService : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly ScheduleAppDbContext _db;
    private readonly HomeworkService _homeworkService;
    private readonly ScheduleImageGenerator _imageGenerator;
    private readonly MarsRuScheduleParser _parser;
    private readonly ILogger<TelegramBotService> _logger;

    // Временное состояние пользователя для многошагового добавления ДЗ.
    private static readonly Dictionary<long, DayOfWeek> _awaitingHomeworkDay = new();
    private static readonly Dictionary<long, (DayOfWeek Day, string SubjectTitle)> _awaitingHomeworkSubject = new();

    public TelegramBotService(
        ITelegramBotClient botClient,
        ScheduleAppDbContext db,
        HomeworkService homeworkService,
        ScheduleImageGenerator imageGenerator,
        MarsRuScheduleParser parser,
        ILogger<TelegramBotService> logger)
    {
        _botClient = botClient;
        _db = db;
        _homeworkService = homeworkService;
        _imageGenerator = imageGenerator;
        _parser = parser;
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

        // Этап 2: ввод предмета после выбора дня недели.
        if (_awaitingHomeworkSubject.TryGetValue(chatId, out var pendingSubject))
        {
            _awaitingHomeworkSubject.Remove(chatId);
            await HandleHomeworkSubjectInputAsync(chatId, pendingSubject.Day, text.Trim(), ct);
            return;
        }

        // Этап 3: ввод текста ДЗ.
        if (_awaitingHomeworkDay.TryGetValue(chatId, out var pendingDay))
        {
            _awaitingHomeworkDay.Remove(chatId);
            await HandleHomeworkTextInputAsync(chatId, pendingDay, text.Trim(), ct);
            return;
        }

        await _botClient.SendMessage(
            chatId,
            "👋 Используйте кнопки меню или напишите /start для справки.",
            cancellationToken: ct);
    }

    public async Task HandleCallbackQueryAsync(CallbackQuery callback, CancellationToken ct)
    {
        if (callback.Message is null || callback.Data is null)
            return;

        var chatId = callback.Message.Chat.Id;
        var messageId = callback.Message.MessageId;
        var data = callback.Data;

        await _botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);

        switch (data)
        {
            case "menu_schedule":
                await SendWeeklyScheduleImageAsync(chatId, ct);
                break;
            case "menu_homework":
                await SendHomeworkListAsync(chatId, messageId, ct);
                break;
            case "menu_settings":
                await SendSettingsAsync(chatId, ct);
                break;
            case "menu_help":
                await SendHelpAsync(chatId, ct);
                break;
            case "menu_today":
                await SendTodayScheduleAsync(chatId, ct);
                break;
            case "menu_next":
                await SendNextLessonsAsync(chatId, ct);
                break;
            case "hw_done":
            case "hw_pending":
                if (data.Contains(':'))
                {
                    var parts = data.Split(':');
                    var action = parts[0];
                    var homeworkId = int.Parse(parts[1]);
                    await ToggleHomeworkDoneAsync(chatId, messageId, homeworkId, action == "hw_done", ct);
                }
                break;
            case "hw_add":
                await SendHomeworkDaySelection(chatId, ct);
                break;
            case "hw_day_mon":
            case "hw_day_tue":
            case "hw_day_wed":
            case "hw_day_thu":
            case "hw_day_fri":
            case "hw_day_sat":
            case "hw_day_sun":
                var day = data switch
                {
                    "hw_day_mon" => DayOfWeek.Monday,
                    "hw_day_tue" => DayOfWeek.Tuesday,
                    "hw_day_wed" => DayOfWeek.Wednesday,
                    "hw_day_thu" => DayOfWeek.Thursday,
                    "hw_day_fri" => DayOfWeek.Friday,
                    "hw_day_sat" => DayOfWeek.Saturday,
                    "hw_day_sun" => DayOfWeek.Sunday,
                    _ => DayOfWeek.Monday
                };
                _awaitingHomeworkDay[chatId] = day;
                var dayName = data switch
                {
                    "hw_day_mon" => "понедельник",
                    "hw_day_tue" => "вторник",
                    "hw_day_wed" => "среда",
                    "hw_day_thu" => "четверг",
                    "hw_day_fri" => "пятница",
                    "hw_day_sat" => "суббота",
                    "hw_day_sun" => "воскресенье",
                    _ => "понедельник"
                };
                await _botClient.SendMessage(
                    chatId,
                    $"📅 День: <b>{dayName}</b>\n\nТеперь напишите название предмета (например: Математика):",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Html,
                    cancellationToken: ct);
                break;
            case "hw_cancel":
                _awaitingHomeworkDay.Remove(chatId);
                _awaitingHomeworkSubject.Remove(chatId);
                await _botClient.SendMessage(
                    chatId,
                    "❌ Добавление ДЗ отменено.",
                    cancellationToken: ct);
                break;
            default:
                await _botClient.SendMessage(
                    chatId,
                    "❓ Неизвестное действие.",
                    cancellationToken: ct);
                break;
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
                await SendWeeklyScheduleImageAsync(chatId, ct);
                break;
            case "/today":
                await SendTodayScheduleAsync(chatId, ct);
                break;
            case "/next":
                await SendNextLessonsAsync(chatId, ct);
                break;
            case "/homework":
            case "/hw":
                await SendHomeworkListAsync(chatId, null, ct);
                break;
            case "/settings":
                await SendSettingsAsync(chatId, ct);
                break;
            case "/help":
                await SendHelpAsync(chatId, ct);
                break;
            default:
                await _botClient.SendMessage(
                    chatId,
                    "❓ Неизвестная команда. Напишите /start для справки.",
                    cancellationToken: ct);
                break;
        }
    }

    #region Сообщения и меню

    private async Task SendStartMenuAsync(long chatId, CancellationToken ct)
    {
        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new []
            {
                InlineKeyboardButton.WithCallbackData("📅 Расписание на неделю", "menu_schedule"),
                InlineKeyboardButton.WithCallbackData("📚 Домашнее задание", "menu_homework"),
            },
            new []
            {
                InlineKeyboardButton.WithCallbackData("📆 Сегодня", "menu_today"),
                InlineKeyboardButton.WithCallbackData("⏭ Ближайшие пары", "menu_next"),
            },
            new []
            {
                InlineKeyboardButton.WithCallbackData("⚙ Настройки", "menu_settings"),
                InlineKeyboardButton.WithCallbackData("❓ Помощь", "menu_help"),
            }
        });

        var text = """
            Добро пожаловать в ScheduleApp Telegram-бот! 👋

            Я помогу вам отслеживать расписание занятий и домашние задания.

            Выберите действие в меню ниже:
            """;

        await _botClient.SendMessage(chatId, text, replyMarkup: keyboard, cancellationToken: ct);
    }

    private async Task SendHelpAsync(long chatId, CancellationToken ct)
    {
        var text = """
            📋 Список команд:

            /start — главное меню с кнопками
            /schedule — расписание на неделю (изображение)
            /today — расписание на сегодня
            /next — ближайшие пары
            /homework — список домашних заданий ✅/❌
            /settings — настройки уведомлений

            Для добавления ДЗ выберите «Добавить ДЗ» → день недели → предмет → текст.
            ДЗ привяжется к ближайшей такой паре и покажется на фото расписания.
            """;
        await _botClient.SendMessage(chatId, text, cancellationToken: ct);
    }

    private async Task SendSettingsAsync(long chatId, CancellationToken ct)
    {
        var user = EnsureUser(chatId, null);
        var text = $"⚙ Настройки уведомлений:\n\n" +
                   $"Группа: {user.GroupId}\n" +
                   $"Шаблон: {user.FormatTemplate}\n" +
                   $"Уведомления: {(user.NotificationsEnabled ? "включены" : "выключены")}\n" +
                   $"Напоминать за: {user.NotifyBeforeMinutes} мин. до пары\n\n" +
                   $"Плейсхолдеры: {{subject}}, {{time}}, {{location}}";
        await _botClient.SendMessage(chatId, text, cancellationToken: ct);
    }

    #endregion

    #region Расписание (изображение)

    private async Task SendWeeklyScheduleImageAsync(long chatId, CancellationToken ct)
    {
        var user = EnsureUser(chatId, null);
        var groupId = user.GroupId;

        var lessons = await GetLessonsForGroupAsync(groupId, ct);
        var homeworks = _homeworkService.GetHomeworkList(groupId, chatId);

        var imageBytes = _imageGenerator.Generate(groupId, lessons, homeworks);

        using var stream = new MemoryStream(imageBytes);
        await _botClient.SendPhoto(
            chatId,
            new InputFileStream(stream, "schedule.png"),
            caption: $"📅 Расписание группы {groupId} на неделю",
            cancellationToken: ct);
    }

    private async Task SendTodayScheduleAsync(long chatId, CancellationToken ct)
    {
        var user = EnsureUser(chatId, null);
        var groupId = user.GroupId;

        var lessons = await GetLessonsForGroupAsync(groupId, ct);
        var today = DateTime.Today;
        var todayLessons = lessons
            .Where(l => l.StartTime.Date == today)
            .OrderBy(l => l.StartTime)
            .ToList();

        if (todayLessons.Count == 0)
        {
            await _botClient.SendMessage(
                chatId,
                $"📆 На сегодня ({today:dd.MM}) пар нет.",
                cancellationToken: ct);
            return;
        }

        var homeworks = _homeworkService.GetHomeworkList(groupId, chatId);
        var lines = todayLessons.Select(l =>
        {
            var hw = homeworks.FirstOrDefault(h =>
                !h.IsDone &&
                h.SubjectTitle.Equals(l.SubjectTitle, StringComparison.OrdinalIgnoreCase));
            var hwText = hw is not null ? $"\n   ⚠ ДЗ: {hw.HomeworkText}" : string.Empty;
            return $"🕒 {l.StartTime:HH:mm}–{l.EndTime:HH:mm}\n   📚 {l.SubjectTitle}\n   📍 {l.Location}{hwText}";
        });

        var text = $"📆 Расписание на сегодня ({today:dd.MM}):\n\n" + string.Join("\n\n", lines);
        await _botClient.SendMessage(chatId, text, cancellationToken: ct);
    }

    private async Task SendNextLessonsAsync(long chatId, CancellationToken ct)
    {
        var user = EnsureUser(chatId, null);
        var groupId = user.GroupId;

        var lessons = await GetLessonsForGroupAsync(groupId, ct);
        var now = DateTime.UtcNow;
        var nextLessons = lessons
            .Where(l => l.StartTime > now)
            .OrderBy(l => l.StartTime)
            .Take(5)
            .ToList();

        if (nextLessons.Count == 0)
        {
            await _botClient.SendMessage(
                chatId,
                "⏭ Ближайших пар нет.",
                cancellationToken: ct);
            return;
        }

        var homeworks = _homeworkService.GetHomeworkList(groupId, chatId);
        var lines = nextLessons.Select(l =>
        {
            var hw = homeworks.FirstOrDefault(h =>
                !h.IsDone &&
                h.SubjectTitle.Equals(l.SubjectTitle, StringComparison.OrdinalIgnoreCase));
            var hwText = hw is not null ? $"\n   ⚠ ДЗ: {hw.HomeworkText}" : string.Empty;
            return $"🕒 {l.StartTime:dd.MM HH:mm}–{l.EndTime:HH:mm}\n   📚 {l.SubjectTitle}\n   📍 {l.Location}{hwText}";
        });

        var text = $"⏭ Ближайшие пары:\n\n" + string.Join("\n\n", lines);
        await _botClient.SendMessage(chatId, text, cancellationToken: ct);
    }

    private async Task<List<ScheduleApp.Shared.Entities.Lesson>> GetLessonsForGroupAsync(string groupId, CancellationToken ct)
    {
        var snapshot = _db.ScheduleSnapshots
            .OrderByDescending(s => s.LoadedAt)
            .FirstOrDefault();

        List<ScheduleApp.Shared.Entities.Lesson> lessons;
        bool needFetch = false;

        if (snapshot is not null && !string.IsNullOrWhiteSpace(snapshot.JsonData))
        {
            lessons = JsonSerializer.Deserialize<List<ScheduleApp.Shared.Entities.Lesson>>(snapshot.JsonData)
                ?? new List<ScheduleApp.Shared.Entities.Lesson>();
        }
        else
        {
            lessons = new List<ScheduleApp.Shared.Entities.Lesson>();
            needFetch = true;
        }

        if (needFetch || lessons.Count == 0)
        {
            try
            {
                _logger.LogInformation("Загрузка расписания с сайта для группы {GroupId}", groupId);
                var groupDto = await _parser.ParseScheduleAsync(int.Parse(groupId), ct);
                lessons = MapGroupDtoToLessons(groupDto);

                var json = JsonSerializer.Serialize(lessons);
                _db.ScheduleSnapshots.Add(new ScheduleSnapshot
                {
                    GroupId = groupId,
                    JsonData = json,
                    LoadedAt = DateTime.UtcNow
                });
                _db.SaveChanges();

                _logger.LogInformation("Расписание загружено: {Count} занятий", lessons.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось загрузить расписание с сайта");
                if (lessons.Count == 0)
                    lessons = SeedDemoLessons();
            }
        }

        return lessons;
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

    private static List<ScheduleApp.Shared.Entities.Lesson> SeedDemoLessons()
    {
        var today = DateTime.Today;
        var monday = today.AddDays((int)DayOfWeek.Monday - (int)today.DayOfWeek);
        return new List<ScheduleApp.Shared.Entities.Lesson>
        {
            new()
            {
                SubjectUid = "math",
                SubjectTitle = "Математика",
                Location = "Ауд. 101",
                StartTime = monday.AddHours(9),
                EndTime = monday.AddHours(10).AddMinutes(30),
                DayOfWeek = DayOfWeek.Monday
            },
            new()
            {
                SubjectUid = "rus",
                SubjectTitle = "Русский язык",
                Location = "Ауд. 205",
                StartTime = monday.AddHours(11),
                EndTime = monday.AddHours(12).AddMinutes(30),
                DayOfWeek = DayOfWeek.Monday
            },
            new()
            {
                SubjectUid = "hist",
                SubjectTitle = "История",
                Location = "Ауд. 310",
                StartTime = monday.AddDays(1).AddHours(10),
                EndTime = monday.AddDays(1).AddHours(11).AddMinutes(30),
                DayOfWeek = DayOfWeek.Tuesday
            }
        };
    }

    #endregion

    #region Домашнее задание

    private async Task SendHomeworkListAsync(long chatId, int? messageId, CancellationToken ct)
    {
        var user = EnsureUser(chatId, null);
        var items = _homeworkService.GetHomeworkList(user.GroupId, chatId);

        if (items.Count == 0)
        {
            var text = "📭 Домашних заданий не найдено.\nДобавьте первое через кнопку «Добавить ДЗ».";
            if (messageId.HasValue)
                await _botClient.EditMessageText(chatId, messageId.Value, text, cancellationToken: ct);
            else
                await _botClient.SendMessage(chatId, text, cancellationToken: ct);
            return;
        }

        var lines = items.Select(h =>
        {
            var status = h.IsDone ? "✅" : "❌";
            var cbDone = h.IsDone ? $"hw_pending:{h.Id}" : $"hw_done:{h.Id}";
            return $"{status} {h.SubjectTitle} — {h.HomeworkText}\n   📅 {h.DueDate:dd.MM HH:mm}";
        });

        var textAll = "📚 Домашние задания:\n\n" + string.Join("\n\n", lines) +
                      "\n\nНажмите на предмет, чтобы сменить статус ✅/❌.";

        var keyboard = new InlineKeyboardMarkup(items
            .Select(h => new[]
            {
                InlineKeyboardButton.WithCallbackData(
                    $"{h.SubjectTitle} — {(h.IsDone ? "Сделано" : "Не сделано")}",
                    h.IsDone ? $"hw_pending:{h.Id}" : $"hw_done:{h.Id}")
            })
            .Concat(new[]
            {
                new []
                {
                    InlineKeyboardButton.WithCallbackData("➕ Добавить ДЗ", "hw_add"),
                    InlineKeyboardButton.WithCallbackData("❌ Отмена", "hw_cancel")
                }
            })
            .ToArray());

        if (messageId.HasValue)
        {
            await _botClient.EditMessageText(
                chatId, messageId.Value, textAll, replyMarkup: keyboard, cancellationToken: ct);
        }
        else
        {
            await _botClient.SendMessage(
                chatId, textAll, replyMarkup: keyboard, cancellationToken: ct);
        }
    }

    private async Task SendHomeworkDaySelection(long chatId, CancellationToken ct)
    {
        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new []
            {
                InlineKeyboardButton.WithCallbackData("Пн", "hw_day_mon"),
                InlineKeyboardButton.WithCallbackData("Вт", "hw_day_tue"),
                InlineKeyboardButton.WithCallbackData("Ср", "hw_day_wed"),
            },
            new []
            {
                InlineKeyboardButton.WithCallbackData("Чт", "hw_day_thu"),
                InlineKeyboardButton.WithCallbackData("Пт", "hw_day_fri"),
                InlineKeyboardButton.WithCallbackData("Сб", "hw_day_sat"),
            },
            new []
            {
                InlineKeyboardButton.WithCallbackData("Вс", "hw_day_sun"),
                InlineKeyboardButton.WithCallbackData("❌ Отмена", "hw_cancel")
            }
        });

        await _botClient.SendMessage(
            chatId,
            "📅 Выберите день недели для добавления ДЗ:",
            replyMarkup: keyboard,
            cancellationToken: ct);
    }

    private async Task HandleHomeworkSubjectInputAsync(long chatId, DayOfWeek day, string subjectTitle, CancellationToken ct)
    {
        var dayName = day switch
        {
            DayOfWeek.Monday => "понедельник",
            DayOfWeek.Tuesday => "вторник",
            DayOfWeek.Wednesday => "среда",
            DayOfWeek.Thursday => "четверг",
            DayOfWeek.Friday => "пятница",
            DayOfWeek.Saturday => "суббота",
            DayOfWeek.Sunday => "воскресенье",
            _ => "понедельник"
        };

        _awaitingHomeworkSubject[chatId] = (day, subjectTitle);

        await _botClient.SendMessage(
            chatId,
            $"📅 День: <b>{dayName}</b>\n📚 Предмет: <b>{subjectTitle}</b>\n\nТеперь напишите текст домашнего задания:",
            parseMode: Telegram.Bot.Types.Enums.ParseMode.Html,
            cancellationToken: ct);
    }

    private async Task HandleHomeworkTextInputAsync(long chatId, DayOfWeek day, string homeworkText, CancellationToken ct)
    {
        if (!_awaitingHomeworkSubject.TryGetValue(chatId, out var pending))
        {
            await _botClient.SendMessage(
                chatId,
                "⚠ Ошибка состояния. Начните добавление ДЗ заново.",
                cancellationToken: ct);
            return;
        }
        _awaitingHomeworkSubject.Remove(chatId);

        var subjectTitle = pending.SubjectTitle;
        var dueDate = HomeworkService.GetNextDateForDayOfWeek(day);

        var user = EnsureUser(chatId, null);
        var success = _homeworkService.AddHomework(user.GroupId, subjectTitle, homeworkText, dueDate, chatId);

        if (success)
        {
            await _botClient.SendMessage(
                chatId,
                $"✅ ДЗ добавлено!\n" +
                $"📅 День: {dueDate:dd.MM (dddd)}\n" +
                $"📚 Предмет: {subjectTitle}\n" +
                $"📝 Задание: {homeworkText}\n" +
                $"🔔 Будет показано на ближайшей такой паре.",
                parseMode: Telegram.Bot.Types.Enums.ParseMode.Html,
                cancellationToken: ct);
        }
        else
        {
            await _botClient.SendMessage(
                chatId,
                "⚠ Не удалось добавить ДЗ. Попробуйте позже.",
                cancellationToken: ct);
        }
    }

    private async Task ToggleHomeworkDoneAsync(long chatId, int? messageId, int homeworkId, bool isDone, CancellationToken ct)
    {
        var success = _homeworkService.SetDone(homeworkId, isDone);
        if (!success)
        {
            await _botClient.SendMessage(chatId, "⚠ Не удалось обновить статус ДЗ.", cancellationToken: ct);
            return;
        }

        await SendHomeworkListAsync(chatId, messageId, ct);
    }

    #endregion

    #region Пользователи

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
                FormatTemplate = "🔔 {subject}\n🕒 {time}\n📍 {location}",
                NotificationsEnabled = true,
                NotifyBeforeMinutes = 10,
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

    #endregion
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
