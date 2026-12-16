# Collector присылает логи пачкой. Для каждой записи создаём отдельное событие,
# чтобы в Discover по attributes.InvoiceId были видны все шаги отправки акта.
def attributes(entries)
  (entries || []).to_h { |entry| [entry.fetch("key"), entry.fetch("value").values.first] }
end

def filter(batch)
  events = []
  (batch.get("[@metadata][otlp][resourceLogs]") || []).each do |resource|
    resource_attributes = attributes(resource.dig("resource", "attributes"))
    resource.fetch("scopeLogs", []).each do |scope|
      scope.fetch("logRecords", []).each do |record|
        fields = {
          "service" => { "name" => resource_attributes["service.name"] },
          "log" => { "level" => record["severityText"], "logger" => scope.dig("scope", "name") },
          "message" => record.dig("body", "stringValue"),
          "attributes" => attributes(record["attributes"])
        }
        fields["trace"] = { "id" => record["traceId"] } if record["traceId"]
        fields["span"] = { "id" => record["spanId"] } if record["spanId"]
        if record["timeUnixNano"]
          seconds, nanos = record["timeUnixNano"].to_i.divmod(1_000_000_000)
          fields["@timestamp"] = LogStash::Timestamp.new(Time.at(seconds, nanos, :nanosecond).utc)
        end
        events << LogStash::Event.new(fields)
      end
    end
  end
  events
end
