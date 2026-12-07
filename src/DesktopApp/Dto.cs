namespace ScheduleApp.DesktopApp;

/// <summary>
/// Плоская строка расписания для отображения в DataGrid.
/// </summary>
public record LessonRow(string Date, string Time, string Subject, string Type, string Room, string Teacher);

/// <summary>
/// Элемент домашнего задания для отображения в списке.
/// </summary>
public record HomeworkItem(int Id, string Subject, string Text, DateTime DueDate, bool IsDone)
{
    public string Display =>
        $"#{Id} · {Subject} · сдать до {DueDate:dd.MM.yyyy} · {(IsDone ? "выполнено" : "активно")}";
}
