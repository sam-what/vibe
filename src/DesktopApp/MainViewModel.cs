using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;

using ScheduleApp.Parser.Services;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Entities;
using ScheduleApp.Shared.Models;
using ScheduleApp.Shared.Repositories;

namespace ScheduleApp.DesktopApp;

/// <summary>
/// Модель представления главного окна — скелет для ручного тестирования парсера и БД.
/// Использует CommunityToolkit.Mvvm, Shared DbContext/репозитории и MarsRuScheduleParser.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ScheduleAppDbContext _db;
    private readonly IScheduleRepository _scheduleRepo;
    private readonly IHomeworkRepository _homeworkRepo;
    private readonly MarsRuScheduleParser _parser;

    [ObservableProperty]
    private string _groupId = "1331";

    [ObservableProperty]
    private ObservableCollection<LessonRow> _scheduleRows = new();

    [ObservableProperty]
    private string _statusMessage = "Готово";

    [ObservableProperty]
    private ObservableCollection<HomeworkItem> _homeworks = new();

    [ObservableProperty]
    private string _homeworkStatus = "Нажмите «Показать ДЗ» для загрузки из БД.";

    [ObservableProperty]
    private bool _isLoading;

    public MainViewModel()
    {
        // Локальная SQLite БД через Shared DbContext.
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ScheduleApp");
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "schedule.db");
        var connectionString = $"Data Source={dbPath}";

        var options = new DbContextOptionsBuilder<ScheduleAppDbContext>()
            .UseSqlite(connectionString)
            .Options;
        _db = new ScheduleAppDbContext(options);
        _db.Database.EnsureCreated();

        _scheduleRepo = new ScheduleRepository(_db);
        _homeworkRepo = new HomeworkRepository(_db);

        // Парсер сайта kiosk.marsu.ru: простая фабрика HttpClient + заглушка логгера.
        var httpFactory = new SimpleHttpClientFactory();
        var logger = NullLogger<MarsRuScheduleParser>.Instance;
        _parser = new MarsRuScheduleParser(httpFactory, logger);

        // При запуске отображаем последнее сохранённое расписание из БД.
        _ = LoadLatestSnapshotFromDbAsync();
    }

    #region Загрузка расписания с сайта

    [RelayCommand]
    private async Task LoadScheduleAsync()
    {
        if (IsLoading)
            return;

        if (string.IsNullOrWhiteSpace(GroupId))
        {
            StatusMessage = "Введите ID группы.";
            return;
        }

        if (!int.TryParse(GroupId, out var groupIdNumeric))
        {
            StatusMessage = "ID группы должен быть числом (например, 1331).";
            return;
        }

        IsLoading = true;
        StatusMessage = "Загрузка расписания с сайта...";

        try
        {
            var dto = await _parser.ParseScheduleAsync(groupIdNumeric);

            var rows = MapToLessonRows(dto);
            ScheduleRows = new ObservableCollection<LessonRow>(rows);

            // Сохраняем снимок в Shared БД через репозиторий.
            var snapshot = new ScheduleSnapshot
            {
                GroupId = GroupId,
                JsonData = JsonSerializer.Serialize(dto),
                LoadedAt = DateTime.UtcNow,
            };
            await _scheduleRepo.SaveSnapshotAsync(snapshot);

            StatusMessage = $"Загружено {rows.Count} занятий для группы {GroupId}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка парсера: {ex.Message}";
            _ = MessageBox.Show($"Не удалось загрузить расписание:\n{ex.Message}", "Ошибка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadLatestSnapshotFromDbAsync()
    {
        try
        {
            var snapshot = await _scheduleRepo.GetLastSnapshotAsync(GroupId);
            if (snapshot is not null)
            {
                var dto = JsonSerializer.Deserialize<GroupScheduleDto>(snapshot.JsonData);
                if (dto is not null)
                {
                    var rows = MapToLessonRows(dto);
                    if (rows.Count > 0)
                    {
                        ScheduleRows = new ObservableCollection<LessonRow>(rows);
                        StatusMessage = $"Загружено из БД: {rows.Count} занятий (группа {GroupId})";
                    }
                }
            }
        }
        catch
        {
            // Игнорируем ошибки автозагрузки при первом запуске.
        }
    }

    private static List<LessonRow> MapToLessonRows(GroupScheduleDto dto)
    {
        var rows = new List<LessonRow>();
        foreach (var day in dto.WeekLessons)
        {
            foreach (var lesson in day.Lessons)
            {
                string time = $"{lesson.Time.Start}–{lesson.Time.End}";
                string subject = lesson.Subject?.Title ?? string.Empty;
                string type = lesson.Lesson?.Type?.Title ?? string.Empty;
                string room = lesson.Location?.Title ?? string.Empty;
                string teacher = lesson.Teacher?.FullName ?? string.Empty;

                if (lesson.Groups.Count == 0)
                {
                    rows.Add(new LessonRow(day.Date, time, subject, type, room, teacher));
                }
                else
                {
                    foreach (var groupRef in lesson.Groups)
                    {
                        // Занятие может относиться к основной группе и/или подгруппам —
                        // отображаем каждую группу как отдельную строку.
                        rows.Add(new LessonRow(day.Date, time, subject, type, room, teacher));
                    }
                }
            }
        }

        rows.Sort((a, b) =>
        {
            int dateCompare = string.Compare(a.Date, b.Date, StringComparison.Ordinal);
            if (dateCompare != 0) return dateCompare;
            return string.Compare(a.Time, b.Time, StringComparison.Ordinal);
        });

        return rows;
    }

    #endregion

    #region Домашние задания (из SQLite)

    [RelayCommand]
    private async Task ShowHomeworkAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;

        try
        {
            var reminders = await _homeworkRepo.GetActiveRemindersAsync();
            var items = reminders.Select(r => new HomeworkItem(
                r.Id,
                r.SubjectTitle,
                r.HomeworkText,
                r.DueDate,
                r.IsDone
            )).ToList();

            Homeworks = new ObservableCollection<HomeworkItem>(items);
            HomeworkStatus = items.Count > 0
                ? $"Активных заданий: {items.Count}"
                : "Активных домашних заданий нет.";
        }
        catch (Exception ex)
        {
            HomeworkStatus = $"Ошибка загрузки ДЗ: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    #endregion
}

/// <summary>
/// Простая реализация IHttpClientFactory, возвращающая один共享 HttpClient.
/// </summary>
internal sealed class SimpleHttpClientFactory : IHttpClientFactory
{
    private static readonly HttpClient _client = new();

    public HttpClient CreateClient(string? name = null) => _client;
}


