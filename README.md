# ScheduleApp — Расписание занятий университета

Приложение для просмотра академического расписания с сайта https://kiosk.marsu.ru/timetable/1331/.
Разработано на .NET 10, C#. Интерфейс на русском языке.

**Главное приложение — Telegram-бот.** Пользователи получают расписание и управляют домашними заданиями через бота.
Десктопное WPF-приложение используется только для локальной разработки и тестирования на пользовательском ПК.

## Структура решения

| Проект | Тип | Target Framework | Роль |
|--------|-----|------------------|------|
| `ScheduleApp.Shared` | Библиотека классов | `net10.0` | Модели, DTO, интерфейсы (слой контрактов) |
| `ScheduleApp.Parser` | Библиотека классов | `net10.0` | Парсер сайта через AngleSharp |
| `ScheduleApp.DesktopApp` | WPF приложение | `net10.0-windows` | Локальная отладка парсера и БД (только разработка) |
| `ScheduleApp.TelegramBot` | Консольное приложение | `net10.0` | **ОСНОВНОЕ приложение** — Telegram-бот, хостится на сервере |

Решение: `ScheduleApp.sln` в корне репозитория.

## Предварительные требования

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10)
- Для TelegramBot: токен бота от [@BotFather](https://t.me/BotFather)
- Для DesktopApp (локальная отладка): Windows 10/11 с поддержкой WPF
- Для хостинга бота: доступ к VPS/облаку/PaaS (см. раздел «Где хостить бота»)

## Сборка

```bash
# Клонирование репозитория
git clone <url>
cd D:\Jarvis\git\projects\ScheduleApp

# Восстановление пакетов и сборка всех проектов
dotnet build ScheduleApp.sln -c Release

# Сборка только Telegram-бота (основное приложение)
dotnet build src/TelegramBot/ScheduleApp.TelegramBot.csproj -c Release

# Сборка DesktopApp (только для локальной отладки)
dotnet build src/DesktopApp/ScheduleApp.DesktopApp.csproj -c Release
```

## Запуск

### Telegram-бот (основное приложение, запускается на сервере)

```bash
dotnet run --project src/TelegramBot/ScheduleApp.TelegramBot.csproj -c Release
```

Перед запуском настройте токен бота (переменная окружения `TELEGRAM_BOT_TOKEN` или `appsettings.json`).

### Десктопное приложение WPF (только локальная отладка)

```bash
dotnet run --project src/DesktopApp/ScheduleApp.DesktopApp.csproj -c Release
```

Используется для проверки работы парсера и SQLite на пользовательском ПК перед деплоем бота.

## Тестирование

```bash
# Запуск всех тестов (папка tests/)
dotnet test tests/ -c Release --no-build
```

Тесты размещаются в отдельной папке `tests/` (xUnit / MSTest — на этапе реализации).

## Где хостить бота

Бот не запускается на пользовательском ПК. Он размещается на удалённом сервере и работает круглосуточно.

### Варианты хостинга

| Вариант | Плюсы | Минусы | Подходит для |
|---------|-------|--------|--------------|
| **VPS / VDS** (Timeweb, Selectel, Beget, DigitalOcean) | Полный контроль, фиксированная цена, можно запустить Docker | Нужно самому администрировать сервер, обновления ОС | Продакшен, если нужен полный контроль |
| **Railway.app** | Простой деплой из Git, авто-деплой, поддержка Docker, бесплатный тариз для старта | Платежная карта может понадобиться для проверки, лимиты на бесплатном тарифе | Быстрый старт, деплой из GitHub |
| **Render.com** | Бесплатный тариз, простой деплой из Git, Docker-поддержка | Бесплатный тариз «засыпает» после бездействия (нужен пинг) | Тестирование, небольшая нагрузка |
| **Azure App Service / AWS Elastic Beanstalk / Google Cloud Run** | Масштабируемость, интеграция с облаком | Дороже, сложнее настройка | Корпоративный масштаб |
| **Домашний сервер / Raspberry Pi** | Бесплатно, полный controle | Нужен статический IP, круглосуточный интернет, электричество | Хобби-проекты, локальная сеть |

### Рекомендация

Для старта рекомендуем **Railway.app** или **Render.com** — простой деплой из репозитория, не нужно администрировать сервер.
Если нужен полный контроль и фиксированные затраты — **VPS** (например, Timeweb или Selectel для российских пользователей).

Пример деплоя через Docker (для любого варианта):

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY src/TelegramBot/bin/Release/net10.0/publish/ .
ENTRYPOINT ["dotnet", "ScheduleApp.TelegramBot.dll"]
```

Переменные окружения на сервере:
- `TELEGRAM_BOT_TOKEN` — токен от @BotFather
- `ConnectionStrings__DefaultConnection` — строка подключения к SQLite (или путь к файлу `schedule.db`)

## Перенос / портативный запуск

**Важно:** основное приложение — Telegram-бот, он не портативный и не копируется на пользовательский ПК. Он разворачивается на сервере хостинга.

Десктопное WPF-приложение используется только для локальной отладки и не распространяется пользователям.

База данных SQLite бота (`schedule.db`) хранится на сервере хостинга в рабочей папке приложения. Резервное копирование файла БД — ответственность администратора хостинга.

## Планируемые NuGet-пакеты

| Пакет | Проект | Назначение |
|-------|--------|------------|
| AngleSharp | Parser | Парсинг HTML сайта kiosk.marsu.ru |
| Microsoft.EntityFrameworkCore.Sqlite | Shared / TelegramBot / DesktopApp | Локальная БД (расписание, заметки, ДЗ, подписки) |
| CommunityToolkit.Mvvm | DesktopApp | MVVM для WPF (отладка) |
| Telegram.Bot | TelegramBot | Telegram Bot API, инлайн-кнопки, CallbackQuery |
| SkiaSharp / SixLabors.ImageSharp | TelegramBot | Рендер расписания в изображение (фото на неделю) |
| Microsoft.Extensions.Hosting / Logging | TelegramBot / DesktopApp | DI и логирование |
| Microsoft.Toolkit.Uwp.Notifications | DesktopApp | Windows-уведомления (только для отладки на ПК) |

## Лицензия

Внутреннее приложение университета.
