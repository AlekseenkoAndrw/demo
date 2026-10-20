using System.ComponentModel;

namespace OrdDemo.Api;

/// <summary>
/// Данные запроса на передачу креатива в учебный шлюз.
/// </summary>
/// <param name="CreativeId">Идентификатор креатива.</param>
/// <param name="ContractId">Идентификатор договора.</param>
/// <param name="Slow">Если true, учебный шлюз увеличивает время обработки с 90 до 1800 мс.</param>
/// <param name="Fail">Если true, учебный шлюз возвращает HTTP 503 вместо подтверждения приёма.</param>
public sealed record RegisterCreativeRequest(
    string CreativeId,
    string ContractId,
    [property: DefaultValue(false)] bool Slow = false,
    [property: DefaultValue(false)] bool Fail = false);

/// <summary>
/// Данные запроса на передачу акта в учебный шлюз.
/// </summary>
/// <param name="InvoiceId">Идентификатор акта.</param>
/// <param name="ContractId">Идентификатор договора.</param>
/// <param name="Amount">Сумма акта; API принимает только положительное значение.</param>
/// <param name="Slow">Если true, учебный шлюз увеличивает время обработки с 90 до 1800 мс.</param>
/// <param name="Fail">Если true, учебный шлюз возвращает HTTP 503 вместо подтверждения приёма.</param>
public sealed record RegisterInvoiceRequest(
    string InvoiceId,
    string ContractId,
    decimal Amount,
    [property: DefaultValue(false)] bool Slow = false,
    [property: DefaultValue(false)] bool Fail = false);

/// <summary>
/// Данные запроса на передачу статистики показов в учебный шлюз.
/// </summary>
/// <param name="StatisticsId">Идентификатор набора статистики показов.</param>
/// <param name="CreativeId">Идентификатор креатива.</param>
/// <param name="InvoiceId">Идентификатор акта.</param>
/// <param name="Impressions">Количество показов; API принимает ноль и положительные значения.</param>
/// <param name="Slow">Если true, учебный шлюз увеличивает время обработки с 90 до 1800 мс.</param>
/// <param name="Fail">Если true, учебный шлюз возвращает HTTP 503 вместо подтверждения приёма.</param>
public sealed record SubmitStatisticsRequest(
    string StatisticsId,
    string CreativeId,
    string InvoiceId,
    long Impressions,
    [property: DefaultValue(false)] bool Slow = false,
    [property: DefaultValue(false)] bool Fail = false);

/// <summary>
/// Тип данных, обрабатываемых учебным API.
/// </summary>
public enum OrdEntityType
{
    /// <summary>
    /// Рекламный креатив.
    /// </summary>
    Creative,

    /// <summary>
    /// Акт по договору.
    /// </summary>
    Invoice,

    /// <summary>
    /// Статистика показов рекламы.
    /// </summary>
    Statistics
}

/// <summary>
/// Общие данные операции, сформированные из запроса одного из трёх маршрутов API.
/// </summary>
/// <param name="EntityType">Тип передаваемых данных; определяет названия операций трассировки.</param>
/// <param name="EntityId">Идентификатор креатива, акта или набора статистики, передаваемого в операции.</param>
/// <param name="ContractId">Идентификатор договора для креатива или акта; отсутствует при передаче статистики.</param>
/// <param name="CreativeId">Идентификатор связанного креатива при передаче статистики.</param>
/// <param name="InvoiceId">Идентификатор связанного акта при передаче статистики.</param>
/// <param name="Amount">Сумма акта; для других типов данных не задаётся.</param>
/// <param name="Impressions">Количество показов; задаётся при передаче статистики.</param>
/// <param name="Slow">Если true, учебный шлюз увеличивает время обработки с 90 до 1800 мс.</param>
/// <param name="Fail">Если true, учебный шлюз возвращает HTTP 503 вместо подтверждения приёма.</param>
public sealed record OrdCommand(
    OrdEntityType EntityType,
    string EntityId,
    string? ContractId = null,
    string? CreativeId = null,
    string? InvoiceId = null,
    decimal? Amount = null,
    long? Impressions = null,
    [property: DefaultValue(false)] bool Slow = false,
    [property: DefaultValue(false)] bool Fail = false);

/// <summary>
/// Данные HTTP-запроса от основного API к учебному шлюзу.
/// </summary>
/// <param name="Operation">Название бизнес-операции: creative.register, invoice.register или statistics.submit.</param>
/// <param name="EntityId">Идентификатор креатива, акта или набора статистики, передаваемого в операции.</param>
/// <param name="Slow">Если true, учебный шлюз увеличивает время обработки с 90 до 1800 мс.</param>
/// <param name="Fail">Если true, учебный шлюз возвращает HTTP 503 вместо подтверждения приёма.</param>
public sealed record GatewaySubmission(
    string Operation,
    string EntityId,
    [property: DefaultValue(false)] bool Slow,
    [property: DefaultValue(false)] bool Fail);