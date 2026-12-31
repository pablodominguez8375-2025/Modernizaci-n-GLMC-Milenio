#!/usr/bin/env bash
# Smoke del gateway de ensayo/QA. TLS interno solo se permite en loopback explícito.
set -euo pipefail
url="${1:?URL HTTPS de ensayo}"
[[ "$url" == https://* ]] || { echo "PWA requiere HTTPS"; exit 1; }
curl_args=(--silent --show-error --fail --max-time 20)
if [[ "${PWA_TEST_INSECURE_TLS:-false}" == true ]]; then
  [[ "$url" =~ ^https://(127\.0\.0\.1|localhost)(:[0-9]+)?$ ]] || exit 1
  curl_args+=(--insecure)
fi
dir="$(mktemp -d)"
trap 'rm -rf "$dir"' EXIT
curl "${curl_args[@]}" -D "$dir/manifest.headers" -o "$dir/manifest.json" "$url/manifest.webmanifest"
curl "${curl_args[@]}" -D "$dir/worker.headers" -o "$dir/worker.js" "$url/service-worker.js"
curl "${curl_args[@]}" -D "$dir/root.headers" -o /dev/null "$url/"
grep -qiE '^content-type: application/manifest\+json([;[:space:]]|$)' "$dir/manifest.headers"
grep -qiE '^content-type: (application|text)/javascript([;[:space:]]|$)' "$dir/worker.headers"
grep -qi '^cache-control:.*no-cache' "$dir/worker.headers"
grep -qi "^content-security-policy:.*worker-src 'self'" "$dir/root.headers"
python3 - "$dir/manifest.json" <<'PY'
import json,sys
m=json.load(open(sys.argv[1]))
assert m["scope"] == "/" and m["start_url"] == "/" and m["display"] == "standalone"
assert {i["sizes"] for i in m["icons"]} == {"192x192", "512x512"}
assert any(i["purpose"] == "maskable" and i["sizes"] == "512x512" for i in m["icons"])
PY
echo 'PWA_HTTPS_OK manifest MIME, worker MIME/no-cache, CSP y manifiesto'
