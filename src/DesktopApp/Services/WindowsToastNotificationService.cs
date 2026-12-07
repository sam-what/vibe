using Microsoft.Toolkit.Uwp.Notifications;
using ScheduleApp.Shared.Services;

namespace ScheduleApp.DesktopApp.Services;

/// <summary>
/// Реализация INotificationService через Windows Toast уведомления.
/// Содержимое тоста собирается через Microsoft.Toolkit.Uwp.Notifications.
/// Показ через WinRT API выполняется по имени типа (рефлексия) — без компиляционной
/// зависимости от Windows.UI.Notifications, чтобы работать как консольное приложение net10.0.
/// Если Toast недоступен (не Windows / нет AppUserModelId), вывод дублируется в консоль,
/// что отвечает требованию "или просто консоль/лог для начала".
/// </summary>
public class WindowsToastNotificationService : INotificationService
{
    public async Task ShowAsync(string title, string text, CancellationToken ct = default)
    {
        // Надёжный фолбэк "для начала": всегда пишем в консоль/лог.
        ConsoleLogger.Info($"Toast: {title} — {text}");
        Console.WriteLine($"[TOAST] {title}: {text}");

        try
        {
            // Собираем ToastContent через стабильную API Microsoft.Toolkit.Uwp.Notifications.
            var toastContent = new ToastContent
            {
                Launch = "action=viewSchedule",
                Visual = new ToastVisual
                {
                    BindingGeneric = new ToastBindingGeneric
                    {
                        Children =
                        {
                            new AdaptiveText { Text = title },
                            new AdaptiveText { Text = text }
                        }
                    }
                }
            };
            string xml = toastContent.GetXml();

            // Пытаемся показать настоящий Windows Toast через WinRT API (только Windows).
            var managerType = Type.GetType(
                "Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType=WindowsRuntime");
            var defaultProp = managerType?.GetProperty("Default");
            if (defaultProp is not null)
            {
                var notifier = defaultProp.GetValue(null);
                var notifType = Type.GetType(
                    "Windows.UI.Notifications.ToastNotification, Windows.UI.Notifications, ContentType=WindowsRuntime");
                var ctor = notifType?.GetConstructor(new[] { typeof(string) });
                var notification = ctor?.Invoke(new object?[] { xml });
                var showMethod = notifier?.GetType()?.GetMethod("Show");
                showMethod?.Invoke(notifier, null);

                ConsoleLogger.Info("Windows Toast показан.");
            }
            else
            {
                ConsoleLogger.Warn("WinRT ToastNotificationManager недоступен — вывод только в консоль.");
            }
        }
        catch (Exception ex)
        {
            ConsoleLogger.Warn($"Не удалось показать Windows Toast, используется консоль: {ex.Message}");
        }

        await Task.CompletedTask;
    }
}
