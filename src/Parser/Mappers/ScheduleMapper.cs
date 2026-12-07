using ScheduleApp.Shared.DTOs;
using ScheduleApp.Shared.Models;

namespace ScheduleApp.Parser.Mappers;

/// <summary>
/// Маппинг расписания из GroupScheduleDto (сырые данные с сайта) в ScheduleDto (плоский DTO для UI/бота).
/// </summary>
public static class ScheduleMapper
{
    /// <summary>
    /// Преобразует GroupScheduleDto в ScheduleDto.
    /// </summary>
    public static ScheduleDto ToScheduleDto(GroupScheduleDto source)
    {
        var dto = new ScheduleDto
        {
            GroupId = source.Group.Id,
            GroupTitle = source.Group.Title,
            Week = source.Week,
            FetchedAt = source.FetchedAt,
            SourceUrl = source.SourceUrl,
            Lessons = new List<LessonDto>(),
        };

        foreach (var day in source.WeekLessons)
        {
            int dayOfWeek = ParseDayOfWeek(day.Date);
            foreach (var lesson in day.Lessons)
            {
                // Если занятие относится не к основной группе (type == 0), пропускаем или добавляем с пометкой
                foreach (var groupRef in lesson.Groups)
                {
                    dto.Lessons.Add(new LessonDto
                    {
                        Date = day.Date,
                        DayOfWeek = dayOfWeek,
                        StartTime = lesson.Time.Start,
                        EndTime = lesson.Time.End,
                        SubjectTitle = lesson.Subject.Title,
                        LessonType = lesson.Lesson.Type.Title,
                        LessonNumber = lesson.Lesson.Number,
                        Location = lesson.Location.Title,
                        TeacherName = lesson.Teacher.FullName,
                        GroupType = groupRef.Type,
                    });
                }

                // Если групп нет (маловероятно), добавляем одно занятие без привязки к группе
                if (lesson.Groups.Count == 0)
                {
                    dto.Lessons.Add(new LessonDto
                    {
                        Date = day.Date,
                        DayOfWeek = dayOfWeek,
                        StartTime = lesson.Time.Start,
                        EndTime = lesson.Time.End,
                        SubjectTitle = lesson.Subject.Title,
                        LessonType = lesson.Lesson.Type.Title,
                        LessonNumber = lesson.Lesson.Number,
                        Location = lesson.Location.Title,
                        TeacherName = lesson.Teacher.FullName,
                        GroupType = 0,
                    });
                }
            }
        }

        // Сортируем по дню недели и времени начала
        dto.Lessons.Sort((a, b) =>
        {
            int dayCompare = a.DayOfWeek.CompareTo(b.DayOfWeek);
            if (dayCompare != 0) return dayCompare;
            return string.Compare(a.StartTime, b.StartTime, StringComparison.Ordinal);
        });

        return dto;
    }

    private static int ParseDayOfWeek(string dateString)
    {
        if (DateOnly.TryParse(dateString, out var date))
        {
            return (int)date.DayOfWeek == 0 ? 7 : (int)date.DayOfWeek; // пн=1, ..., вс=7
        }
        return 1;
    }
}
