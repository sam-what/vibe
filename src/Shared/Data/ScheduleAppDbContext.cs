using Microsoft.EntityFrameworkCore;
using ScheduleApp.Shared.Entities;

namespace ScheduleApp.Shared.Data;

/// <summary>
/// Контекст базы данных SQLite для ScheduleApp.
/// Содержит наборы сущностей: расписание, заметки, напоминания, настройки, состояние приложения.
/// </summary>
public class ScheduleAppDbContext : DbContext
{
    public ScheduleAppDbContext(DbContextOptions<ScheduleAppDbContext> options) : base(options)
    {
    }

    public DbSet<ScheduleSnapshot> ScheduleSnapshots { get; set; }
    public DbSet<SubjectNote> SubjectNotes { get; set; }
    public DbSet<HomeworkReminder> HomeworkReminders { get; set; }
    public DbSet<ReminderSetting> ReminderSettings { get; set; }
    public DbSet<AppState> AppStates { get; set; }
    public DbSet<TelegramUser> TelegramUsers { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Связь HomeworkReminder -> ReminderSetting (опциональная)
        modelBuilder.Entity<HomeworkReminder>()
            .HasOne(h => h.ReminderFormat)
            .WithMany(s => s.HomeworkReminders)
            .HasForeignKey(h => h.ReminderFormatId)
            .OnDelete(DeleteBehavior.SetNull);

        // Индексы для ускорения частых выборок
        modelBuilder.Entity<ScheduleSnapshot>().HasIndex(s => s.GroupId);
        modelBuilder.Entity<SubjectNote>().HasIndex(n => n.SubjectUid);
        modelBuilder.Entity<HomeworkReminder>().HasIndex(h => new { h.SubjectUid, h.IsDone });
        modelBuilder.Entity<AppState>().HasIndex(a => a.Key).IsUnique();
        modelBuilder.Entity<TelegramUser>().HasIndex(t => t.ChatId).IsUnique();
    }
}
