using System.Text.Json;
using ScheduleApp.Shared.Entities;

namespace ScheduleApp.Shared.Services;

/// <summary>
/// Парсер JSON-расписания, хранимого в ScheduleSnapshot.JsonData.
/// Ожидаемая структура JSON:
/// {
///   "groupId": "B22-1",
///   "lessons": [
///     { "subjectUid": "math-101", "subjectTitle": "Математика", "location": "Ауд. 201",
///       "startTime": "2026-12-07T09:00:00", "endTime": "2026-12-07T10:30:00", "dayOfWeek": 1 }
///   ]
/// }
/// </summary>
public static class ScheduleJsonParser
{
    /// <summary>Распарсить JSON и вернуть список занятий.</summary>
    public static IEnumerable<Lesson> ParseLessons(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Enumerable.Empty<Lesson>();
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var groupId = root.TryGetProperty("groupId", out var g)
                ? g.GetString() ?? string.Empty
                : string.Empty;

            var lessons = new List<Lesson>();
            if (root.TryGetProperty("lessons", out var lessonsEl) && lessonsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in lessonsEl.EnumerateArray())
                {
                    lessons.Add(new Lesson
                    {
                        SubjectUid = item.GetProperty("subjectUid").GetString() ?? string.Empty,
                        SubjectTitle = item.GetProperty("subjectTitle").GetString() ?? string.Empty,
                        Location = item.TryGetProperty("location", out var loc)
                            ? loc.GetString() ?? string.Empty
                            : string.Empty,
                        StartTime = item.GetProperty("startTime").GetDateTime(),
                        EndTime = item.GetProperty("endTime").GetDateTime(),
                        DayOfWeek = item.TryGetProperty("dayOfWeek", out var dow)
                            ? (DayOfWeek)dow.GetInt32()
                            : DateTime.UtcNow.DayOfWeek,
                        GroupId = groupId,
                    });
                }
            }

            return lessons;
        }
        catch (JsonException)
        {
            return Enumerable.Empty<Lesson>();
        }
    }
}
