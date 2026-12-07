namespace ScheduleApp.Shared.Interfaces;

using ScheduleApp.Shared.Models;

/// <summary>
/// Интерфейс парсера расписания с целевого сайта (kiosk.marsu.ru).
/// Данные встроены в HTML в вызове BX.Citrus.Vue.Component.GroupSchedule({...}).
/// </summary>
public interface IScheduleParser
{
    /// <summary>
    /// Загружает и парсит расписание для указанной группы.
    /// </summary>
    /// <param name="groupId">Идентификатор группы на сайте.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    Task<GroupScheduleDto> ParseScheduleAsync(int groupId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Проверяет доступность сайта.
    /// </summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);
}
