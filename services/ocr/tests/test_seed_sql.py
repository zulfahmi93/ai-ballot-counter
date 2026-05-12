"""Tests for render_seed_sql() in services/ocr/scripts/seed_teachers.py."""

from models import CandidateExtraction
from scripts.seed_teachers import (
    SEED_ELECTION_ID,
    SEED_ORG_ID,
    SEED_TEMPLATE_ID,
    render_seed_sql,
)


def _non_blank_lines(sql: str) -> list[str]:
    return [line for line in sql.splitlines() if line.strip()]


# ---------------------------------------------------------------------------
# Transaction wrapping
# ---------------------------------------------------------------------------


def test_render_seed_sql_starts_with_begin() -> None:
    sql = render_seed_sql([CandidateExtraction(full_name="Alice", groups=[])])
    non_blank = _non_blank_lines(sql)
    # Skip leading comment lines — the first non-comment line must be `begin;`.
    first_statement = next(line for line in non_blank if not line.startswith("--"))
    assert first_statement.strip() == "begin;"


def test_render_seed_sql_ends_with_commit() -> None:
    sql = render_seed_sql([CandidateExtraction(full_name="Alice", groups=[])])
    non_blank = _non_blank_lines(sql)
    assert non_blank[-1].strip() == "commit;"


# ---------------------------------------------------------------------------
# Fixed-UUID inserts
# ---------------------------------------------------------------------------


def test_render_seed_sql_contains_organisations_insert() -> None:
    sql = render_seed_sql([])
    assert "insert into organisations" in sql
    assert SEED_ORG_ID in sql


def test_render_seed_sql_contains_ballot_templates_insert() -> None:
    sql = render_seed_sql([])
    assert "insert into ballot_templates" in sql
    assert SEED_TEMPLATE_ID in sql


def test_render_seed_sql_contains_election_insert() -> None:
    sql = render_seed_sql([])
    assert "insert into elections" in sql
    assert SEED_ELECTION_ID in sql


def test_render_seed_sql_idempotent_on_conflict_clauses() -> None:
    """Org/template/election inserts must include `on conflict (id) do nothing`."""
    sql = render_seed_sql([])
    # All three idempotent statements share the same clause; count must be ≥3.
    assert sql.count("on conflict (id) do nothing") >= 3


# ---------------------------------------------------------------------------
# Candidates
# ---------------------------------------------------------------------------


def test_render_seed_sql_emits_candidates() -> None:
    candidates = [
        CandidateExtraction(full_name="Alice Smith", groups=["F"]),
        CandidateExtraction(full_name="Bob Jones", groups=["M"]),
        CandidateExtraction(full_name="Carol Lee", groups=[]),
    ]
    sql = render_seed_sql(candidates)

    # All three names present
    for c in candidates:
        assert c.full_name in sql

    # Candidates reference the fixed election UUID
    assert "insert into candidates" in sql
    # The election UUID appears in each candidate row plus the elections insert
    assert sql.count(SEED_ELECTION_ID) >= 1 + len(candidates)


def test_render_seed_sql_handles_empty_groups() -> None:
    sql = render_seed_sql([CandidateExtraction(full_name="Solo", groups=[])])
    assert "'{}'::text[]" in sql


def test_render_seed_sql_handles_single_tag_groups() -> None:
    sql = render_seed_sql([CandidateExtraction(full_name="Alice", groups=["M"])])
    assert "'{M}'::text[]" in sql


def test_render_seed_sql_handles_multi_tag_groups() -> None:
    sql = render_seed_sql(
        [CandidateExtraction(full_name="Proton Saga", groups=["Sedan", "Economy"])]
    )
    assert "'{Sedan,Economy}'::text[]" in sql


# ---------------------------------------------------------------------------
# Escaping
# ---------------------------------------------------------------------------


def test_render_seed_sql_escapes_apostrophes() -> None:
    sql = render_seed_sql(
        [CandidateExtraction(full_name="O'Brien", groups=[])]
    )
    assert "'O''Brien'" in sql
    # And NOT the raw form (which would be a SQL syntax error)
    assert "'O'Brien'" not in sql.replace("'O''Brien'", "")


def test_render_seed_sql_escapes_apostrophes_in_group_tags() -> None:
    """Apostrophes inside a group tag must be doubled at the SQL-literal layer.

    Without the doubling, ``'{O'Brien}'::text[]`` would close the outer
    single-quoted string early and break psql parsing.  The array-literal
    layer (which handles commas, braces, etc.) does not address apostrophes;
    that's the SQL-string-literal layer's job.
    """
    sql = render_seed_sql(
        [CandidateExtraction(full_name="X", groups=["O'Brien"])]
    )
    # Apostrophe-doubled form must be present
    assert "'{O''Brien}'::text[]" in sql
    # And the broken raw form must NOT appear anywhere
    assert "'{O'Brien}'::text[]" not in sql


def test_render_seed_sql_handles_empty_candidates_list() -> None:
    """Empty input must still produce a valid, applyable script."""
    sql = render_seed_sql([])
    non_blank = _non_blank_lines(sql)
    first = next(line for line in non_blank if not line.startswith("--"))
    assert first.strip() == "begin;"
    assert non_blank[-1].strip() == "commit;"
    # No candidate insert when list is empty
    assert "insert into candidates" not in sql


def test_render_seed_sql_is_deterministic() -> None:
    """Same input → identical output (byte-for-byte)."""
    candidates = [
        CandidateExtraction(full_name="Alice", groups=["F"]),
        CandidateExtraction(full_name="Bob", groups=["M"]),
    ]
    assert render_seed_sql(candidates) == render_seed_sql(candidates)
