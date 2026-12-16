# OpenTelemetry в ASP.NET Core: рабочий пример

Два Minimal API на .NET 10 из статьи: `OrdDemo.Api` и `Erir.Mock.Api`.
Настройка из раздела 3 дополнена моделями, репозиторием, маршрутами,
бизнес-span'ами и атрибутами из разделов 4–5, чтобы решение запускалось целиком.

## Запуск целиком в Docker

Нужен Docker с Compose. Все команды выполняются из папки `part-1`.

```sh
docker compose up -d --build
```

- Основной API: http://localhost:5201
- Mock API: http://localhost:5202/internal/submissions (POST)
- Jaeger: http://localhost:16686
- OTLP/HTTP Collector: http://localhost:4318/v1/traces

Оба приложения отправляют OTLP/HTTP в Collector, который пересылает
трассировки в Jaeger по OTLP/gRPC. Внутри Docker используются имена сервисов,
а не `localhost`. Порты опубликованы только на локальном интерфейсе.
При первом запуске дождитесь загрузки образов и старта приложений.

```sh
curl -i http://localhost:5201/api/invoices \
  -H 'Content-Type: application/json' \
  -d '{"invoiceId":"ACT-12345","contractId":"CONTRACT-1001","amount":125000,"slow":true}'
```

Ожидается HTTP 202 с `operationId`, `status: submitted_to_gateway` и `traceId`.
В Jaeger выберите `mediascout-demo-api` или откройте
`http://localhost:16686/trace/<traceId>`. Экспорт выполняется пакетами,
поэтому трассировка может появиться через несколько секунд.

```sh
docker compose logs -f ord-demo-api erir-mock-api otel-collector
docker compose down
```

## Локальный запуск API

Нужен SDK .NET 10. Версии NuGet закреплены в проектах и `packages.lock.json`.

```sh
docker compose up -d --build jaeger otel-collector
dotnet restore ../OrdTracingDemo.slnx --locked-mode
dotnet build ../OrdTracingDemo.slnx -c Release --no-restore
```

В двух отдельных терминалах:

```sh
dotnet run --project Erir.Mock.Api --no-launch-profile -- --urls=http://localhost:5202
```

```sh
dotnet run --project OrdDemo.Api --no-launch-profile -- --urls=http://localhost:5201
```

Если ранее запускали весь Compose, сначала выполните `docker compose down`,
чтобы освободить порты API. Профили запуска также содержат порты 5201 и 5202.

Настройки можно переопределить переменными окружения:

- `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`: полный URL, включая `/v1/traces`;
  по умолчанию `http://localhost:4318/v1/traces`.
- `ErirMock__BaseUrl`: адрес mock для основного API;
  по умолчанию `http://localhost:5202`.

## Проверка

Запросы для всех маршрутов и сценариев находятся в `requests.http`.
`slow: true` добавляет задержку около 1,8 секунды в mock.
`fail: true` приводит к HTTP 503 от mock и HTTP 502 от основного API.
Обычный запрос обрабатывается mock примерно за 90 мс.

Для сквозной проверки нужен Python 3 без дополнительных пакетов:

```sh
python3 scripts/verify.py
```

Проверка отправляет креатив, акт с задержкой, статистику, ошибочный запрос
и некорректные данные. Затем получает трассировки через API Jaeger,
проверяет общий TraceId двух сервисов, связи родителей и потомков,
бизнес-span'ы, длительность задержки, статус ошибки и событие исключения.
Готовность API и экспорт трассировок ожидаются до 60 секунд.
Адреса можно переопределить через `API_URL`, `MOCK_URL` и `JAEGER_URL`.

## Особенности примера

- Имена сервисов: `mediascout-demo-api` и `erir-gateway-mock`.
- Источники Activity: `Mediascout.Demo.Business` и `Erir.Mock.Processing`.
- Входящие и исходящие HTTP-span'ы и W3C Trace Context создаются автоматически.
- Внутренние операции: регистрация/передача, проверка, сохранение,
  отметка об отправке и обработка в mock.
- Репозиторий хранится в памяти; данные и трассировки Jaeger исчезают
  после перезапуска соответствующего контейнера.
- Это учебная имитация: настоящий ЕРИР не вызывается, ERID не выдаётся,
  доставка и повторные попытки не реализованы. Валидация намеренно минимальна.
- OpenTelemetry SDK/exporter: 1.15.3; instrumentation: 1.15.0.
- Collector закреплён на 0.147.0: образ 0.163.0 из статьи не был доступен
  в Docker Registry при проверке.

В .NET 10 для события исключения используется `Activity.AddException()`
вместо устаревшего `RecordException()` из статьи.

Конфигурация Collector включается в его образ при сборке, поэтому Docker
не требуется доступ к папке Documents через bind mount. После изменения
`otel-collector.yaml` выполните `docker compose up -d --build otel-collector`.

## Swagger

Документация доступна при обоих вариантах запуска:

- Основной API: http://localhost:5201/swagger
- Учебный шлюз: http://localhost:5202/swagger

В Swagger UI можно заполнить тело запроса и отправить его кнопкой Execute.
Поля моделей описаны комментариями из C#; маршруты содержат назначение
и возможные коды ответов. Параметры `slow` и `fail` позволяют проверить
задержку и ошибку прямо из интерфейса.

Описание OpenAPI: `/swagger/v1/swagger.json` на адресе каждого API.
После изменения проекта пересоберите контейнеры: `docker compose up -d --build`.
