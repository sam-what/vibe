namespace ScheduleApp.Parser;

/// <summary>
/// Исключение, возникающее при проблемах с сетью или недоступности целевого сайта.
/// </summary>
public class ScheduleParserNetworkException : ScheduleParserException
{
    public ScheduleParserNetworkException() { }

    public ScheduleParserNetworkException(string message) : base(message) { }

    public ScheduleParserNetworkException(string message, Exception? innerException) : base(message, innerException) { }
}
