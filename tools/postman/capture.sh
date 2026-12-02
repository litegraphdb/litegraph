#!/usr/bin/env bash
# Runs the collection against a server with Newman and refreshes the saved example responses.
#
# Usage: tools/postman/capture.sh
#
# Environment:
#   BASE_URL           Server to run against (default http://localhost:8701). Use a scratch server: the run creates
#                      tenants, graphs, users, and backups.
#   BEARER_TOKEN       Administrator bearer token (default litegraphadmin).
#   CHAT_MODEL         Ollama model for the Chat folder (default: the collection's chatModel). Must support tools.
#   ALLOW_DESTRUCTIVE  true also runs the restart requests, which restart the server (default false).
#   OUT                Collection to write (default LiteGraph.postman_collection.json at the repository root).
#   NEWMAN             Newman command (default "npx --yes newman@6").
#
# Writes nothing when any request fails its tests. Requests that were skipped keep their existing examples.

set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
BASE_URL="${BASE_URL:-http://localhost:8701}"
BEARER_TOKEN="${BEARER_TOKEN:-litegraphadmin}"
ALLOW_DESTRUCTIVE="${ALLOW_DESTRUCTIVE:-false}"
OUT="${OUT:-$REPO/LiteGraph.postman_collection.json}"
NEWMAN="${NEWMAN:-npx --yes newman@6}"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

curl -sf -o /dev/null "$BASE_URL/" || { echo "No LiteGraph server at $BASE_URL" >&2; exit 1; }

python3 "$HERE/build.py" "$WORK/collection.json" > /dev/null

ARGS=(--env-var "baseUrl=$BASE_URL" --env-var "bearerToken=$BEARER_TOKEN" --env-var "allowDestructive=$ALLOW_DESTRUCTIVE")
if [ -n "${CHAT_MODEL:-}" ]; then ARGS+=(--env-var "chatModel=$CHAT_MODEL"); fi

echo "Running the collection against $BASE_URL ..."
$NEWMAN run "$WORK/collection.json" "${ARGS[@]}" --timeout-request 180000 \
  --reporters cli,json --reporter-json-export "$WORK/report.json" > "$WORK/cli.txt" 2>&1 || true

if ! python3 - "$WORK/collection.json" "$WORK/report.json" <<'EOF'
import json, sys
def names(items):
    for it in items:
        yield from names(it["item"]) if "item" in it else [it["name"]]
executions = json.load(open(sys.argv[2]))["run"]["executions"]
ran = {e["item"]["name"] for e in executions if (e.get("response") or {}).get("code")}
failed = [e["item"]["name"] for e in executions if any(a.get("error") for a in e.get("assertions") or [])]
skipped = [n for n in names(json.load(open(sys.argv[1]))["item"]) if n not in ran]
print("requests: %d, failed: %d, skipped: %d" % (len(executions), len(failed), len(skipped)))
for name in skipped:
    print("  skipped:", name)
for name in failed:
    print("  FAILED: ", name)
sys.exit(1 if failed else 0)
EOF
then
  trap - EXIT
  echo "Not writing $OUT. Newman output and report: $WORK" >&2
  exit 1
fi

LITEGRAPH_CAPTURE_BASE_URL="$BASE_URL" python3 "$HERE/examples.py" "$WORK/collection.json" "$WORK/report.json" "$WORK/examples.json"
python3 "$HERE/build.py" "$OUT" "$WORK/examples.json"
