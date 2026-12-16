# OrdTracingDemo: часть 2

Пример фоновой передачи акта в учебный шлюз. Выполняйте команды из папки `part-2`.

## Запуск

```sh
docker compose up -d --build
python3 scripts/verify_background.py
```

Откройте [Swagger](http://localhost:5201/swagger/index.html), [Kibana Discover](http://localhost:5601/app/discover) и [Jaeger](http://localhost:16686/).
Collector передаёт журналы в Logstash, который записывает события в поток Elasticsearch `logs-ord-default`.
Трассировки Collector отправляет в Jaeger. Контейнеры можно проверить командой `docker compose ps`.
В Discover выберите **All logs** и введите в строку поиска `attributes.InvoiceId: "ACT-KIBANA-03"`, подставив номер своего акта. Откройте запись уровня `Error` и скопируйте поле `trace.id` в **Lookup by Trace ID** на стартовой странице Jaeger.

Чтобы сохранить журнал Collector в файл, выполните из папки `part-2`:

```sh
docker compose logs --no-color otel-collector > collector.log
```

Чтобы проверить трассировки и логи, выполните до переключения Collector:

```sh
mkdir -p evidence
python3 scripts/verify_background.py > evidence/background-verification.txt
python3 scripts/verify_telemetry.py
```

Режим head sampling устанавливается переменной `DEMO_SAMPLING_RATIO` (по умолчанию 1.0). Например, `DEMO_SAMPLING_RATIO=0.1 docker compose up -d --force-recreate ord-demo-api`.

Для tail sampling используйте:

```sh
DEMO_SAMPLING_RATIO=1.0 docker compose -f docker-compose.yml -f compose.tail.yml up -d --build
```

Автоматическая проверка: `python3 scripts/verify_sampling.py tail`. Сравните быстрый успешный вызов (slow=false, fail=false), медленный (slow=true), ошибочный (fail=true). Подождите не менее 20 секунд после завершения. Приблизительный порог latency: 1 секунда. SDK sampling должен быть 1 для потока, который требуется оценить в Collector. Оригинальный compose-файл всегда можно вернуть обычным `docker compose up -d --build`.

```sh
docker compose down
```

Учебные ограничения: очередь и статусы в памяти, один обработчик, без гарантии доставки и повторов, без доступа к реальной внешней системе. Не использовать для production.
