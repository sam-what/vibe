namespace ScheduleApp.Parser;

/// <summary>
/// Исключение, возникающее когда структура сайта изменилась и парсер не смог
/// найти или распознать данные расписания в HTML.
/// </summary>
public class ScheduleParserStructureException : ScheduleParserException
{
    public ScheduleParserStructureException() { }

    public ScheduleParserStructureException(string message) : base(message) { }

    public ScheduleParserStructureException(string message, Exception? innerException) : base(message, innerException) { }
}
