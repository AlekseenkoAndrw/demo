using System.Diagnostics;

namespace OrdDemo.Api;

/// <summary>
/// Атрибуты, по которым в Jaeger можно найти документ или все отправки по договору.
/// </summary>
public static class OrdActivityExtensions
{
    /// <summary>
    /// Записывает идентификаторы в текущий спан. У статистики сохраняем также номера креатива и акта.
    /// </summary>
    public static void EnrichWithOrdData(this Activity? activity, OrdCommand command)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetTag("app.ord.entity.type", command.EntityType.ToString().ToLowerInvariant());

        switch (command.EntityType)
        {
            case OrdEntityType.Creative:
                activity.SetTag("app.ord.creative.id", command.EntityId);
                break;

            case OrdEntityType.Invoice:
                activity.SetTag("app.ord.invoice.id", command.EntityId);
                break;

            case OrdEntityType.Statistics:
                activity.SetTag("app.ord.statistics.id", command.EntityId);
                break;
        }

        if (command.ContractId is not null)
        {
            // В эксперименте с семплированием у всех шести актов один contractId.
            activity.SetTag("app.ord.contract.id", command.ContractId);
        }

        if (command.CreativeId is not null)
        {
            activity.SetTag("app.ord.creative.id", command.CreativeId);
        }

        if (command.InvoiceId is not null)
        {
            activity.SetTag("app.ord.invoice.id", command.InvoiceId);
        }
    }
}