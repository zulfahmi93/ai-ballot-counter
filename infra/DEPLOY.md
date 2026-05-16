# UNDI Production Deployment Runbook

Interactive operator runbook for deploying UNDI to Hetzner CPX21 SG. Read start-to-finish before execution.

## 1. Pre-flight checks

Verify prerequisites before touching the server.

```bash
# DNS A record resolves (TTL 300 for fast cutover) — fail loudly if empty
A_RECORD=$(dig +short A undi.example.com)
if [ -z "$A_RECORD" ]; then
  echo "ERROR: DNS A record for undi.example.com did not resolve"; exit 1
fi
echo "A: $A_RECORD"  # Expected: Hetzner public IPv4

# DNS AAAA record resolves (IPv6) — warn only, IPv6 is best-effort
AAAA_RECORD=$(dig +short AAAA undi.example.com)
if [ -z "$AAAA_RECORD" ]; then
  echo "WARN: DNS AAAA record empty (IPv6 disabled — proceed only if intentional)"
else
  echo "AAAA: $AAAA_RECORD"
fi

# Hetzner CPX21 SG instance provisioned and accessible
ssh -i ~/.ssh/hetzner root@1.2.3.4
# Should succeed. Exit and continue.
```

## 2. Server bootstrap (as root via SSH)

One-time setup. Install Docker, configure firewall, create `undi` user.

```bash
# SSH as root
ssh -i ~/.ssh/hetzner root@1.2.3.4

# Update system packages
apt-get update && apt-get upgrade -y

# Install Docker + Docker Compose plugin (Ubuntu 24.04 LTS)
apt-get install -y \
  docker.io \
  docker-compose-plugin \
  git \
  curl

# Enable Docker daemon at boot
systemctl enable docker
systemctl start docker

# Configure UFW firewall (allow SSH, HTTP, HTTPS; deny all else)
ufw default deny incoming
ufw default allow outgoing
ufw allow 22/tcp
ufw allow 80/tcp
ufw allow 443/tcp
ufw allow 443/udp
ufw enable

# Create non-root undi user (workdir: /home/undi)
useradd --create-home --shell /bin/bash undi
usermod -aG docker undi

# Set up SSH key for undi user (copy your public key)
mkdir -p /home/undi/.ssh
echo "ssh-ed25519 AAAA... your-public-key-here" >> /home/undi/.ssh/authorized_keys
chmod 600 /home/undi/.ssh/authorized_keys
chown -R undi:undi /home/undi/.ssh

# Exit root session
exit
```

## 3. Code + secrets (as undi user via SSH)

Clone repo and inject production secrets.

```bash
# SSH as undi
ssh -i ~/.ssh/hetzner undi@1.2.3.4

# Clone repo into /home/undi/ballot-counter
git clone https://github.com/zulfahmi/ballot-counter.git ~/ballot-counter
cd ~/ballot-counter

# OPERATOR MANUAL STEP: scp .env.prod from your laptop to server.
# Run from the project root on YOUR LAPTOP (not on the server):
scp -i ~/.ssh/hetzner ./infra/.env.prod undi@1.2.3.4:/home/undi/ballot-counter/.env.prod

# Back on server, verify and lock .env.prod
chmod 600 /home/undi/ballot-counter/.env.prod
ls -la /home/undi/ballot-counter/.env.prod
# Should show: -rw------- 1 undi undi ...

# Verify all required keys are present
grep "^DOMAIN=" .env.prod
grep "^NEXT_PUBLIC_SUPABASE_URL=" .env.prod
grep "^GEMINI_API_KEY=" .env.prod
grep "^METRICS_BASIC_AUTH_HASH=" .env.prod
# All should have non-placeholder values
```

## 3a. Generate metrics basic_auth hash

`METRICS_BASIC_AUTH_HASH` in `.env.prod` must contain a Caddy-compatible bcrypt hash. Generate it once and store it in your password manager.

```bash
# Requires caddy binary or the caddy:2 Docker image (no host install needed)
docker run --rm caddy:2-alpine caddy hash-password --plaintext 'your-strong-password'
# Output: $2a$14$...   (bcrypt hash)

# Paste that output into .env.prod:
# METRICS_BASIC_AUTH_HASH=$2a$14$...
```

The Caddyfile reads the hash via `{$METRICS_BASIC_AUTH_HASH}` (Caddyfile env substitution, resolved at config load). The username is `metrics`. Basic auth protects `GET /import/metrics` (import service Prometheus endpoint). The API does not expose `/metrics`; the OCR service is container-internal and not routed through Caddy.

## 4. Database migrations (pre-deploy, from operator laptop)

Run **before** Docker Compose up to avoid Supabase schema errors.

```bash
# On your operator laptop, in project root
supabase link --project-ref <your-supabase-project-ref>
# Authenticate and accept the link prompt

supabase db push --dry-run
# Review the schema changes. Should match supabase/migrations/*.sql

supabase db push
# Actually apply migrations to production. Takes ~30s.

# Verify migration applied
psql "postgresql://postgres:$SUPABASE_DB_PASSWORD@db.supabase.co/postgres" \
  -c "\dt" | head -20
# Should list tables: elections, candidates, ballots, votes, etc.
```

## 5. Build + deploy (as undi user)

Build images on Hetzner (requires 8GB temp disk; CPX21 has ~25GB free).

```bash
# From /home/undi/ballot-counter
cd ~/ballot-counter/infra

# Validate compose syntax before build
docker compose -f docker-compose.yml config > /dev/null
# Should succeed silently

# Build all images (takes 3–5 min; pulls base images + installs deps)
docker compose -f docker-compose.yml build

# Bring up all services (detached)
docker compose -f docker-compose.yml up -d

# Wait 10s for container startup + healthchecks
sleep 10

# Check all containers healthy
docker compose -f docker-compose.yml ps
# Expected output:
# STATUS                   (all must show "healthy")
# undi-caddy      : Up ... (healthy)
# undi-web        : Up ... (healthy)
# undi-api        : Up ... (healthy)
# undi-ocr        : Up ... (healthy)
# undi-import     : Up ... (healthy)

# If any container is not healthy, check logs
docker compose -f docker-compose.yml logs caddy | tail -20
```

## 6. Caddy TLS (auto-provisioned on first :443 request)

ACME challenge happens automatically when Caddy receives the first HTTPS request to $DOMAIN.

```bash
# Monitor Caddy logs for TLS provisioning (appears after first request)
docker compose -f docker-compose.yml logs -f caddy

# Expected log entries (within 10s of first :443 request):
# caddy  | {"level":"info","ts":...,"msg":"certificate obtained successfully"...}

# Once you see "certificate obtained successfully", the TLS is live.
# Press Ctrl+C to stop following logs.
```

## 7. Smoke tests (post-deploy)

Manual HTTP checks. Run from operator laptop or directly on server.

```bash
# Health check: .NET API
curl -i https://undi.example.com/api/health
# Expected: 200 OK with {"status":"ok"} or similar

# Health check: Next.js web
curl -i https://undi.example.com/
# Expected: 200 OK with HTML response (no follow redirects needed)

# HSTS header present (Strict-Transport-Security)
curl -i https://undi.example.com/ | grep -i strict-transport-security
# Expected: Strict-Transport-Security: max-age=31536000

# Manual browser test
# Visit https://undi.example.com in a web browser
# Should load the ballot-counter app without console errors
# Try logging in with Supabase (if auth is enabled)
```

## 8. Rollback (if deployment fails)

Revert infra config to the previous cycle's commit SHA and redeploy. Cycle SHAs are tracked in `apps/docs/progress.md` (e.g. cycle 5-prep shipped as `ceb51e9`).

```bash
# On server, as undi
cd ~/ballot-counter

# Check current commit
git log --oneline -1

# Look up the previous cycle's commit SHA from apps/docs/progress.md
# (no git tags are created per cycle — SHAs are the source of truth)
PREV_SHA=ceb51e9  # example: cycle 5-prep

# Restore infra config from that commit
git checkout "$PREV_SHA" -- infra/docker-compose.yml infra/Caddyfile

# Rebuild and restart
cd infra
docker compose -f docker-compose.yml down
docker compose -f docker-compose.yml build
docker compose -f docker-compose.yml up -d

# Verify health
sleep 10
docker compose -f docker-compose.yml ps
```

DB rollback is out of scope — migrations are forward-only via `supabase db push`.

## 9. Local validation (pre-deploy, on operator laptop)

Run before scp'ing `.env.prod` to verify config sanity. `compose config` requires `.env.prod` (or a stub) to exist because the prod compose mandates `env_file: ../.env.prod` (no `required: false`) — this is intentional, so the production server fails loudly if the file is missing.

```bash
# From project root
cd /path/to/ballot-counter

# Verify .env.prod exists and has no placeholders
if [ -f .env.prod ]; then
  if grep -q "replace-me" .env.prod; then
    echo "ERROR: .env.prod contains 'replace-me' placeholders — fill them in"
    exit 1
  fi
  echo ".env.prod looks good (no placeholders)"
else
  echo "ERROR: .env.prod not found — run: cp infra/.env.example .env.prod"
  exit 1
fi

# Validate docker-compose.yml syntax (loads .env.prod for interpolation)
docker compose -f infra/docker-compose.yml --env-file .env.prod config > /dev/null
echo "Compose config valid"

# Validate Caddyfile syntax (via Docker if no host caddy binary)
docker run --rm -e DOMAIN=test.local \
  -v "$(pwd)/infra/Caddyfile:/etc/caddy/Caddyfile:ro" \
  caddy:2-alpine caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile
echo "Caddyfile syntax valid"
```

## 10. Troubleshooting

### Caddy fails to obtain TLS certificate

```bash
# Check Caddy logs
docker compose logs caddy | grep -i acme

# Common causes:
# - DNS not propagated yet (wait 5–10 min, try again)
# - Port 80 blocked by firewall (check ufw: ufw status)
# - DOMAIN env var not set in compose file (check: docker compose config | grep DOMAIN)

# Restart Caddy to retry
docker compose restart caddy
```

### API container crashes after 10s

```bash
# Check logs
docker compose logs api | tail -50

# Common causes:
# - .env.prod missing DATABASE connection string
# - Supabase migrations not applied (run step 4 again)
# - ASPNETCORE_ENVIRONMENT not set to "Production"

# Redeploy with fixed .env.prod
docker compose down
docker compose up -d
```

### Web container shows 404 for "/" after deploy

```bash
# Check web logs
docker compose logs web | tail -50

# Common causes:
# - NEXT_PUBLIC_SUPABASE_URL or NEXT_PUBLIC_SUPABASE_ANON_KEY not set in .env.prod
# - next build failed during image creation (would see error in build logs)

# Re-run build with verbose output
docker compose build --no-cache web
```

## 11. Manual confirmation required

**The above steps #2–#7 require interactive operator action and are NOT automated by Claude.** Before beginning:

1. You have SSH access to Hetzner CPX21 SG instance.
2. You have a backup of the production database (Supabase auto-backups, but confirm).
3. You have a rollback plan (previous cycle commit tag is ready).
4. DNS A/AAAA records are pointing to the Hetzner public IP and have TTL 300.
5. You have filled in all secrets in `.env.prod` with real values.

**Do not deploy if any of the above are false.** Ask for help in your team Slack if anything is unclear.
