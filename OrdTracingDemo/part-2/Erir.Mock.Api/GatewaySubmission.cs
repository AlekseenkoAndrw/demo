using System.ComponentModel;

/// <summary>
/// Тело запроса, который API ОРД отправляет на /internal/submissions.
/// Контекст трассировки приходит отдельно в HTTP-заголовке traceparent.
/// </summary>
/// <param name="Operation">Имя операции в Jaeger, например invoice.register для акта.</param>
/// <param name="EntityId">Номер документа, который передаём шлюзу.</param>
/// <param name="Slow">При true шлюз ждёт 1,8 секунды вместо 90 мс.</param>
/// <param name="Fail">При true после задержки шлюз отвечает кодом 503 вместо 202.</param>
public sealed record GatewaySubmission(
    string Operation,
    string EntityId,
    [property: DefaultValue(false)] bool Slow,
    [property: DefaultValue(false)] bool Fail);