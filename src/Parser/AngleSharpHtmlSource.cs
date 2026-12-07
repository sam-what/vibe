namespace ScheduleApp.Parser;

using AngleSharp;

/// <summary>
/// Реализация <see cref="IHtmlSource"/>, которая загружает HTML через AngleSharp.
/// AngleSharp корректно обрабатывает кодировку страницы (сайт kiosk.marsu.ru отдаёт Windows-1251),
/// что важно для верного чтения кириллицы в расписании.
/// </summary>
internal sealed class AngleSharpHtmlSource : IHtmlSource, IDisposable
{
    private readonly IBrowsingContext _context;

    public AngleSharpHtmlSource()
    {
        _context = BrowsingContext.New(Configuration.Default);
    }

    public async Task<string> GetHtmlAsync(string url)
    {
        var document = await _context.OpenAsync(url);
        return document.DocumentElement.OuterHtml;
    }

    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }
}
