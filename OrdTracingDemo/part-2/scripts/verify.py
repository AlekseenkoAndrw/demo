#!/usr/bin/env python3
"""Проверяем Swagger обоих API и трассировки прямой отправки документов.

Запускайте на стандартном стенде с DEMO_SAMPLING_RATIO=1.0 без tail sampling.
В этом режиме в Jaeger должны попасть и быстрые успешные запросы.
"""
import json
import os
import time
import urllib.error
import urllib.request

API = os.getenv('API_URL', 'http://localhost:5201').rstrip('/')
MOCK = os.getenv('MOCK_URL', 'http://localhost:5202').rstrip('/')
JAEGER = os.getenv('JAEGER_URL', 'http://localhost:16686').rstrip('/')

HTTP_METHODS = {'get', 'put', 'post', 'delete', 'options', 'head', 'patch', 'trace'}


def request(url, payload=None):
    data = None if payload is None else json.dumps(payload).encode()
    req = urllib.request.Request(url, data=data, headers={'Content-Type': 'application/json'})
    try:
        response = urllib.request.urlopen(req, timeout=10)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        body = response.read()
        return response.status, json.loads(body) if body else None


def wait_for(call, description):
    deadline = time.monotonic() + 60
    last_error = None
    while time.monotonic() < deadline:
        try:
            result = call()
            if result:
                return result
        except (OSError, ValueError, AssertionError) as error:
            last_error = error
        time.sleep(1)
    raise AssertionError(f'{description}: превышено время ожидания; {last_error}')


def check_swagger(base, expected, model, field):
    def load_swagger():
        code, spec = request(base + '/swagger/v1/swagger.json')
        if code != 200:
            return None
        with urllib.request.urlopen(base + '/swagger/index.html', timeout=10) as response:
            if response.status != 200 or 'Swagger UI' not in response.read().decode():
                return None
        return spec

    # Ждём запуска сервиса. Если Swagger уже доступен, сразу показываем расхождения в контракте.
    spec = wait_for(load_swagger, 'Swagger не готов: ' + base)
    paths = spec['paths']
    missing = expected.keys() - paths.keys()
    extra = paths.keys() - expected.keys()
    assert not missing, f'{base}: отсутствуют маршруты {sorted(missing)}'
    assert not extra, f'{base}: лишние маршруты {sorted(extra)}'

    for path, method in expected.items():
        methods = paths[path].keys() & HTTP_METHODS
        assert methods == {method}, f'{path}: ожидали {method.upper()}, получили {sorted(methods)}'
        operation = paths[path][method]
        assert operation.get('summary') and operation.get('description'), f'Нет описания {method.upper()} {path}'

    schemas = spec['components']['schemas']
    assert schemas[model]['properties'][field].get('description'), f'Нет описания {model}.{field}'
    for name, schema in schemas.items():
        properties = schema.get('properties', {})
        for flag in ('slow', 'fail'):
            if flag in properties:
                assert properties[flag].get('default') is False, f'{name}.{flag} по умолчанию должен быть false'
    print('OK Swagger: ' + base + '/swagger')


# Акт ставим в очередь через POST, а за результатом обращаемся через GET с номером операции.
ord_routes = {
    '/api/creatives': 'post',
    '/api/invoices': 'post',
    '/api/statistics': 'post',
    '/api/invoices/background': 'post',
    '/api/invoices/background/{id}': 'get',
}
check_swagger(API, ord_routes, 'RegisterInvoiceRequest', 'invoiceId')
check_swagger(MOCK, {'/internal/submissions': 'post'}, 'GatewaySubmission', 'operation')

wait_for(lambda: request(API + '/api/invoices', {})[0] == 400, 'API не готов')
cases = [
    ('creatives', {'creativeId': 'CREATIVE-418', 'contractId': 'CONTRACT-1001'}, 'creative.register', False),
    ('invoices', {'invoiceId': 'ACT-12345', 'contractId': 'CONTRACT-1001', 'amount': 125000, 'slow': True}, 'invoice.register', False),
    ('statistics', {'statisticsId': 'STAT-2026-09-001', 'creativeId': 'CREATIVE-418', 'invoiceId': 'ACT-12345', 'impressions': 185000}, 'statistics.submit', False),
    ('invoices', {'invoiceId': 'ACT-FAIL', 'contractId': 'CONTRACT-1001', 'amount': 125000, 'fail': True}, 'invoice.register', True),
]
for route, payload, operation, fail in cases:
    code, body = request(API + '/api/' + route, payload)
    assert code == (502 if fail else 202), (code, body)
    trace_id = body['traceId']
    assert len(trace_id) == 32, body

    def exported_trace():
        code, result = request(JAEGER + '/api/traces/' + trace_id)
        if code != 200 or not result.get('data'):
            return None
        trace = result['data'][0]
        spans = trace['spans']
        names = {span['operationName'] for span in spans}
        required = {operation, operation.split('.')[0] + '.validate', 'ord.document.persist', 'erir.mock.process'}
        if not required <= names or (not fail and 'ord.operation.mark_submitted' not in names):
            return None
        assert {p['serviceName'] for p in trace['processes'].values()} == {'mediascout-demo-api', 'erir-gateway-mock'}
        by_id = {span['spanID']: span for span in spans}
        # У прямой отправки один корневой спан. Все остальные шаги должны вести к нему в той же трассировке.
        roots = [s for s in spans if not s.get('references')]
        assert len(roots) == 1, roots
        for span in spans:
            assert span['traceID'] == trace_id
            for ref in span.get('references', []):
                assert ref['traceID'] == trace_id and ref['spanID'] in by_id
        business = next(s for s in spans if s['operationName'] == operation)
        tags = {tag['key']: tag['value'] for tag in business['tags']}
        if fail:
            assert tags.get('error') is True, tags
            assert any(log['fields'] and any(f['key'] == 'event' and f['value'] == 'exception' for f in log['fields']) for log in business.get('logs', []))
            assert 'ord.operation.mark_submitted' not in names
        else:
            assert tags['app.ord.submission.status'] == 'accepted_by_gateway'
        if payload.get('slow'):
            mock = next(s for s in spans if s['operationName'] == 'erir.mock.process')
            assert mock['duration'] >= 1_700_000, mock['duration']
        return trace

    wait_for(exported_trace, f'Трассировка {trace_id} не прошла проверку')
    print(f'OK {route}: HTTP {code}, {operation}, traceId={trace_id}')

for route, payload in [('invoices', {'invoiceId': 'BAD', 'amount': 0}), ('invoices', {'invoiceId': 'BAD'}), ('statistics', {'statisticsId': 'BAD', 'impressions': -1}), ('creatives', {'creativeId': ''})]:
    code, _ = request(API + '/api/' + route, payload)
    assert code == 400, (route, code)
print('OK: некорректные запросы возвращают HTTP 400')
