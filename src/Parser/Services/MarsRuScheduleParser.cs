using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ScheduleApp.Parser;              // ScheduleParserNetworkException, ScheduleParserStructureException
using ScheduleApp.Shared.Interfaces;   // IScheduleParser
using ScheduleApp.Shared.Models;       // GroupScheduleDto и вложенные JSON-модели

namespace ScheduleApp.Parser.Services;

/// <summary>
/// Парсер расписания с сайта https://kiosk.marsu.ru/timetable/{groupId}/.
/// Данные встроены в HTML в вызове BX.Citrus.Vue.Component.GroupSchedule({...}).
/// </summary>
public sealed class MarsRuScheduleParser
{
    private const string BaseUrl = "https://kiosk.marsu.ru/timetable/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MarsRuScheduleParser> _logger;

    public MarsRuScheduleParser(IHttpClientFactory httpClientFactory, ILogger<MarsRuScheduleParser> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// Загружает HTML страницы группы, извлекает JSON из вызова
    /// BX.Citrus.Vue.Component.GroupSchedule({...}), десериализует его в
    /// GroupScheduleDto и возвращает результат.
    /// </summary>
    /// <param name="groupId">Идентификатор группы на сайте (например, 1331).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <exception cref="ScheduleParserNetworkException">Ошибка сети или сайт недоступен.</exception>
    /// <exception cref="ScheduleParserStructureException">Структура сайта изменилась, JSON не найден или не удалось десериализовать.</exception>
    public async Task<GroupScheduleDto> ParseScheduleAsync(int groupId, CancellationToken cancellationToken = default)
    {
        if (groupId <= 0)
            throw new ArgumentException("Идентификатор группы должен быть положительным числом.", nameof(groupId));

        string url = BaseUrl + groupId + "/";
        _logger.LogInformation("Загрузка расписания группы {GroupId} с {Url}", groupId, url);

        var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36");

        string html;
        try
        {
            // Используем HttpClient напрямую, так как нужен чистый HTML-текст страницы
            // для поиска встроенного JavaScript. AngleSharp больше подходит для парсинга DOM,
            // а не для извлечения сырого скрипта из HTML.
            var response = await client.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            html = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            throw new ScheduleParserNetworkException($"Отмена запроса расписания для группы {groupId}.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ScheduleParserNetworkException($"Ошибка сети при загрузке расписания с {url}.", ex);
        }
        catch (Exception ex)
        {
            throw new ScheduleParserNetworkException($"Не удалось загрузить HTML с {url}.", ex);
        }

        // Ищем маркер встроенного компонента Vue: BX.Citrus.Vue.Component.GroupSchedule(
        const string marker = "BX.Citrus.Vue.Component.GroupSchedule(";
        int markerIndex = html.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            throw new ScheduleParserStructureException(
                $"В HTML страницы {url} не найден маркер {marker}. Структура сайта могла измениться.");
        }

        int jsonStart = markerIndex + marker.Length;
        int jsonEnd = FindJsonObjectEnd(html, jsonStart);
        if (jsonEnd < 0)
        {
            throw new ScheduleParserStructureException(
                $"Не удалось найти конец JSON-объекта в ответе от {url}.");
        }

        // Пропускаем пробелы и проверяем завершение ");"
        int afterJson = jsonEnd;
        while (afterJson < html.Length && char.IsWhiteSpace(html[afterJson]))
            afterJson++;

        if (afterJson + 1 >= html.Length || html[afterJson] != ')' || html[afterJson + 1] != ';')
        {
            throw new ScheduleParserStructureException(
                $"JSON-объект GroupSchedule в HTML от {url} не завершается последовательностью ');'.");
        }

        string json = html.Substring(jsonStart, jsonEnd - jsonStart);

        GroupScheduleDto groupDto;
        try
        {
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true,
            };

            groupDto = JsonSerializer.Deserialize<GroupScheduleDto>(json, options)
                ?? throw new ScheduleParserStructureException($"Десериализация вернула null для группы {groupId}.");

            groupDto.SourceUrl = url;
            groupDto.FetchedAt = DateTimeOffset.UtcNow;
        }
        catch (JsonException ex)
        {
            throw new ScheduleParserStructureException(
                $"Ошибка десериализации JSON расписания группы {groupId}: {ex.Message}", ex);
        }

        _logger.LogInformation("Расписание группы {GroupId} загружено: {LessonCount} занятий на неделю {WeekStart}-{WeekEnd}",
            groupId, groupDto.WeekLessons.Sum(d => d.Lessons.Count), groupDto.Week.Start, groupDto.Week.End);

        // Плоский DTO ScheduleDto для UI/бота можно получить через ScheduleMapper.ToScheduleDto(groupDto).
        return groupDto;
    }

    /// <summary>
    /// Проверяет доступность сайта kiosk.marsu.ru (GET на страницу контрольной группы).
    /// </summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>true, если сайт отвечает успешно, иначе false.</returns>
    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Add("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36");

            var response = await client.GetAsync(BaseUrl + "1331/", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            // Любая сетевая ошибка означает, что сайт недоступен.
            return false;
        }
    }

    /// <summary>
    /// Находит конец JSON-объекта, считая вложенность фигурных скобок с учётом строковых литералов.
    /// Возвращает индекс сразу за закрывающей скобкой '}', или -1 если объект не найден.
    /// </summary>
    private static int FindJsonObjectEnd(string html, int jsonStart)
    {
        int depth = 0;
        bool inString = false;
        bool escaped = false;

        for (int i = jsonStart; i < html.Length; i++)
        {
            char c = html[i];

            if (escaped)
            {
                escaped = false;
                continue;
            }

            if (inString)
            {
                if (c == '\\')
                    escaped = true;
                else if (c == '"')
                    inString = false;
                continue;
            }

            if (c == '"')
            {
                inString = true;
                continue;
            }

            if (c == '{')
                depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                    return i + 1;
            }
        }

        return -1;
    }
}
