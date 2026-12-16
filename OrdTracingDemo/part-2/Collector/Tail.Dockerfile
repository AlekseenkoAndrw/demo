FROM otel/opentelemetry-collector-contrib:0.147.0
COPY otel-collector-tail.yaml /etc/otelcol/config.yaml
