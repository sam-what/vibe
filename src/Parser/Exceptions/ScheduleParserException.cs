namespace ScheduleApp.Parser;

/// <summary>
/// Базовое исключение парсера расписания.
/// </summary>
public class ScheduleParserException : Exception
{
    public ScheduleParserException() { }

    public ScheduleParserException(string message) : base(message) { }

    public ScheduleParserException(string message, Exception? innerException) : base(message, innerException) { }
}
