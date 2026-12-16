"""Сверяем статус отправки и сравниваем traceId с workerTraceId при linked=false и linked=true."""
import json
import time
import urllib.request
import urllib.error

base = "http://127.0.0.1:5201"

def request(path, payload=None):
    data = None if payload is None else json.dumps(payload).encode()
    req = urllib.request.Request(base + path, data=data, headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=10) as r:
            return r.status, json.load(r)
    except urllib.error.HTTPError as e:
        return e.code, None

def run(linked, fail, slow=True):
    invoice = {"invoiceId": f"DEMO-{linked}-{fail}", "contractId": "DEMO-C", "amount": 100,
               "slow": slow, "fail": fail}
    code, accepted = request(f"/api/invoices/background?linked={str(linked).lower()}", invoice)
    assert code == 202 and accepted["status"] == "queued", (code, accepted)
    path = "/api/invoices/background/" + accepted["operationId"]
    code, result = request(path)
    assert code == 200 and result["status"] in ("queued", "processing"), result
    deadline = time.monotonic() + 12
    while time.monotonic() < deadline:
        _, result = request(path)
        if result["status"] not in ("queued", "processing"):
            break
        time.sleep(.1)
    assert result["status"] == ("failed" if fail else "submitted_to_gateway"), result
    assert result["operationId"] == accepted["operationId"]
    assert result["workerTraceId"] and accepted["traceId"]
    assert (result["workerTraceId"] != accepted["traceId"]) == linked, (accepted, result)
    print(json.dumps({"linked": linked, "fail": fail, "accepted": accepted, "result": result},
                     ensure_ascii=False), flush=True)

if __name__ == "__main__":
    code, _ = request("/api/invoices/background", {"invoiceId": "", "contractId": "C", "amount": 0})
    assert code == 400, code
    for linked in (False, True):
        for fail in (False, True):
            run(linked, fail)
    print("PASS: 5 сценариев (приём, статус, ошибка, общий TraceId, связанный TraceId)")
