#!/usr/bin/env bash
set -euo pipefail
origin="${BASE_URL:-http://localhost:8080}"
page=$(curl --fail --silent --show-error "$origin/")
[[ "$page" == *'<title>Inspecciones VIN · New World</title>'* ]]
status=$(curl --fail --silent --show-error "$origin/api/status")
python3 -c 'import json,sys; body=json.loads(sys.argv[1]); assert body["status"] == "ok" and body["name"] == "New World API"' "$status"
[[ "$(curl --fail --silent --show-error "$origin/health/live")" == Healthy ]]
[[ "$(curl --fail --silent --show-error "$origin/health/ready")" == Healthy ]]
printf 'HTTP smoke passed through %s\n' "$origin"
