"""В режиме tail ищем в Jaeger медленную отправку и ошибку. В режиме head-zero не ждём ни одной трассировки."""
import json
import sys
import time
import urllib.request
import urllib.error
from verify_background import request

mode = sys.argv[1] if len(sys.argv)>1 else "tail"
assert mode in ("tail", "head-zero")
cases = [("fast", False, False), ("slow", True, False), ("error", False, True)]
rows = []
for name, slow, fail in cases:
    code, accepted = request("/api/invoices/background?linked=false", {
        "invoiceId": "SAMPLING-" + name, "contractId": "DEMO", "amount": 100,
        "slow": slow, "fail": fail})
    assert code == 202, accepted
    deadline = time.monotonic() + 10
    while time.monotonic() < deadline:
        _, result = request("/api/invoices/background/" + accepted["operationId"])
        if result["status"] not in ("queued", "processing"):
            break
        time.sleep(.1)
    assert result["status"] == ("failed" if fail else "submitted_to_gateway"), result
    rows.append((name, accepted["traceId"]))
time.sleep(25 if mode == "tail" else 8)
for name, tid in rows:
    try:
        with urllib.request.urlopen("http://localhost:16686/api/traces/" + tid) as response:
            present = bool(json.load(response)["data"])
    except urllib.error.HTTPError as error:
        if error.code != 404:
            raise
        present = False
    expected = mode == "tail" and name != "fast"
    print(json.dumps({"case": name, "traceId": tid, "inJaeger": present, "expected": expected}), flush=True)
    assert present == expected, (name, tid, present, expected)
print("PASS:", mode)
