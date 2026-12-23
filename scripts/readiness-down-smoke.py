#!/usr/bin/env python3
"""Run after stopping PostgreSQL in a disposable stage-one stack."""
import json
import os
import time
import urllib.error
import urllib.request

origin = os.environ.get('BASE_URL', 'http://localhost:8080').rstrip('/')
def request(path):
    started = time.perf_counter()
    try:
        with urllib.request.urlopen(origin + path, timeout=2) as response:
            status, body = response.status, response.read().decode()
    except urllib.error.HTTPError as error:
        status, body = error.code, error.read().decode()
    return status, body, round((time.perf_counter() - started) * 1000, 1)

samples = []
for _ in range(5):
    status, body, ready_ms = request('/health/ready')
    assert status == 503 and body == 'Unhealthy', (status, body)
    assert ready_ms < 2000, ready_ms
    api, body, api_ms = request('/api/status')
    assert api == 200 and json.loads(body)['status'] == 'ok'
    live, body, live_ms = request('/health/live')
    assert live == 200 and body == 'Healthy'
    samples.append({'ready503Ms': ready_ms, 'api200Ms': api_ms, 'live200Ms': live_ms})
print(json.dumps({'samples': samples}, indent=2))
