"""По результатам фоновой отправки сверяем связи спанов в Jaeger и идентификаторы в логах Collector."""
import json
import pathlib
import subprocess
import time
import urllib.request

root = pathlib.Path(__file__).resolve().parent.parent
rows = [json.loads(line) for line in (root / "evidence/background-verification.txt").read_text().splitlines() if line.startswith("{")]
assert len(rows) == 4

def trace(trace_id):
    end = time.monotonic() + 25
    while time.monotonic() < end:
        try:
            with urllib.request.urlopen("http://localhost:16686/api/traces/" + trace_id, timeout=5) as r:
                data = json.load(r)["data"]
                if data:
                    return data[0]
        except Exception:
            pass
        time.sleep(1)
    raise AssertionError(f"Trace отсутствует: {trace_id}")

for i, row in enumerate(rows):
    parent = row["accepted"]["traceId"]
    worker = row["result"]["workerTraceId"]
    a = trace(parent)
    b = trace(worker) if parent != worker else a
    producer = next(s for s in a["spans"] if s["operationName"] == "invoice.enqueue")
    consumer = next(s for s in b["spans"] if s["operationName"] == "invoice.consume")
    match = [r for r in consumer["references"] if r["traceID"] == parent and r["spanID"] == producer["spanID"]]
    assert any(r["refType"] == ("FOLLOWS_FROM" if row["linked"] else "CHILD_OF") for r in match), consumer
    assert any(s["operationName"] == "erir.mock.process" for s in b["spans"])
    if row["fail"]:
        assert any(t["key"] == "error" and t["value"] is True for t in consumer["tags"]), consumer
    (root / f"evidence/trace-{i}-request.json").write_text(json.dumps(a, ensure_ascii=False, indent=2))
    if parent != worker:
        (root / f"evidence/trace-{i}-worker.json").write_text(json.dumps(b, ensure_ascii=False, indent=2))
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
