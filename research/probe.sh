#!/usr/bin/env bash
# Usage: probe.sh <publish dir>... ; run beside scripts/preview.sh. Each dir is a `dotnet publish` output. POSTs cross-site and same-site requests to each published build on 5003.
cd "$(dirname "$0")"
for v in "$@"; do
  (cd $v && exec env ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="http://localhost:5003;https://localhost:5443" BaseUri=http://localhost:5003 EntraId__Authority=http://localhost:8080/default EntraId__TenantId=11111111-1111-1111-1111-111111111111 EntraId__ClientId=headroom EntraId__ClientSecret=preview dotnet Headroom.dll > ../probe-$v.log 2>&1) &
  pid=$!
  for i in $(seq 40); do grep -q "Application started" probe-$v.log && break; sleep 1; done
  echo "== $v"
  for path in /connect/token /signin-oidc /api/settings/telemetry; do
    for site in none cross-site same-origin; do
      h=(); [ $site != none ] && h=(-H "Sec-Fetch-Site: $site" -H "Origin: https://$([ $site = cross-site ] && echo login.microsoftonline.com || echo localhost:5003)")
      code=$(curl -s -k -o "${TMPDIR:-/tmp}/probe-body.txt" -w "%{http_code}" -X POST "${h[@]}" -H "X-Forwarded-Proto: https" -H "Content-Type: application/x-www-form-urlencoded" --data "grant_type=client_credentials&state=x&code=y" https://localhost:5443$path)
      echo "$path $site -> $code $(head -c 90 "${TMPDIR:-/tmp}/probe-body.txt" | tr '\n' ' ')"
    done
  done
  kill $pid; wait $pid 2>/dev/null
done
