namespace ScheduleApp.Parser;

using ScheduleApp.Shared.Models;
using System.Text.Json;

/// <summary>
/// Парсер расписания группы с сайта https://kiosk.marsu.ru.
///
/// Расписание встроено в HTML в виде JavaScript-вызова:
///     BX.Citrus.Vue.Component.GroupSchedule({ ...JSON... });
///
/// Парсер:
///   1. Загружает HTML страницы группы через AngleSharp.
///   2. Находит в HTML строку вызова BX.Citrus.Vue.Component.GroupSchedule(.
///   3. Извлекает JSON-аргумент до закрывающей скобки } (с учётом вложенных фигурных скобок и строк).
///   4. Десериализует JSON в fortement-типизированную модель GroupScheduleDto через System.Text.Json.
///   5. Возвращает объект со всеми полями: группа, неделя, дни с занятиями (время, тип, предмет, аудитория, преподаватель, подгруппа).
/// </summary>
public sealed class ScheduleParser : IDisposable
{
    private const string BaseUrl = "https://kiosk.marsu.ru/timetable/";
    private const string ComponentMarker = "BX.Citrus.Vue.Component.GroupSchedule(";

    private readonly IHtmlSource _htmlSource;
    private readonly bool _ownsHtmlSource;
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// Создаёт экземпляр парсера. Если источник HTML не передан, используется AngleSharp
    /// для загрузки страниц из сети.
    /// </summary>
    /// <param name="htmlSource">Источник HTML (для тестов можно передать подмену).</param>
    public ScheduleParser(IHtmlSource? htmlSource = null)
    {
        if (htmlSource is null)
        {
            _htmlSource = new AngleSharpHtmlSource();
            _ownsHtmlSource = true;
        }
        else
        {
            _htmlSource = htmlSource;
        }

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
    }

    /// <summary>
    /// Загружает и парсит расписание группы по идентификатору группы.
    /// </summary>
    /// <param name="groupId">Идентификатор группы, например "1331".</param>
    /// <returns>Объект <see cref="GroupScheduleDto"/> со всеми полями расписания.</returns>
    /// <exception cref="ArgumentException">Если groupId пустой или whitespace.</exception>
    /// <exception cref="ScheduleParserNetworkException">При проблемах с сетью или недоступности сайта.</exception>
    /// <exception cref="ScheduleParserStructureException">Если структура сайта изменилась и данные не найдены.</exception>
    public GroupScheduleDto ParseGroupSchedule(string groupId)
    {
        if (string.IsNullOrWhiteSpace(groupId))
        {
            throw new ArgumentException("Идентификатор группы не должен быть пустым.", nameof(groupId));
        }

        string url = BaseUrl + groupId + "/";

        string html;
        try
        {
            // Синхронная обёртка над асинхронной загрузкой — удобно для консольного примера.
            html = _htmlSource.GetHtmlAsync(url).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException ex)
        {
            throw new ScheduleParserNetworkException(
                $"Превышено время ожидания ответа от сайта {url}. Проверьте подключение к сети.", ex);
        }
        catch (ScheduleParserException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new ScheduleParserNetworkException(
                $"Не удалось загрузить страницу {url}. Проверьте подключение к сети и доступность сайта. Подробности: {ex.Message}",
                ex);
        }

        return ParseFromHtml(html, url, groupId);
    }

    /// <summary>
    /// Извлекает JSON-аргумент вызова GroupSchedule из HTML и десериализует его.
    /// Выделена отдельно, чтобы можно былоunit-тестировать без сети.
    /// </summary>
    internal GroupScheduleDto ParseFromHtml(string html, string url, string groupId)
    {
        if (string.IsNullOrEmpty(html))
        {
            throw new ScheduleParserStructureException($"HTML страницы {url} пуст. Не удалось найти данные расписания.");
        }

        int markerIndex = html.IndexOf(ComponentMarker, StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            throw new ScheduleParserStructureException(
                $"В HTML сайта {url} не найден вызов {ComponentMarker}. Структура сайта могла измениться.");
        }

        int jsonStart = markerIndex + ComponentMarker.Length;
        int jsonEnd = FindJsonObjectEnd(html, jsonStart);
        if (jsonEnd < 0)
        {
            throw new ScheduleParserStructureException(
                $"Не удалось найти конец JSON-аргумента вызова GroupSchedule в HTML сайта {url}. Структура сайта могла измениться.");
        }

        // Проверяем, что после JSON следует ); — признак корректного вызова компонента.
        int afterJson = jsonEnd;
        while (afterJson < html.Length && char.IsWhiteSpace(html[afterJson]))
        {
            afterJson++;
        }

        bool hasTerminator = afterJson + 1 < html.Length &&
                             html[afterJson] == ')' &&
                             html[afterJson + 1] == ';';

        if (!hasTerminator)
        {
            throw new ScheduleParserStructureException(
                $"После JSON-аргумента GroupSchedule в HTML сайта {url} не найден завершающий ). Структура сайта могла измениться.");
        }

        string json = html.Substring(jsonStart, jsonEnd - jsonStart);

        GroupScheduleDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<GroupScheduleDto>(json, _jsonOptions);
        }
        catch (JsonException ex)
        {
            throw new ScheduleParserStructureException(
                $"Ошибка десериализации JSON расписания группы {groupId}. Структура сайта могла измениться. Подробности: {ex.Message}",
                ex);
        }

        if (dto is null)
        {
            throw new ScheduleParserStructureException($"Десериализация JSON для группы {groupId} вернула null.");
        }

        return dto;
    }

    /// <summary>
    /// Находит позицию сразу после закрывающей фигурной скобки '}' верхнего уровня JSON-объекта,
    /// начиная с позиции jsonStart (первый символ JSON). Учитывает вложенные скобки,
    /// строковые литералы и экранирование.
    /// </summary>
    /// <returns>Индекс символа сразу после закрывающей '}', или -1 если объект не найден.</returns>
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
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (c == '"')
            {
                inString = true;
                continue;
            }

            if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i + 1; // позиция сразу после закрывающей '}'
                }
            }
        }

        return -1;
    }

    public void Dispose()
    {
        if (_ownsHtmlSource && _htmlSource is IDisposable disposable)
        {
            disposable.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
