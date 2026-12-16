using System.Diagnostics;

/// <summary>
/// Позволяет увидеть в Jaeger, сколько времени заняла обработка документа внутри шлюза.
/// </summary>
public static class MockTelemetry
{
    /// <summary>
    /// По этому имени OpenTelemetry находит источник при вызове AddSource в Program.cs.
    /// </summary>
    public const string SourceName = "Erir.Mock.Processing";

    /// <summary>
    /// Создаёт спан erir.mock.process внутри входящего запроса к шлюзу.
    /// </summary>
    public static readonly ActivitySource Source = new(SourceName);
}