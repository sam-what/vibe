using ScheduleApp.Parser;
using ScheduleApp.Shared.Models;

// Идентификатор группы можно передать аргументом командной строки, по умолчанию ПЕ-31 (1331).
string groupId = args.Length > 0 ? args[0] : "1331";

Console.WriteLine($"ScheduleApp.Parser — пример использования");
Console.WriteLine($"Группа: {groupId}");
Console.WriteLine(new string('-', 70));

using var parser = new ScheduleParser();

try
{
    GroupScheduleDto schedule = parser.ParseGroupSchedule(groupId);

    Console.WriteLine($"Группа:        {schedule.Group.Title} (id={schedule.Group.Id})");
    Console.WriteLine($"Неделя:        #{schedule.Week.Number} — {schedule.Week.Type}");
    Console.WriteLine($"Период:        {schedule.Week.Period} ({schedule.Week.Start:dd.MM.yyyy} — {schedule.Week.End:dd.MM.yyyy})");
    Console.WriteLine($"Заголовок:     {schedule.Week.Title}");
    Console.WriteLine($"Дней в неделе: {schedule.WeekLessons.Count}");
    Console.WriteLine(new string('-', 70));

    foreach (DayLesson day in schedule.WeekLessons)
    {
        string dayOfWeek = day.Date.DayOfWeek switch
        {
            DayOfWeek.Monday => "пн",
            DayOfWeek.Tuesday => "вт",
            DayOfWeek.Wednesday => "ср",
            DayOfWeek.Thursday => "чт",
            DayOfWeek.Friday => "пт",
            DayOfWeek.Saturday => "сб",
            DayOfWeek.Sunday => "вс",
            _ => "?"
        };

        Console.WriteLine();
        Console.WriteLine($"{day.Date:dd.MM} ({dayOfWeek}) — {day.Title}");

        if (day.Lessons.Count == 0)
        {
            Console.WriteLine("  (занятий нет)");
            continue;
        }

        foreach (Lesson lesson in day.Lessons)
        {
            string groups = string.Join(", ", lesson.Groups.Select(g => g.Title));
            string subgroupInfo = lesson.Groups.Any(g => g.Type != 0)
                ? $" [подгруппа: {groups}]"
                : string.Empty;

            Console.WriteLine(
                $"  {lesson.Time.Start}-{lesson.Time.End} | " +
                $"{lesson.LessonInfo.Type.Title} | " +
                $"#{lesson.LessonInfo.Number} {lesson.LessonInfo.Slug} | " +
                $"{lesson.Subject.Title}{subgroupInfo}");
            Console.WriteLine(
                $"      Аудитория: {lesson.Location.Title} | " +
                $"Преподаватель: {lesson.Teacher.Cn} ({lesson.Teacher.Post})");
        }
    }

    Console.WriteLine();
    Console.WriteLine(new string('-', 70));
    Console.WriteLine("Готово.");
    return 0;
}
catch (ScheduleParserNetworkException ex)
{
    Console.Error.WriteLine($"Ошибка сети/доступа к сайту: {ex.Message}");
    return 1;
}
catch (ScheduleParserStructureException ex)
{
    Console.Error.WriteLine($"Ошибка структуры сайта: {ex.Message}");
    return 2;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Непредвиденная ошибка: {ex.Message}");
    return 3;
}
