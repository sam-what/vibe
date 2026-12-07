using System.Net;
using Microsoft.Extensions.Logging;

namespace ScheduleApp.Shared.Services;

/// <summary>
/// Ротация списка прокси. При ошибке переключается на следующий.
/// Список прокси задаётся в переменной окружения PROXY_LIST через запятую:
/// http://ip1:port,http://ip2:port,http://user:pass@ip3:port
/// </summary>
public class ProxyRotator
{
    private readonly ILogger<ProxyRotator> _logger;
    private readonly List<(Uri Uri, NetworkCredential? Credentials)> _proxies = new();
    private int _currentIndex = 0;

    public ProxyRotator(ILogger<ProxyRotator> logger, string? proxyList)
    {
        _logger = logger;

        if (string.IsNullOrWhiteSpace(proxyList))
        {
            _logger.LogWarning("Список прокси не задан. Парсинг будет без прокси.");
            return;
        }

        var items = proxyList.Split(',' , StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var item in items)
        {
            try
            {
                var uri = new Uri(item.Trim());
                NetworkCredential? creds = null;

                // Поддержка формата http://user:pass@ip:port
                if (!string.IsNullOrEmpty(uri.UserInfo))
                {
                    var parts = uri.UserInfo.Split(':', 2);
                    creds = new NetworkCredential(parts[0], parts.Length > 1 ? parts[1] : string.Empty);
                }

                _proxies.Add((uri, creds));
                _logger.LogInformation("Добавлен прокси: {ProxyUri}", uri);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Некорректный адрес прокси: {ProxyItem}", item);
            }
        }

        _logger.LogInformation("Всего рабочих прокси в списке: {Count}", _proxies.Count);
    }

    public bool HasProxies => _proxies.Count > 0;

    /// <summary>
    /// Вернуть текущий прокси для HttpClientHandler.
    /// </summary>
    public (WebProxy? Proxy, NetworkCredential? Credentials) GetCurrent()
    {
        if (_proxies.Count == 0)
            return (null, null);

        var (uri, creds) = _proxies[_currentIndex];
        var proxy = new WebProxy(uri)
        {
            Credentials = creds,
            UseDefaultCredentials = false
        };
        return (proxy, creds);
    }

    /// <summary>
    /// Переключиться на следующий прокси после ошибки.
    /// </summary>
    public void Rotate()
    {
        if (_proxies.Count <= 1) return;
        _currentIndex = (_currentIndex + 1) % _proxies.Count;
        _logger.LogInformation("Переключение на прокси #{Index}: {Uri}", _currentIndex + 1, _proxies[_currentIndex].Uri);
    }

    /// <summary>
    /// Сбросить к первому прокси.
    /// </summary>
    public void Reset()
    {
        _currentIndex = 0;
    }
}
