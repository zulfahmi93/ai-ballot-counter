#!/usr/bin/env bash
# UNDI local dev — runs api / ocr / import / web natively on host.
# Why native, not docker compose? infra/docker-compose.yml is the prod variant
# (cycle 5) — uses .env.prod, builds prod images, sits behind Caddy on :80/:443.
# Native dev is faster to iterate and matches how each service is tested in CI.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$REPO_ROOT"

# --- env bootstrap ---------------------------------------------------------
if [[ ! -f .env ]]; then
  if [[ -f .env.example ]]; then
    cp .env.example .env
    echo ".env missing — created from .env.example. Fill in the blanks, then re-run."
    exit 1
  else
    echo ".env and .env.example both missing. Cannot continue." >&2
    exit 1
  fi
fi

set -a
# shellcheck disable=SC1091
source .env
set +a

: "${GEMINI_API_KEY:?GEMINI_API_KEY missing in .env}"
: "${SUPABASE_URL:?SUPABASE_URL missing in .env}"
: "${SUPABASE_PUBLISHABLE_KEY:?SUPABASE_PUBLISHABLE_KEY missing in .env}"
: "${SUPABASE_CONNECTION_STRING:?SUPABASE_CONNECTION_STRING missing in .env}"

# Defaults that web/api expect.
export NEXT_PUBLIC_SUPABASE_URL="${NEXT_PUBLIC_SUPABASE_URL:-$SUPABASE_URL}"
export NEXT_PUBLIC_SUPABASE_ANON_KEY="${NEXT_PUBLIC_SUPABASE_ANON_KEY:-$SUPABASE_PUBLISHABLE_KEY}"
export NEXT_PUBLIC_API_URL="${NEXT_PUBLIC_API_URL:-http://localhost:5050}"
export NEXT_PUBLIC_IMPORT_URL="${NEXT_PUBLIC_IMPORT_URL:-http://localhost:8001}"

# API wiring.
export DATABASE_URL="${DATABASE_URL:-$SUPABASE_CONNECTION_STRING}"
export ASPNETCORE_URLS="http://0.0.0.0:5050"      # 5050 — macOS AirPlay squats 5000
export ASPNETCORE_ENVIRONMENT="${ASPNETCORE_ENVIRONMENT:-Development}"
export Ocr__BaseUrl="http://localhost:8000"
export Ocr__Timeout="00:00:30"

# --- prerequisite checks ---------------------------------------------------
need() { command -v "$1" >/dev/null 2>&1 || { echo "missing tool: $1" >&2; exit 1; }; }
need dotnet
need npm
need python3
need uvicorn || true  # may be installed in venv; resolved below

# OCR + import use their own pip envs. We don't auto-create venvs here —
# user is expected to `pip install -r requirements.txt` once per service.
for svc in ocr import; do
  if ! python3 -c "import fastapi" 2>/dev/null; then
    echo "fastapi not on python3. Install per-service: cd services/$svc && pip install -r requirements.txt" >&2
  fi
done

# --- run ------------------------------------------------------------------
LOG_DIR="$REPO_ROOT/.dev-logs"
mkdir -p "$LOG_DIR"
PIDS=()

cleanup() {
  echo ""
  echo "stopping…"
  for pid in "${PIDS[@]}"; do
    kill "$pid" 2>/dev/null || true
  done
  wait 2>/dev/null || true
}
trap cleanup EXIT INT TERM

start() {
  local name="$1"; shift
  local logfile="$LOG_DIR/$name.log"
  echo "→ $name (log: $logfile)"
  ( "$@" ) > "$logfile" 2>&1 &
  PIDS+=($!)
}

# api — .NET 10 minimal API on :5050
start api bash -c "cd apps/api/UNDI.Api && dotnet run --no-launch-profile"

# ocr — Python FastAPI on :8000
start ocr bash -c "cd services/ocr && python3 -m uvicorn main:app --host 0.0.0.0 --port 8000 --reload"

# import — Python FastAPI on :8001
start import bash -c "cd services/import && python3 -m uvicorn main:app --host 0.0.0.0 --port 8001 --reload"

# web — Next.js 16 on :3000
start web bash -c "cd apps/web && npm run dev"

echo ""
echo "running:"
echo "  web    http://localhost:3000"
echo "  api    http://localhost:5050   (health: /health)"
echo "  ocr    http://localhost:8000   (health: /health)"
echo "  import http://localhost:8001   (health: /health)"
echo ""
echo "logs:    tail -F $LOG_DIR/*.log"
echo "stop:    Ctrl-C"
echo ""

wait
