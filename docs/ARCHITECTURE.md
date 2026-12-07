# Архитектура ScheduleApp

## 1. Общий обзор

Главное приложение — **Telegram-бот**. Пользователи получают расписание и управляют ДЗ через бота.
Десктопное WPF-приложение используется только для локальной разработки и тестирования парсера и БД на пользовательском ПК.

```
ScheduleApp.sln
├── src/
│   ├── Shared/          # Контракты: модели, DTO, интерфейсы (общий слой)
│   ├── Parser/          # Парсер сайта kiosk.marsu.ru (AngleSharp)
│   ├── DesktopApp/      # WPF — только локальная отладка парсера и БД
│   └── TelegramBot/     # Telegram-бот (Console) — ОСНОВНОЕ приложение, хостится на сервере
├── tests/               # Тесты (xUnit / MSTest)
├── docs/                # Документация
├── ScheduleApp.sln
└── README.md
```

## 2. Слои и проекты

### ScheduleApp.Shared — слой контрактов (net10.0)
Не зависит от UI, БД или парсера. Содержит:
- `Models/` — доменные модели: `Group`, `Lesson`, `Week`, `Teacher`, `Location`, `Subject`, `LessonTime`, `LessonType`, `WeekLessonDay`
- `DTOs/` — `ScheduleDto` для передачи между слоями; `NoteDto` для заметок/напоминаний; `HomeworkDto` для отслеживания ДЗ
- `Interfaces/` — `IScheduleParser`, `IScheduleRepository`, `INotificationService`, `IScheduleImageService`
- `Enums/` — `WeekType` (числитель/знаменатель), `HomeworkStatus` (сделано/не сделано/в процессе)
- `Exceptions/` — `ScheduleParserException`

### ScheduleApp.Parser — слой доступа к данным сайта (net10.0)
Парсит HTML https://kiosk.marsu.ru/timetable/1331/. Данные встроены в HTML в вызове:
`BX.Citrus.Vue.Component.GroupSchedule({...})` — JSON с полями `group.id`, `group.title`, `week`, `weekLessons[].date`, `weekLessons[].lessons[]` (time.start/end, lesson.type.title, groups, subject.uid/title, location.title, teacher.cn/post/unit).

- `Services/MarsRuScheduleParser.cs` — реализация `IScheduleParser` через AngleSharp
- `Models/ScheduleHtmlModel.cs` — промежуточные HTML-модели
- `Mappers/ScheduleMapper.cs` — маппинг HTML-моделей → `ScheduleDto`

### ScheduleApp.DesktopApp — WPF клиент (net10.0-windows)
Только для локальной разработки и тестирования на пользовательском ПК. Не выпускается в продакшен.
- `Views/` — `MainWindow.xaml` (отладка парсера, просмотр БД)
- `ViewModels/` — `MainViewModel.cs` (CommunityToolkit.Mvvm)
- `Services/` — реализации `IScheduleRepository` (SQLite), `INotificationService`
- `Data/` — контекст Entity Framework Core SQLite

### ScheduleApp.TelegramBot — Telegram-бот (net10.0) — ОСНОВНОЕ приложение
Консольное приложение, работает круглосуточно на удалённом сервере (VPS / облако / Railway / Render и т.д.).
- `Services/TelegramBotService.cs` — точка входа, обработка Update от Telegram Bot API
- `Services/ScheduleImageService.cs` — generación изображения расписания (фото на неделю)
- `Services/HomeworkService.cs` — отслеживание ДЗ с кнопками «сделано/не сделано»
- `Handlers/` — команды: `/start`, `/schedule`, `/group`, `/subscribe`, `/unsubscribe`, `/homework`
- Использует `Telegram.Bot` и общую `IScheduleRepository` (SQLite БД на сервере hosting-провайдера)

## 3. Поток данных (основной сценарий — Telegram-бот)

```
Сайт kiosk.marsu.ru
        │ HTTP GET HTML (периодически, по расписанию или по запросу)
        ▼
[Parser] AngleSharp → извлекает JSON из BX.Citrus.Vue.Component.GroupSchedule({...})
        │
        ▼ маппинг
[Shared] ScheduleDto (Group, Week, Lessons)
        │
        ▼ сохранение в кэш
[TelegramBot Repository]  (EF Core + SQLite на сервере хостинга)
        │
        ▼
Локальная БД (SQLite) на сервере хостинга
        │
        ▼
[TelegramBot] → отправка фото расписания пользователю в Telegram
        │
        ▼
[HomeworkService] → кнопки «сделано / не сделано» под каждым предметом
        │
        ▼
[INotificationService] → уведомления о ДЗ / напоминания в Telegram
```

1. Пользователь пишет боту `/schedule <группа>` или выбирает группу через меню.
2. Бот берёт кэш из SQLite (или запрашивает свежие данные у Parser).
3. `ScheduleImageService` рендерит недельное расписание в изображение (PNG/JPG).
4. Бот отправляет фото с расписанием пользователю.
5. Под каждым предметом есть инлайн-кнопки «Сделано / Не сделано» для отметки ДЗ.
6. Статус ДЗ сохраняется в SQLite (`HomeworkDto`).
7. `INotificationService` присылает напоминания о несделанном ДЗ.

## 4. Генерация расписания как фото

Бот отправляет расписание не текстом, а **изображением**:
- `IScheduleImageService` принимает `ScheduleDto` и возвращает байты изображения.
- Рекомендуемая библиотека: `SkiaSharp` (или `ImageSharp`) — кроссплатформенная отрисовка.
- На изображении: дата, время, тип пары, предмет, аудитория, преподаватель, группы.
- Это гарантирует одинаковое отображение на любом устройстве и удобно для скриншота.

## 5. Отслеживание ДЗ с кнопками

- Каждое занятие имеет связанную сущность домашнего задания.
- Под фото расписания бот присылает инлайн-клавиатуру: `✅ Сделано` / `❌ Не сделано` / `⏳ В процессе`.
- Нажатие кнопки → `CallbackQuery` → обновление `HomeworkStatus` в SQLite.
- Бот может присылать еженедельную сводку несделанного ДЗ.

## 6. Хранение данных

Единая локальная база SQLite на сервере хостинга бота:
- Файл: `schedule.db` в рабочей папке бота на сервере (или переменная окружения `ConnectionStrings__DefaultConnection`).
- Таблицы: кэш расписания (`ScheduleSnapshot`), заметки (`Note`), ДЗ (`Homework`), пользователи/подписки (`UserSubscription`).

Для локальной разработки на пользовательском ПК (DesktopApp):
- БД лежит в `%APPDATA%\ScheduleApp\schedule.db` или рядом с `.exe`.

## 7. Где хостить бота (рекомендации см. в README)

Бот **не** запускается на пользовательском ПК. Он размещается на удалённом сервере:
- VPS (VDS) — полный контроль, фиксированная плата.
- Облако: Azure App Service, AWS Elastic Beanstalk, Google Cloud Run.
- PaaS: Railway.app, Render.com, Fly.io — простой деплой из Git.
- Docker-контейнер — для любого из вариантов выше.

## 8. Роли по средам

| Среда | Приложение | Назначение |
|-------|-----------|------------|
| Сервер хостинга (VPS/облако) | `TelegramBot` | Основное приложение, работает 24/7 |
| Пользовательский ПК (Windows) | `DesktopApp` | Только локальная отладка парсера и БД |
| Пользовательский ПК (Windows) | `TelegramBot` | Только для разработки и тестирования (не продакшен) |

## 9. Планы на следующий этап

- Реализовать `MarsRuScheduleParser` (AngleSharp + извлечение JSON из `BX.Citrus.Vue.Component.GroupSchedule`)
- Реализовать `SqliteScheduleRepository` (EF Core, миграции)
- Реализовать `ScheduleImageService` (рендер расписания в изображение)
- Реализовать команды Telegram-бота (`/schedule`, `/group`, `/homework` и т.д.)
- Реализовать инлайн-кнопки «Сделано/Не сделано» для ДЗ
- Настроить CI/CD деплой бота на выбранный хостинг
- Добавить тесты в папку `tests/`
