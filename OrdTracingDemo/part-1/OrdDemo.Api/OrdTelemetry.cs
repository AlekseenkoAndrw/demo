using System.Diagnostics;

namespace OrdDemo.Api;

/// <summary>
/// Предоставляет общий источник пользовательских операций трассировки основного API.
/// </summary>
public static class OrdTelemetry
{
    /// <summary>
    /// Имя источника, на который подписывается OpenTelemetry при вызове AddSource.
    /// </summary>
    public const string SourceName = "Mediascout.Demo.Business";

    /// <summary>
    /// Источник для создания операций трассировки бизнес-этапов; используется всеми запросами приложения.
    /// </summary>
    public static readonly ActivitySource Source =
        new(SourceName);
}