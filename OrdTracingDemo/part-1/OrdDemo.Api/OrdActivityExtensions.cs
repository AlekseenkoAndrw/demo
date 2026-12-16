using System.Diagnostics;

namespace OrdDemo.Api;

/// <summary>
/// Добавляет к операциям трассировки единообразные диагностические атрибуты ОРД.
/// </summary>
public static class OrdActivityExtensions
{
    /// <summary>
    /// Добавляет тип данных и доступные идентификаторы документов. Если операция не создана, ничего не делает.
    /// </summary>
    /// <param name="activity">Операция трассировки; может отсутствовать, если источник не прослушивается.</param>
    /// <param name="command">Данные передаваемой операции и параметры имитации задержки или ошибки.</param>
    public static void EnrichWithOrdData(
        this Activity? activity,
        OrdCommand command)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetTag(
            "app.ord.entity.type",
            command.EntityType.ToString().ToLowerInvariant());

        switch (command.EntityType)
        {
            case OrdEntityType.Creative:
                activity.SetTag("app.ord.creative.id", command.EntityId);
                break;

            case OrdEntityType.Invoice:
                activity.SetTag("app.ord.invoice.id", command.EntityId);
                break;

            case OrdEntityType.Statistics:
                activity.SetTag(
                    "app.ord.statistics.id",
                    command.EntityId);
                break;
        }

        if (command.ContractId is not null)
        {
            activity.SetTag(
                "app.ord.contract.id",
                command.ContractId);
        }

        if (command.CreativeId is not null)
        {
            activity.SetTag(
                "app.ord.creative.id",
                command.CreativeId);
        }

        if (command.InvoiceId is not null)
        {
            activity.SetTag(
                "app.ord.invoice.id",
                command.InvoiceId);
        }
    }
}