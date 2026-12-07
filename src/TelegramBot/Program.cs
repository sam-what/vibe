using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Services;
using ScheduleApp.TelegramBot.Services;
using ScheduleApp.Parser.Services;
using Telegram.Bot;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables();

var botToken = builder.Configuration["TelegramBot:BotToken"]
    ?? Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")
    ?? throw new InvalidOperationException(
        "Не задан токен бота. Укажите TELEGRAM_BOT_TOKEN.");

builder.Services.AddSingleton<ITelegramBotClient>(sp => new TelegramBotClient(botToken));

// Прокси-ротатор (из переменной окружения PROXY_LIST)
var proxyList = builder.Configuration["PROXY_LIST"] ?? Environment.GetEnvironmentVariable("PROXY_LIST");
builder.Services.AddSingleton<ProxyRotator>(sp => new ProxyRotator(
    sp.GetRequiredService<ILogger<ProxyRotator>>(),
    proxyList));

builder.Services.AddHttpClient();

// Путь к SQLite БД.
var dbPath = builder.Configuration["TelegramBot:DbPath"] ?? "Data/scheduleapp.db";
var dbDir = Path.GetDirectoryName(dbPath);
if (!string.IsNullOrEmpty(dbDir))
    Directory.CreateDirectory(dbDir);

builder.Services.AddDbContext<ScheduleAppDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

// Парсер с поддержкой прокси.
builder.Services.AddSingleton<MarsRuScheduleParser>();

// Сервисы бота.
builder.Services.AddSingleton<ScheduleImageGenerator>();
builder.Services.AddHostedService<TelegramBotService>();

// Фоновое обновление расписания раз в час (с прокси).
builder.Services.AddHostedService<ScheduleRefreshBackgroundService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ScheduleAppDbContext>();
    db.Database.EnsureCreated();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("База данных SQLite готова: {DbPath}", dbPath);
}

await app.RunAsync();
