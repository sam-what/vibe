using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScheduleApp.Shared.Data;
using ScheduleApp.TelegramBot.Services;
using ScheduleApp.Parser.Services;
using Telegram.Bot;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables();

// Токен бота из конфигурации или переменной окружения TELEGRAM_BOT_TOKEN.
var botToken = builder.Configuration["TelegramBot:BotToken"]
    ?? Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")
    ?? throw new InvalidOperationException(
        "Не задан токен бота. Укажите TelegramBot:BotToken в appsettings.json или переменную TELEGRAM_BOT_TOKEN.");

builder.Services.AddSingleton<ITelegramBotClient>(sp => new TelegramBotClient(botToken));

// HttpClientFactory для парсера сайта.
builder.Services.AddHttpClient();

// Путь к SQLite БД.
var dbPath = builder.Configuration["TelegramBot:DbPath"] ?? "Data/scheduleapp.db";
var dbDir = Path.GetDirectoryName(dbPath);
if (!string.IsNullOrEmpty(dbDir))
    Directory.CreateDirectory(dbDir);

// Регистрация DbContext Shared (SQLite).
builder.Services.AddDbContext<ScheduleAppDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

// Парсер сайта marsu.ru.
builder.Services.AddSingleton<MarsRuScheduleParser>();

// Сервисы бота.
builder.Services.AddSingleton<HomeworkService>();
builder.Services.AddSingleton<ScheduleImageGenerator>();

// Фоновые сервисы: бот (polling) и напоминания (проверка пар + автообновление).
builder.Services.AddHostedService<TelegramBotService>();
builder.Services.AddHostedService<ReminderBackgroundService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ScheduleAppDbContext>();
    db.Database.EnsureCreated();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("База данных SQLite готова: {DbPath}", dbPath);
}

await app.RunAsync();
