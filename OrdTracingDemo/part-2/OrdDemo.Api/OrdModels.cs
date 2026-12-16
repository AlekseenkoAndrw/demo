using System.ComponentModel;

namespace OrdDemo.Api;

/// <summary>
/// Креатив и договор, по которому его размещают.
/// </summary>
/// <param name="CreativeId">Идентификатор креатива. Укажите его же при передаче статистики.</param>
/// <param name="ContractId">Номер договора, к которому относится креатив.</param>
/// <param name="Slow">При true шлюз ждёт 1,8 секунды вместо 90 мс.</param>
/// <param name="Fail">При true после задержки шлюз отвечает кодом 503 вместо 202.</param>
public sealed record RegisterCreativeRequest(
    string CreativeId,
    string ContractId,
    [property: DefaultValue(false)] bool Slow = false,
    [property: DefaultValue(false)] bool Fail = false);

/// <summary>
/// Один и тот же акт можно отправить напрямую или поставить в очередь.
/// </summary>
/// <param name="InvoiceId">Номер акта у клиента. В Discover ищите его по полю attributes.InvoiceId.</param>
/// <param name="ContractId">Номер договора. В Jaeger он попадёт в атрибут app.ord.contract.id.</param>
/// <param name="Amount">Сумма акта. При нуле или отрицательном значении API вернёт 400.</param>
/// <param name="Slow">При true шлюз ждёт 1,8 секунды вместо 90 мс.</param>
/// <param name="Fail">При true после задержки шлюз отвечает кодом 503 вместо 202.</param>
public sealed record RegisterInvoiceRequest(
    string InvoiceId,
    string ContractId,
    decimal Amount,
    [property: DefaultValue(false)] bool Slow = false,
    [property: DefaultValue(false)] bool Fail = false);

/// <summary>
/// Сколько раз показали креатив и к какому акту относятся показы.
/// </summary>
/// <param name="StatisticsId">Идентификатор набора статистики.</param>
/// <param name="CreativeId">Идентификатор креатива, для которого посчитали показы.</param>
/// <param name="InvoiceId">Номер акта, к которому относятся показы.</param>
/// <param name="Impressions">Количество показов. Если показов не было, укажите 0.</param>
/// <param name="Slow">При true шлюз ждёт 1,8 секунды вместо 90 мс.</param>
/// <param name="Fail">При true после задержки шлюз отвечает кодом 503 вместо 202.</param>
public sealed record SubmitStatisticsRequest(
    string StatisticsId,
    string CreativeId,
    string InvoiceId,
    long Impressions,
    [property: DefaultValue(false)] bool Slow = false,
    [property: DefaultValue(false)] bool Fail = false);

/// <summary>
/// От вида документа зависят имена шагов и набор атрибутов в Jaeger.
/// </summary>
public enum OrdEntityType
{
    /// <summary>Передача креатива (creative.register).</summary>
    Creative,

    /// <summary>Передача акта (invoice.register).</summary>
    Invoice,

    /// <summary>Передача статистики показов (statistics.submit).</summary>
    Statistics
}

/// <summary>
/// Сервис регистрации принимает документы всех трёх видов в одном формате.
/// </summary>
/// <param name="EntityType">Что отправляем в шлюз.</param>
/// <param name="EntityId">Идентификатор самого документа. При отправке акта сюда попадёт его invoiceId.</param>
/// <param name="ContractId">Договор, к которому относится акт или креатив.</param>
/// <param name="CreativeId">Креатив, на который ссылается статистика.</param>
/// <param name="InvoiceId">Акт, на который ссылается статистика.</param>
/// <param name="Amount">Сумма из запроса на передачу акта.</param>
/// <param name="Impressions">Число показов из запроса на передачу статистики.</param>
/// <param name="Slow">Увеличить время ответа шлюза.</param>
/// <param name="Fail">Воспроизвести ошибку шлюза.</param>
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
/// Учебному шлюзу достаточно имени операции, номера документа и двух флагов для выбора ответа.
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