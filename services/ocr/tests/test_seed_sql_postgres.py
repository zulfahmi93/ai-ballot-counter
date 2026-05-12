"""Postgres integration test for the rendered seed.sql.

Spins up ``postgres:16-alpine`` via testcontainers, applies
``supabase/migrations/001_init.sql`` (with the required ``auth.users`` stub),
then applies the seed script rendered by ``render_seed_sql`` and asserts the
candidates table reflects the input.

This satisfies the Cycle 1.3 gate: "seed.sql applies cleanly after the
migration".

Auto-skips when:

* ``testcontainers`` or ``psycopg`` is not installed (e.g. unit-test-only env),
* the Docker daemon is not reachable (e.g. inside a container without
  ``/var/run/docker.sock`` bind-mounted).
"""

from __future__ import annotations

import os
from pathlib import Path

import pytest

from models import CandidateExtraction
from scripts.seed_teachers import render_seed_sql


# ---------------------------------------------------------------------------
# Skip guards — run before module collection so the test is invisible when
# the docker daemon is unreachable.  This keeps CI green in environments that
# can't run docker-in-docker (e.g. the ocr container itself).
# ---------------------------------------------------------------------------

testcontainers_postgres = pytest.importorskip(
    "testcontainers.postgres",
    reason="testcontainers[postgres] not installed",
)
psycopg = pytest.importorskip("psycopg", reason="psycopg not installed")


def _docker_available() -> tuple[bool, str]:
    """Return (True, '') if the Docker daemon is reachable, else (False, reason)."""
    try:
        import docker  # type: ignore[import-not-found]
    except ImportError as exc:
        return False, f"docker SDK not installed: {exc}"
    try:
        client = docker.from_env()
        client.ping()
    except Exception as exc:  # noqa: BLE001 — broad catch is intentional: any failure → skip
        return False, f"docker daemon unreachable: {exc}"
    return True, ""


_DOCKER_OK, _DOCKER_REASON = _docker_available()

if not _DOCKER_OK:
    pytest.skip(_DOCKER_REASON, allow_module_level=True)


# Migration file lookup: try /supabase first (bind-mount target inside the ocr
# container per the gate command), then fall back to repo root for host runs.
def _resolve_migration_path() -> Path:
    candidates = [
        Path("/supabase/migrations/001_init.sql"),
        Path(__file__).resolve().parents[3] / "supabase" / "migrations" / "001_init.sql",
        Path.cwd() / "supabase" / "migrations" / "001_init.sql",
    ]
    for candidate in candidates:
        if candidate.exists():
            return candidate
    pytest.skip(
        "001_init.sql not found in /supabase or repo root — bind-mount supabase/ "
        "into the container or run from the repo root."
    )


# ---------------------------------------------------------------------------
# Test
# ---------------------------------------------------------------------------


# Auth stub borrowed from Cycle 1.1 test harness — profiles.id references
# auth.users which is managed by Supabase at runtime but absent in a bare
# Postgres image.  The migration assumes it exists.
_AUTH_USERS_STUB = (
    "create schema if not exists auth;\n"
    "create table if not exists auth.users (id uuid primary key);\n"
)


@pytest.mark.postgres
def test_seed_sql_applies_cleanly_after_migration() -> None:
    """End-to-end: migration + rendered seed → candidates table populated."""
    migration_sql = _resolve_migration_path().read_text(encoding="utf-8")

    roster = [
        CandidateExtraction(full_name="Ahmad Zulkifli", groups=["M"]),
        CandidateExtraction(full_name="Siti Aminah", groups=["F"]),
        CandidateExtraction(full_name="Mohd Hafiz", groups=["M"]),
        CandidateExtraction(full_name="Nurul Huda", groups=["F"]),
        CandidateExtraction(full_name="Razif Hamdan", groups=["M"]),
        CandidateExtraction(full_name="Farah Nadia", groups=[]),
        CandidateExtraction(full_name="Shamsul Bahari", groups=["M"]),
        CandidateExtraction(full_name="Zuraidah Md Nor", groups=["F"]),
        CandidateExtraction(full_name="Hafizuddin Kamal", groups=["M"]),
        CandidateExtraction(full_name="Noraini Yusoff", groups=["F"]),
        CandidateExtraction(full_name="Khairul Nizam", groups=["M"]),
        CandidateExtraction(full_name="Salmah Ismail", groups=[]),
        CandidateExtraction(full_name="Zainudin Ariffin", groups=["M"]),
        # Apostrophe in full_name — SQL-literal-layer escape via _sql_quote
        CandidateExtraction(full_name="O'Brien Tan", groups=["M"]),
        # Apostrophe in a group tag — SQL-literal-layer escape via
        # _sql_text_array (the [BLOCKER] fix this REFACTOR ships).  If the
        # tag-layer doubling regresses, this row will fail psql parsing and
        # the whole transaction will roll back.
        CandidateExtraction(full_name="Apostrophe Group Subject", groups=["O'Connor"]),
        # Backslash in a group tag — exercises array-literal escape
        # (`a\b` → `"a\\b"` in array literal) under the standard
        # standard_conforming_strings = on assumption.  Roundtrip must give
        # back the original `a\b`.
        CandidateExtraction(full_name="Backslash Group Subject", groups=[r"a\b"]),
    ]
    seed_sql = render_seed_sql(roster)

    PostgresContainer = testcontainers_postgres.PostgresContainer
    with PostgresContainer("postgres:16-alpine") as pg:
        dsn = pg.get_connection_url().replace(
            "postgresql+psycopg2://", "postgresql://"
        )
        with psycopg.connect(dsn, autocommit=True) as conn:
            with conn.cursor() as cur:
                cur.execute(_AUTH_USERS_STUB)
                cur.execute(migration_sql)
                cur.execute(seed_sql)

                cur.execute("select count(*) from candidates")
                count = cur.fetchone()[0]
                assert count == len(roster), (
                    f"Expected {len(roster)} candidates, found {count}"
                )

                cur.execute(
                    "select full_name from candidates where full_name = %s",
                    ("O'Brien Tan",),
                )
                assert cur.fetchone() is not None, (
                    "Apostrophe-escaped candidate name not found"
                )

                cur.execute(
                    "select groups from candidates where full_name = %s",
                    ("Farah Nadia",),
                )
                row = cur.fetchone()
                assert row is not None and row[0] == [], (
                    "Empty-groups candidate should have empty text[]"
                )

                # BLOCKER fix: apostrophe inside a group tag roundtrips.
                cur.execute(
                    "select groups from candidates where full_name = %s",
                    ("Apostrophe Group Subject",),
                )
                row = cur.fetchone()
                assert row is not None and row[0] == ["O'Connor"], (
                    f"Apostrophe-in-group should roundtrip as [\"O'Connor\"]; got {row[0] if row else None!r}"
                )

                # REFACTOR fix: backslash inside a group tag roundtrips.
                # If standard_conforming_strings drifts off, this will return
                # "ab" instead of "a\b" and fail loudly.
                cur.execute(
                    "select groups from candidates where full_name = %s",
                    ("Backslash Group Subject",),
                )
                row = cur.fetchone()
                assert row is not None and row[0] == [r"a\b"], (
                    f"Backslash-in-group should roundtrip as ['a\\\\b']; got {row[0] if row else None!r}"
                )


@pytest.mark.postgres
def test_seed_sql_is_idempotent_at_org_layer() -> None:
    """Applying the seed twice must not error (org/template/election upsert)."""
    migration_sql = _resolve_migration_path().read_text(encoding="utf-8")
    roster = [CandidateExtraction(full_name="Alice", groups=["F"])]
    seed_sql = render_seed_sql(roster)

    PostgresContainer = testcontainers_postgres.PostgresContainer
    with PostgresContainer("postgres:16-alpine") as pg:
        dsn = pg.get_connection_url().replace(
            "postgresql+psycopg2://", "postgresql://"
        )
        with psycopg.connect(dsn, autocommit=True) as conn:
            with conn.cursor() as cur:
                cur.execute(_AUTH_USERS_STUB)
                cur.execute(migration_sql)
                # Apply twice — second application must succeed thanks to
                # `on conflict (id) do nothing` on org/template/election.
                cur.execute(seed_sql)
                cur.execute(seed_sql)

                cur.execute("select count(*) from organisations")
                assert cur.fetchone()[0] == 1

                cur.execute("select count(*) from elections")
                assert cur.fetchone()[0] == 1

                # Candidates have no on-conflict clause → second run appends.
                cur.execute("select count(*) from candidates")
                assert cur.fetchone()[0] == 2 * len(roster)
