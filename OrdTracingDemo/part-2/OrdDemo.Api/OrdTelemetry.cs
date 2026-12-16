using System.Diagnostics;

namespace OrdDemo.Api;

/// <summary>
/// Объединяет шаги обработки документа, которые мы сами добавили к HTTP-трассировке.
/// </summary>
public static class OrdTelemetry
{
    /// <summary>
    /// По этому имени в Program.cs подключаем источник к OpenTelemetry через AddSource.
    /// </summary>
    public const string SourceName = "Mediascout.Demo.Business";

    /// <summary>
    /// Через этот источник создаём спаны от постановки акта в очередь до подтверждения отправки.
    /// </summary>
    public static readonly ActivitySource Source = new(SourceName);
}