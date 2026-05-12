"""CLI entry point for seeding the candidate roster from teacher images.

Reads one or more roster images, calls Gemini once per image, merges the
results with case-insensitive deduplication, and either:

* prints the merged roster as JSON to stdout (default), or
* writes a deterministic ``supabase/seed.sql`` script to the path given by
  ``--output-sql``.

The emitted SQL is idempotent at the org/template/election layer (fixed
UUIDs + ``on conflict do nothing``) and applies cleanly after
``supabase/migrations/001_init.sql`` via ``psql -f``.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
import unicodedata
from pathlib import Path
from typing import Sequence

from gemini_client import GeminiOCRClient
from models import CandidateExtraction


# ---------------------------------------------------------------------------
# Normalisation
# ---------------------------------------------------------------------------

_WHITESPACE_RE = re.compile(r"\s+")


def normalize_name(s: str) -> str:
    """Return a canonical dedup key for ``s``.

    Pipeline:

    1. NFKC unicode normalisation — collapses compatibility variants such
       as full-width latin (e.g. ``"Ａhmad"`` → ``"Ahmad"``).
    2. Strip leading / trailing whitespace.
    3. Collapse internal runs of whitespace to single spaces.
    4. Upper-case.

    Diacritics are intentionally preserved (no NFD strip): two visually
    distinct names with different accents should remain distinct dedup
    keys.
    """
    normalised = unicodedata.normalize("NFKC", s).strip()
    collapsed = _WHITESPACE_RE.sub(" ", normalised)
    return collapsed.upper()


# ---------------------------------------------------------------------------
# Extraction + merge
# ---------------------------------------------------------------------------


def extract_teachers_from_image(
    path: str | Path, client: GeminiOCRClient
) -> list[CandidateExtraction]:
    """Read an image file and extract candidates via the supplied OCR client."""
    image_bytes = Path(path).read_bytes()
    return client.extract_roster(image_bytes)


def merge_and_dedup(
    rosters: Sequence[Sequence[CandidateExtraction]],
) -> list[CandidateExtraction]:
    """Merge multiple rosters into one, dropping duplicates by normalised name.

    First-seen order is preserved: when the same normalised name appears in
    more than one roster, only the first occurrence is kept.
    """
    seen: set[str] = set()
    merged: list[CandidateExtraction] = []
    for roster in rosters:
        for candidate in roster:
            key = normalize_name(candidate.full_name)
            if key in seen:
                continue
            seen.add(key)
            merged.append(candidate)
    return merged


# ---------------------------------------------------------------------------
# SQL rendering
# ---------------------------------------------------------------------------

# Fixed UUIDs locked by architect — re-running the seed is idempotent at the
# org/template/election layer because primary keys collide deterministically.
SEED_ORG_ID = "00000000-0000-0000-0000-000000000001"
SEED_TEMPLATE_ID = "00000000-0000-0000-0000-000000000002"
SEED_ELECTION_ID = "00000000-0000-0000-0000-000000000003"


def _sql_quote(value: str) -> str:
    """Return ``value`` as a SQL single-quoted literal with apostrophes doubled.

    Postgres' standard escape for an apostrophe inside a single-quoted literal
    is to double it: ``'O''Brien'``.  This sidesteps escape-string syntax and
    works under ``standard_conforming_strings = on`` (the default).
    """
    return "'" + value.replace("'", "''") + "'"


def _sql_text_array(items: Sequence[str]) -> str:
    """Render ``items`` as a Postgres ``text[]`` literal cast.

    Empty list → ``'{}'::text[]``.
    ``["M"]`` → ``'{M}'::text[]``.
    ``["Sedan", "Economy"]`` → ``'{Sedan,Economy}'::text[]``.

    Two escape layers stack:

    1. **Array-literal layer** (Postgres ``array_in``): elements containing
       commas, whitespace, braces, double quotes, or backslashes are wrapped
       in double quotes; backslash and double-quote are backslash-escaped.
       Assumes ``standard_conforming_strings = on`` — Postgres default
       since 9.1, and Supabase's default.  Under that setting, backslashes
       inside a single-quoted SQL string are literal (not C-escape sequences),
       so the array-literal layer's single backslashes survive intact.
    2. **SQL-string-literal layer** (outer single quotes): apostrophes
       inside the assembled body are doubled (``'`` → ``''``), matching the
       same rule applied by :func:`_sql_quote` to plain text values.  Without
       this, a tag like ``O'Brien`` would close the outer ``'`` early and
       break ``psql`` parsing.
    """
    escaped: list[str] = []
    for tag in items:
        needs_quoting = (
            tag == ""
            or any(ch in tag for ch in (',', '"', '\\', '{', '}'))
            or any(ch.isspace() for ch in tag)
        )
        if needs_quoting:
            inner = tag.replace("\\", "\\\\").replace('"', '\\"')
            escaped.append(f'"{inner}"')
        else:
            escaped.append(tag)
    body = ",".join(escaped)
    # SQL-literal layer: double every apostrophe in the assembled array body.
    body_sql_safe = body.replace("'", "''")
    return f"'{{{body_sql_safe}}}'::text[]"


def render_seed_sql(candidates: Sequence[CandidateExtraction]) -> str:
    """Render a self-contained, idempotent seed.sql script.

    The script:

    * opens a transaction,
    * upserts the seed organisation, ballot template, and election with
      fixed UUIDs (``on conflict (id) do nothing``),
    * inserts every candidate as a row of the seed election (no
      ``on conflict`` — candidates have no natural unique key),
    * commits.

    Output is deterministic given the same input order, suitable for diffing
    against the previous seed.sql in code review.
    """
    lines: list[str] = []
    lines.append("-- UNDI seed.sql — generated by services/ocr/scripts/seed_teachers.py")
    lines.append("-- Idempotent at the org/template/election layer (fixed UUIDs);")
    lines.append("-- candidate inserts append on every run.")
    lines.append("-- Apply with: psql -f <this-file>")
    lines.append("")
    lines.append("begin;")
    lines.append("")
    lines.append(
        "insert into organisations (id, name) values "
        f"('{SEED_ORG_ID}', 'UNDI Seed Org') "
        "on conflict (id) do nothing;"
    )
    lines.append(
        "insert into ballot_templates (id, org_id, name) values "
        f"('{SEED_TEMPLATE_ID}', '{SEED_ORG_ID}', 'UNDI Seed Template') "
        "on conflict (id) do nothing;"
    )
    lines.append(
        "insert into elections (id, org_id, template_id, name) values "
        f"('{SEED_ELECTION_ID}', '{SEED_ORG_ID}', '{SEED_TEMPLATE_ID}', "
        "'UNDI Seed Election') "
        "on conflict (id) do nothing;"
    )
    lines.append("")

    if candidates:
        lines.append("insert into candidates (election_id, full_name, groups) values")
        row_strs = [
            f"  ('{SEED_ELECTION_ID}', {_sql_quote(c.full_name)}, "
            f"{_sql_text_array(c.groups)})"
            for c in candidates
        ]
        lines.append(",\n".join(row_strs) + ";")
        lines.append("")

    lines.append("commit;")
    lines.append("")
    return "\n".join(lines)


# ---------------------------------------------------------------------------
# CLI
# ---------------------------------------------------------------------------


def _build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="seed_teachers",
        description="Extract candidate roster from one or more teacher images via Gemini.",
    )
    parser.add_argument(
        "images",
        nargs="+",
        help="Paths to roster images (JPEG/PNG).",
    )
    parser.add_argument(
        "--output-sql",
        metavar="PATH",
        help=(
            "Write a self-contained seed.sql to PATH instead of printing JSON "
            "to stdout."
        ),
    )
    return parser


def main(argv: list[str] | None = None) -> int:
    """CLI entry point.

    Returns 0 on success, 1 on any failure (missing API key, SDK error,
    unreadable image, parse failure, write failure).  Errors are written to
    stderr.
    """
    parser = _build_parser()
    args = parser.parse_args(argv)

    try:
        api_key = os.environ["GEMINI_API_KEY"]
    except KeyError:
        print("error: GEMINI_API_KEY environment variable is not set", file=sys.stderr)
        return 1

    try:
        # Imported lazily so unit tests don't pay the SDK import cost.
        from google.genai import Client  # type: ignore[import-not-found]

        real_client = Client(api_key=api_key)
        ocr_client = GeminiOCRClient(real_client)

        rosters: list[list[CandidateExtraction]] = []
        for image_path in args.images:
            rosters.append(extract_teachers_from_image(image_path, ocr_client))

        merged = merge_and_dedup(rosters)

        if args.output_sql:
            # Atomic write: stage to a sibling ``.tmp`` file then rename.  A
            # crash mid-write leaves the previous seed.sql intact rather than
            # a half-written one that would fail mid-transaction in psql.
            target = Path(args.output_sql)
            tmp = target.with_name(target.name + ".tmp")
            tmp.write_text(render_seed_sql(merged), encoding="utf-8")
            os.replace(tmp, target)
            # Status line goes to stderr because stdout is reserved for JSON
            # in the no-``--output-sql`` path; keeping stderr the only
            # diagnostic channel means callers can pipe stdout unconditionally.
            print(
                f"wrote {len(merged)} candidates to {args.output_sql}",
                file=sys.stderr,
            )
        else:
            json.dump(
                [c.model_dump() for c in merged],
                sys.stdout,
                ensure_ascii=False,
                indent=2,
            )
            sys.stdout.write("\n")
        return 0
    except Exception as exc:  # noqa: BLE001 — CLI boundary: report + exit non-zero
        print(f"error: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
