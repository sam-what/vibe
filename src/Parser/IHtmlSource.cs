namespace ScheduleApp.Parser;

/// <summary>
/// Абстракция над загрузкой HTML страницы по URL.
/// Позволяет подменять источник в тестах, не обращаясь к сети.
/// </summary>
public interface IHtmlSource
{
    /// <summary>
    /// Загружает HTML страницы по указанному URL.
    /// </summary>
    /// <param name="url">Адрес страницы.</param>
    /// <returns>HTML-содержимое страницы.</returns>
    Task<string> GetHtmlAsync(string url);
}
