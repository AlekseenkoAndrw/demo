"""По результатам фоновой отправки сверяем связи спанов в Jaeger и идентификаторы в логах Collector."""
import json
import pathlib
import subprocess
import time
import urllib.error
import urllib.request

root = pathlib.Path(__file__).resolve().parent.parent
rows = [json.loads(line) for line in (root / "evidence/background-verification.txt").read_text().splitlines() if line.startswith("{")]
assert len(rows) == 4


def trace(trace_id, *required_spans):
    # API и шлюз отправляют спаны независимо. Jaeger может уже показать вызов шлюза,
    # пока спан обработчика ещё в пути. Ждём только те шаги, которые нужны для проверки.
    missing = set(required_spans)
    end = time.monotonic() + 25
    while time.monotonic() < end:
        try:
            with urllib.request.urlopen("http://localhost:16686/api/traces/" + trace_id, timeout=5) as response:
                data = json.load(response)["data"]
            if data:
                missing = set(required_spans) - {span["operationName"] for span in data[0]["spans"]}
                if not missing:
                    return data[0]
        except urllib.error.HTTPError as error:
            if error.code != 404:
                raise
        time.sleep(1)
    raise AssertionError(f"В трассировке {trace_id} не дождались спанов {sorted(missing)}")


for i, row in enumerate(rows):
    parent = row["accepted"]["traceId"]
    worker = row["result"]["workerTraceId"]
    if parent == worker:
        request_trace = worker_trace = trace(parent, "invoice.enqueue", "invoice.consume", "erir.mock.process")
    else:
        request_trace = trace(parent, "invoice.enqueue")
        worker_trace = trace(worker, "invoice.consume", "erir.mock.process")
    producer = next(s for s in request_trace["spans"] if s["operationName"] == "invoice.enqueue")
    consumer = next(s for s in worker_trace["spans"] if s["operationName"] == "invoice.consume")
    match = [r for r in consumer["references"] if r["traceID"] == parent and r["spanID"] == producer["spanID"]]
    assert any(r["refType"] == ("FOLLOWS_FROM" if row["linked"] else "CHILD_OF") for r in match), consumer
    if row["fail"]:
        assert any(t["key"] == "error" and t["value"] is True for t in consumer["tags"]), consumer
    (root / f"evidence/trace-{i}-request.json").write_text(json.dumps(request_trace, ensure_ascii=False, indent=2))
    if parent != worker:
        (root / f"evidence/trace-{i}-worker.json").write_text(json.dumps(worker_trace, ensure_ascii=False, indent=2))
    print("PASS", row["linked"], row["fail"], match)
logs = subprocess.check_output(["docker", "compose", "logs", "--no-color", "otel-collector"], cwd=root, text=True, stderr=subprocess.STDOUT)
(root / "evidence/collector-logs.txt").write_text(logs)
import re
records = re.split(r"LogRecord #\d+", logs)
for row in rows:
    for message, trace_id in [("Акт принят в очередь", row["accepted"]["traceId"]),
                              ("Не удалось передать акт" if row["fail"] else "Акт принят учебным шлюзом", row["result"]["workerTraceId"])]:
        assert any(message in record and f"Trace ID: {trace_id}" in record
                   and row["accepted"]["operationId"] in record for record in records), (row, message)
print("PASS: 4 трассировки и корреляция журналов")
