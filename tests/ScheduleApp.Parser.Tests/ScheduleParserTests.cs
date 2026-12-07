using ScheduleApp.Parser;
using ScheduleApp.Shared.Models;
using Xunit;

namespace ScheduleApp.Parser.Tests;

/// <summary>
/// Тесты <see cref="ScheduleParser"/>.
/// Используют подмену источника HTML (<see cref="FakeHtmlSource"/>), поэтому не требуют доступа к сети.
/// </summary>
public class ScheduleParserTests
{
    [Fact]
    public void ParseGroupSchedule_FromSampleHtml_ReturnsFullyPopulatedDto()
    {
        // Arrange
        string html = File.ReadAllText(Path.Combine("SampleHtml", "group-1331.html"));
        IHtmlSource htmlSource = new FakeHtmlSource(html);
        using var parser = new ScheduleParser(htmlSource);

        // Act
        GroupScheduleDto schedule = parser.ParseGroupSchedule("1331");

        // Assert — группа
        Assert.NotNull(schedule.Group);
        Assert.Equal("1331", schedule.Group.Id);
        Assert.Equal("ПЕ-31", schedule.Group.Title);

        // Assert — неделя
        Assert.Equal(202650, schedule.Week.Number);
        Assert.Equal(new DateOnly(2026, 12, 07), schedule.Week.Start);
        Assert.Equal(new DateOnly(2026, 12, 13), schedule.Week.End);
        Assert.Equal("red", schedule.Week.Type);
        Assert.Equal("07.12 - 13.12", schedule.Week.Period);

        // Assert — дни и занятия
        Assert.Equal(2, schedule.WeekLessons.Count);

        DayLesson monday = schedule.WeekLessons[0];
        Assert.Equal(new DateOnly(2026, 12, 07), monday.Date);
        Assert.Equal("07 дек., пн", monday.Title);
        Assert.Single(monday.Lessons);

        Lesson lesson = monday.Lessons[0];
        Assert.Equal(new DateOnly(2026, 12, 07), lesson.Date);
        Assert.Equal(1, lesson.Day);
        Assert.Equal("11:20", lesson.Time.Start);
        Assert.Equal("12:50", lesson.Time.End);

        // тип занятия
        Assert.Equal(3, lesson.LessonInfo.Number);
        Assert.Equal("third", lesson.LessonInfo.Slug);
        Assert.Equal(1, lesson.LessonInfo.Type.Id);
        Assert.Equal("Лекция", lesson.LessonInfo.Type.Title);

        // группа / подгруппа
        Assert.Single(lesson.Groups);
        Assert.Equal(1331, lesson.Groups[0].Id);
        Assert.Equal("ПЕ-31", lesson.Groups[0].Title);
        Assert.Equal(0, lesson.Groups[0].Type);

        // предмет
        Assert.Equal("Патологическая анатомия, физиологическая химия", lesson.Subject.Title);

        // аудитория
        Assert.Null(lesson.Location.Id);
        Assert.Equal("Аудитория Д-206", lesson.Location.Title);

        // преподаватель
        Assert.Equal("Малышев Игорь Иванович", lesson.Teacher.Cn);
        Assert.Equal("Профессор, доктор медицинских наук, кафедра", lesson.Teacher.Post);

        // второй день — практика с подгруппой (type=1)
        DayLesson tuesday = schedule.WeekLessons[1];
        Lesson practice = tuesday.Lessons[0];
        Assert.Equal(2, practice.LessonInfo.Number);
        Assert.Equal("Практика", practice.LessonInfo.Type.Title);
        Assert.Equal(1, practice.Groups[0].Type); // подгруппа
        Assert.Equal("Аудитория А-101", practice.Location.Title);
        Assert.Equal(5, practice.Location.Id);
    }

    [Fact]
    public void ParseGroupSchedule_GroupIdEmpty_ThrowsArgumentException()
    {
        using var parser = new ScheduleParser(new FakeHtmlSource(""));

        Assert.Throws<ArgumentException>(() => parser.ParseGroupSchedule(""));
        Assert.Throws<ArgumentException>(() => parser.ParseGroupSchedule("   "));
        Assert.Throws<ArgumentException>(() => parser.ParseGroupSchedule(null!));
    }

    [Fact]
    public void ParseGroupSchedule_MarkerMissing_ThrowsStructureException()
    {
        IHtmlSource htmlSource = new FakeHtmlSource("<html><body>нет вызова компонента</body></html>");
        using var parser = new ScheduleParser(htmlSource);

        var ex = Assert.Throws<ScheduleParserStructureException>(() => parser.ParseGroupSchedule("1331"));
        Assert.Contains("BX.Citrus.Vue.Component.GroupSchedule(", ex.Message);
    }

    [Fact]
    public void ParseGroupSchedule_InvalidJson_ThrowsStructureException()
    {
        string html = "<html><body><script>BX.Citrus.Vue.Component.GroupSchedule({not valid json});</script></body></html>";
        IHtmlSource htmlSource = new FakeHtmlSource(html);
        using var parser = new ScheduleParser(htmlSource);

        var ex = Assert.Throws<ScheduleParserStructureException>(() => parser.ParseGroupSchedule("1331"));
        Assert.Contains("десериализации", ex.Message);
    }

    /// <summary>
    /// Подмена источника HTML для тестов без доступа к сети.
    /// </summary>
    private sealed class FakeHtmlSource : IHtmlSource
    {
        private readonly string _html;

        public FakeHtmlSource(string html) => _html = html;

        public Task<string> GetHtmlAsync(string url) => Task.FromResult(_html);
    }
}
