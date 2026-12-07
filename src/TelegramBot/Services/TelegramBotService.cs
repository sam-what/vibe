using System.Collections.Generic;
using System.Linq;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Entities;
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
    private readonly ILogger<TelegramBotService> _logger;

    // Временное состояние пользователя: ожидаем ввод текста ДЗ после выбора предмета.
    // Ключ — chatId, значение — SubjectUid предмета, к которому добавляем ДЗ.
    private static readonly Dictionary<long, string> _awaitingHomeworkInput = new();

    public TelegramBotService(
        ITelegramBotClient botClient,
        ScheduleAppDbContext db,
        HomeworkService homeworkService,
        ScheduleImageGenerator imageGenerator,
        ILogger<TelegramBotService> logger)
    {
        _botClient = botClient;
        _db = db;
        _homeworkService = homeworkService;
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



    /// <summary>Обработка входящего сообщения (команда или текст).</summary>
    public async Task HandleMessageAsync(Message message, CancellationToken ct)
    {
        if (message.Text is not { } text)
            return;

        var chatId = message.Chat.Id;
        var userName = message.Chat.Username ?? message.Chat.FirstName ?? string.Empty;

        // Регистрация пользователя в общей БД (хранение chatId для рассылок).
        EnsureUser(chatId, userName);

        if (text.StartsWith('/'))
        {
            await HandleCommandAsync(message, text, ct);
            return;
        }

        // Если пользователь вводит текст ДЗ (ожидание после кнопки/команды).
        if (_awaitingHomeworkInput.TryGetValue(chatId, out var subjectUid))
        {
            _awaitingHomeworkInput.Remove(chatId);
            await HandleHomeworkTextInputAsync(chatId, subjectUid, text, ct);
            return;
        }

        await _botClient.SendMessage(
            chatId,
            "👋 Используйте кнопки меню или напишите /start для справки.",
            cancellationToken: ct);
    }

    /// <summary>Обработка callback-запросов от inline-кнопок.</summary>
    public async Task HandleCallbackQueryAsync(CallbackQuery callback, CancellationToken ct)
    {
        if (callback.Message is null || callback.Data is null)
            return;

        var chatId = callback.Message.Chat.Id;
        var messageId = callback.Message.MessageId;
        var data = callback.Data;

        // Сначала подтверждаем получение callback (убираем "часики" у кнопки).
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
            case "hw_done":
            case "hw_pending":
                // Обработка вида: hw_done:<id> или hw_pending:<id>
                if (data.Contains(':'))
                {
                    var parts = data.Split(':');
                    var action = parts[0];
                    var homeworkId = int.Parse(parts[1]);
                    await ToggleHomeworkDoneAsync(chatId, messageId, homeworkId, action == "hw_done", ct);
                }
                break;
            case "hw_add":
                // Переходим в режим ввода текста ДЗ.
                _awaitingHomeworkInput[chatId] = string.Empty; // будем уточлять предмет
                await _botClient.SendMessage(
                    chatId,
                    "✏ Напишите название предмета и текст ДЗ в формате:\nПредмет | Текст ДЗ\n\nПример: Математика | решить уравнения №5",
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
                InlineKeyboardButton.WithCallbackData("⚙ Настройки формата", "menu_settings"),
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
            /homework — список домашних заданий с кнопками ✅/❌
            /settings — настройки формата уведомлений

            Для добавления ДЗ выберите "Добавить ДЗ" в меню ДЗ
            и напишите: Предмет | Текст задания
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
                   $"Плейсхолдеры шаблона: {{subject}}, {{time}}, {{location}}";
        await _botClient.SendMessage(chatId, text, cancellationToken: ct);
    }

    #endregion

    #region Расписание (изображение)

    private async Task SendWeeklyScheduleImageAsync(long chatId, CancellationToken ct)
    {
        var user = EnsureUser(chatId, null);
        var groupId = user.GroupId;

        // Получаем занятия из сохранённого снимка расписания (последний сохранённый).
        var snapshot = _db.ScheduleSnapshots
            .FirstOrDefault();

        List<ScheduleApp.Shared.Entities.Lesson> lessons;
        if (snapshot is not null && !string.IsNullOrWhiteSpace(snapshot.JsonData))
        {
            lessons = System.Text.Json.JsonSerializer.Deserialize<List<ScheduleApp.Shared.Entities.Lesson>>(snapshot.JsonData)
                ?? new List<ScheduleApp.Shared.Entities.Lesson>();
        }
        else
        {
            lessons = new List<ScheduleApp.Shared.Entities.Lesson>();
        }

        // Если расписание пустое — генерируем демо-данные для проверки.
        if (lessons.Count == 0)
        {
            lessons = SeedDemoLessons();
        }

        var imageBytes = _imageGenerator.Generate(groupId, lessons);

        using var stream = new MemoryStream(imageBytes);
        await _botClient.SendPhoto(
            chatId,
            new InputFileStream(stream, "schedule.png"),
            caption: $"📅 Расписание группы {groupId} на неделю",
            cancellationToken: ct);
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
                    InlineKeyboardButton.WithCallbackData("⬅ Назад", "menu_help")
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

    private async Task ToggleHomeworkDoneAsync(long chatId, int? messageId, int homeworkId, bool isDone, CancellationToken ct)
    {
        var success = _homeworkService.SetDone(homeworkId, isDone);
        if (!success)
        {
            await _botClient.SendMessage(chatId, "⚠ Не удалось обновить статус ДЗ.", cancellationToken: ct);
            return;
        }

        // Обновляем список с новыми статусами.
        await SendHomeworkListAsync(chatId, messageId, ct);
    }

    private async Task HandleHomeworkTextInputAsync(long chatId, string subjectUid, string text, CancellationToken ct)
    {
        // Ожидаем формат: Предмет | Текст ДЗ
        var parts = text.Split('|', 2);
        if (parts.Length < 2)
        {
            await _botClient.SendMessage(
                chatId,
                "⚠ Неверный формат. Используйте: Предмет | Текст ДЗ\nПример: Математика | решить уравнения №5",
                cancellationToken: ct);
            return;
        }

        var subjectTitle = parts[0].Trim();
        var homeworkText = parts[1].Trim();
        var dueDate = DateTime.Today.AddDays(7); // дедлайн через неделю по умолчанию

        var user = EnsureUser(chatId, null);
        var success = _homeworkService.AddHomework(user.GroupId, subjectTitle, homeworkText, dueDate, chatId);

        if (success)
        {
            await _botClient.SendMessage(
                chatId,
                $"✅ ДЗ добавлено к предмету «{subjectTitle}»:\n{homeworkText}\n📅 Дедлайн: {dueDate:dd.MM.yyyy}",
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

    #endregion

    #region Пользователи (хранение chatId в SQLite)

    /// <summary>
    /// Зарегистрировать пользователя в общей БД (или вернуть существующего).
    /// Используется для рассылки уведомлений о парах и ДЗ.
    /// </summary>
    private ScheduleApp.Shared.Entities.TelegramUser EnsureUser(long chatId, string? userName)
    {
        var user = _db.TelegramUsers.FirstOrDefault(u => u.ChatId == chatId);
        if (user is null)
        {
            user = new ScheduleApp.Shared.Entities.TelegramUser
            {
                ChatId = chatId,
                UserName = userName ?? string.Empty,
                GroupId = "1331", // по умолчанию, можно изменить через настройки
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

/// <summary>
/// Обработчик обновлений Telegram (реализация IUpdateHandler из Telegram.Bot.Polling).
/// Перенаправляет сообщения и callback-запросы в TelegramBotService.
/// </summary>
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


