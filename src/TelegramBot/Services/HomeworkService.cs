using ScheduleApp.TelegramBot.Models;

namespace ScheduleApp.TelegramBot.Services;

/// <summary>
/// Сервис управления домашним заданием: получение списка предметов,
/// смена статуса выполнения (Сделано / Не сделано), добавление текста ДЗ.
/// Работает с общей SQLite БД через ScheduleAppDbContext из Shared.
/// </summary>
public class HomeworkService
{
    private readonly ScheduleApp.Shared.Data.ScheduleAppDbContext _db;

    public HomeworkService(ScheduleApp.Shared.Data.ScheduleAppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получить все невыполненные и выполненные напоминания о ДЗ для группы.
    /// Возвращает список для отображения с кнопками "Сделано"/"Не сделано".
    /// </summary>
    public List<HomeworkItem> GetHomeworkList(string groupId, long chatId)
    {
        return _db.HomeworkReminders
            .Where(h => h.SubjectUid == groupId || h.SubjectUid.StartsWith(groupId))
            .Select(h => new HomeworkItem
            {
                Id = h.Id,
                SubjectTitle = h.SubjectTitle,
                HomeworkText = h.HomeworkText,
                DueDate = h.DueDate,
                IsDone = h.IsDone,
                ChatId = chatId
            })
            .OrderBy(h => h.DueDate)
            .ToList();
    }

    /// <summary>
    /// Изменить статус выполнения ДЗ по идентификатору.
    /// </summary>
    public bool SetDone(int homeworkId, bool isDone)
    {
        var reminder = _db.HomeworkReminders.FirstOrDefault(h => h.Id == homeworkId);
        if (reminder is null)
            return false;

        reminder.IsDone = isDone;
        _db.SaveChanges();
        return true;
    }

    /// <summary>
    /// Вычисляет ближайшую дату для указанного дня недели (от сегодня inclusive).
    /// </summary>
    public static DateTime GetNextDateForDayOfWeek(DayOfWeek dayOfWeek)
    {
        var today = DateTime.Today;
        int daysUntil = ((int)dayOfWeek - (int)today.DayOfWeek + 7) % 7;
        return today.AddDays(daysUntil);
    }

    /// <summary>
    /// Добавить текст домашнего задания к предмету (создать или обновить напоминание).
    /// </summary>
    public bool AddHomework(string subjectUid, string subjectTitle, string homeworkText, DateTime dueDate, long chatId)
    {
        var existing = _db.HomeworkReminders
            .FirstOrDefault(h => h.SubjectUid == subjectUid && h.SubjectTitle == subjectTitle);

        if (existing is not null)
        {
            existing.HomeworkText = homeworkText;
            existing.DueDate = dueDate;
            existing.IsDone = false;
            _db.SaveChanges();
            return true;
        }

        var reminder = new ScheduleApp.Shared.Entities.HomeworkReminder
        {
            SubjectUid = subjectUid,
            SubjectTitle = subjectTitle,
            HomeworkText = homeworkText,
            DueDate = dueDate,
            IsDone = false,
            CreatedAt = DateTime.UtcNow,
            RemindBeforeMinutes = 60
        };

        _db.HomeworkReminders.Add(reminder);
        _db.SaveChanges();
        return true;
    }

    /// <summary>
    /// Получить все невыполненные ДЗ (для напоминаний).
    /// </summary>
    public List<HomeworkItem> GetPendingHomework(long chatId)
    {
        return _db.HomeworkReminders
            .Where(h => !h.IsDone && h.DueDate > DateTime.UtcNow)
            .Select(h => new HomeworkItem
            {
                Id = h.Id,
                SubjectTitle = h.SubjectTitle,
                HomeworkText = h.HomeworkText,
                DueDate = h.DueDate,
                IsDone = false,
                ChatId = chatId
            })
            .OrderBy(h => h.DueDate)
            .ToList();
    }
}
