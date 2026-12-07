using Microsoft.EntityFrameworkCore;
using ScheduleApp.Shared.Data;
using ScheduleApp.Shared.Entities;

namespace ScheduleApp.Shared.Repositories;

/// <summary>
/// Реализация репозитория снимков расписания на основе EF Core + SQLite.
/// </summary>
public class ScheduleRepository : IScheduleRepository
{
    private readonly ScheduleAppDbContext _db;

    public ScheduleRepository(ScheduleAppDbContext db)
    {
        _db = db;
    }

    public async Task SaveSnapshotAsync(ScheduleSnapshot snapshot, CancellationToken ct = default)
    {
        _db.ScheduleSnapshots.Add(snapshot);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<ScheduleSnapshot?> GetLastSnapshotAsync(string? groupId = null, CancellationToken ct = default)
    {
        var query = _db.ScheduleSnapshots.AsQueryable();
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            query = query.Where(s => s.GroupId == groupId);
        }
        return await query.OrderByDescending(s => s.LoadedAt).ThenByDescending(s => s.Id)
                          .FirstOrDefaultAsync(ct);
    }
}

/// <summary>
/// Реализация репозитория заметок по предметам на основе EF Core + SQLite.
/// </summary>
public class NoteRepository : INoteRepository
{
    private readonly ScheduleAppDbContext _db;

    public NoteRepository(ScheduleAppDbContext db)
    {
        _db = db;
    }

    public async Task AddNoteAsync(SubjectNote note, CancellationToken ct = default)
    {
        note.UpdatedAt = DateTime.UtcNow;
        _db.SubjectNotes.Add(note);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<SubjectNote?> GetNoteAsync(string subjectUid, CancellationToken ct = default)
    {
        return await _db.SubjectNotes
                        .FirstOrDefaultAsync(n => n.SubjectUid == subjectUid, ct);
    }

    public async Task UpdateNoteAsync(SubjectNote note, CancellationToken ct = default)
    {
        note.UpdatedAt = DateTime.UtcNow;
        _db.SubjectNotes.Update(note);
        await _db.SaveChangesAsync(ct);
    }
}

/// <summary>
/// Реализация репозитория напоминаний о домашнем задании на основе EF Core + SQLite.
/// </summary>
public class HomeworkRepository : IHomeworkRepository
{
    private readonly ScheduleAppDbContext _db;

    public HomeworkRepository(ScheduleAppDbContext db)
    {
        _db = db;
    }

    public async Task AddReminderAsync(HomeworkReminder reminder, CancellationToken ct = default)
    {
        reminder.CreatedAt = DateTime.UtcNow;
        _db.HomeworkReminders.Add(reminder);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IEnumerable<HomeworkReminder>> GetActiveRemindersAsync(CancellationToken ct = default)
    {
        return await _db.HomeworkReminders
                        .Include(h => h.ReminderFormat)
                        .Where(h => !h.IsDone)
                        .OrderBy(h => h.DueDate)
                        .ToListAsync(ct);
    }

    public async Task MarkDoneAsync(int reminderId, CancellationToken ct = default)
    {
        var reminder = await _db.HomeworkReminders.FirstOrDefaultAsync(h => h.Id == reminderId, ct);
        if (reminder is not null)
        {
            reminder.IsDone = true;
            await _db.SaveChangesAsync(ct);
        }
    }
}

/// <summary>
/// Реализация сервиса настроек формата уведомления на основе EF Core + SQLite.
/// Хранит одну запись настроек (Id = 1), создавая её при первом обращении, если absent.
/// </summary>
public class ReminderSettingsService : IReminderSettingsService
{
    private readonly ScheduleAppDbContext _db;

    public ReminderSettingsService(ScheduleAppDbContext db)
    {
        _db = db;
    }

    public async Task<ReminderSetting> GetSettingsAsync(CancellationToken ct = default)
    {
        var settings = await _db.ReminderSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new ReminderSetting
            {
                Name = "По умолчанию",
                Template = "Через {N} мин: {Subject} в {Location}",
                NotifyBeforeMinutes = 10,
                IsEnabled = true,
            };
            _db.ReminderSettings.Add(settings);
            await _db.SaveChangesAsync(ct);
        }
        return settings;
    }

    public async Task SetTemplateAsync(string template, CancellationToken ct = default)
    {
        var settings = await GetSettingsAsync(ct);
        settings.Template = template;
        await _db.SaveChangesAsync(ct);
    }

    public async Task SetNotifyBeforeMinutesAsync(int minutes, CancellationToken ct = default)
    {
        var settings = await GetSettingsAsync(ct);
        settings.NotifyBeforeMinutes = minutes;
        await _db.SaveChangesAsync(ct);
    }

    public async Task SetEnabledAsync(bool isEnabled, CancellationToken ct = default)
    {
        var settings = await GetSettingsAsync(ct);
        settings.IsEnabled = isEnabled;
        await _db.SaveChangesAsync(ct);
    }
}
