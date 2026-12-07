using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ScheduleApp.Shared.Interfaces;
using ScheduleApp.Shared.Models;
using ScheduleApp.Shared.Services;

namespace ScheduleApp.Parser.Services;

/// <summary>
/// Парсер расписания с сайта https://kiosk.marsu.ru/timetable/{groupId}/.
/// Поддерживает ротацию прокси при ошибках сети.
/// </summary>
public sealed class MarsRuScheduleParser : IScheduleParser
{
    private const string BaseUrl = "https://kiosk.marsu.ru/timetable/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ProxyRotator _proxyRotator;
    private readonly ILogger<MarsRuScheduleParser> _logger;

    public MarsRuScheduleParser(
        IHttpClientFactory httpClientFactory,
        ProxyRotator proxyRotator,
        ILogger<MarsRuScheduleParser> logger)
    {
        _httpClientFactory = httpClientFactory;
        _proxyRotator = proxyRotator;
        _logger = logger;
    }

    public async Task<GroupScheduleDto> ParseScheduleAsync(int groupId, CancellationToken cancellationToken = default)
    {
        if (groupId <= 0)
            throw new ArgumentException("Идентификатор группы должен быть положительным числом.", nameof(groupId));

        string url = BaseUrl + groupId + "/";
        _logger.LogInformation("Загрузка расписания группы {GroupId} с {Url}", groupId, url);

        // Пробуем все прокси по очереди, пока не получим успешный ответ
        Exception? lastException = null;

        // Ограничиваем 20 попыток (достаточно для любого списка прокси).
        int maxTry = 20;

        for (int attempt = 0; attempt < maxTry; attempt++)
        {
            var (proxy, creds) = _proxyRotator.GetCurrent();

            try
            {
                var handler = new HttpClientHandler();
                if (proxy is not null)
                {
                    handler.Proxy = proxy;
                    handler.UseProxy = true;
                }

                using var client = new HttpClient(handler);
                client.DefaultRequestHeaders.Add("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36");
                client.Timeout = TimeSpan.FromSeconds(30);

                var response = await client.GetAsync(url, cancellationToken);
                response.EnsureSuccessStatusCode();
                string html = await response.Content.ReadAsStringAsync(cancellationToken);

                // Нашли — парсим
                return ParseHtml(html, url);
            }
            catch (OperationCanceledException ex)
            {
                throw new ScheduleParserNetworkException($"Отмена запроса расписания для группы {groupId}.", ex);
            }
            catch (HttpRequestException ex)
            {
                lastException = ex;
                _logger.LogWarning(ex, "Попытка {Attempt} не удалась (прокси {Proxy}). Переключаемся...",
                    attempt + 1, proxy?.Address?.ToString() ?? "прямое подключение");
                _proxyRotator.Rotate();
                continue;
            }
            catch (Exception ex)
            {
                lastException = ex;
                _logger.LogWarning(ex, "Попытка {Attempt} не удалась (прокси {Proxy}). Переключаемся...",
                    attempt + 1, proxy?.Address?.ToString() ?? "прямое подключение");
                _proxyRotator.Rotate();
                continue;
            }
        }

        throw new ScheduleParserNetworkException(
            $"Не удалось загрузить HTML с {url} после {maxTry} попыток через все прокси.", lastException);
    }

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var (proxy, creds) = _proxyRotator.GetCurrent();
            var handler = new HttpClientHandler();
            if (proxy is not null)
            {
                handler.Proxy = proxy;
                handler.UseProxy = true;
            }

            using var client = new HttpClient(handler);
            client.DefaultRequestHeaders.Add("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36");
            client.Timeout = TimeSpan.FromSeconds(10);

            var response = await client.GetAsync(BaseUrl + "1331/", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static GroupScheduleDto ParseHtml(string html, string sourceUrl)
    {
        const string marker = "BX.Citrus.Vue.Component.GroupSchedule(";
        int markerIndex = html.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            throw new ScheduleParserStructureException(
                $"В HTML страницы {sourceUrl} не найден маркер {marker}. Структура сайта могла измениться.");
        }

        int jsonStart = markerIndex + marker.Length;
        int jsonEnd = FindJsonObjectEnd(html, jsonStart);
        if (jsonEnd < 0)
        {
            throw new ScheduleParserStructureException(
                $"Не удалось найти конец JSON-объекта в ответе от {sourceUrl}.");
        }

        int afterJson = jsonEnd;
        while (afterJson < html.Length && char.IsWhiteSpace(html[afterJson]))
            afterJson++;

        if (afterJson + 1 >= html.Length || html[afterJson] != ')' || html[afterJson + 1] != ';')
        {
            throw new ScheduleParserStructureException(
                $"JSON-объект GroupSchedule в HTML от {sourceUrl} не завершается последовательностью ');'.");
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
                ?? throw new ScheduleParserStructureException("Десериализация вернула null.");

            groupDto.SourceUrl = sourceUrl;
            groupDto.FetchedAt = DateTimeOffset.UtcNow;
        }
        catch (JsonException ex)
        {
            throw new ScheduleParserStructureException($"Ошибка десериализации JSON: {ex.Message}", ex);
        }

        return groupDto;
    }

    private static int FindJsonObjectEnd(string html, int jsonStart)
    {
        int depth = 0;
        bool inString = false;
        bool escaped = false;

        for (int i = jsonStart; i < html.Length; i++)
        {
            char c = html[i];

            if (escaped) { escaped = false; continue; }
            if (inString)
            {
                if (c == '\\') escaped = true;
                else if (c == '"') inString = false;
                continue;
            }
            if (c == '"') { inString = true; continue; }

            if (c == '{') depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0) return i + 1;
            }
        }

        return -1;
    }
}
