"""Tests for normalize_name() in services/ocr/scripts/seed_teachers.py."""

import pytest

from scripts.seed_teachers import normalize_name


@pytest.mark.parametrize(
    "inp, expected",
    [
        # Leading/trailing whitespace stripped and uppercased
        ("  Ahmad  ", "AHMAD"),
        # Internal whitespace collapsed
        ("Ahmad  bin   Ali", "AHMAD BIN ALI"),
        # Case normalised to upper — same key as lowercase variant
        ("ahmad", "AHMAD"),
        # Already upper-case passes through unchanged
        ("AHMAD", "AHMAD"),
        # Empty string returns empty string
        ("", ""),
        # Single space returns empty string after strip + collapse
        (" ", ""),
        # NFKC compatibility: full-width latin A (U+FF21) → ASCII A
        ("Ａhmad", "AHMAD"),
        # Mixed internal spaces and tabs collapse to single space
        ("Mohd\t\tHafiz", "MOHD HAFIZ"),
        # Diacritics preserved (no diacritic strip per spec decision 8)
        ("Nurul Húda", "NURUL HÚDA"),
    ],
)
def test_normalize_name(inp: str, expected: str) -> None:
    assert normalize_name(inp) == expected


def test_normalize_name_same_key_for_case_variants() -> None:
    """Case variants of the same name must produce the same dedup key."""
    assert normalize_name("ahmad") == normalize_name("AHMAD") == normalize_name("Ahmad")


def test_normalize_name_nfkc_full_width_latin_collapses() -> None:
    """Full-width latin characters (U+FF21–U+FF3A) normalise to ASCII via NFKC."""
    # Full-width "AHMAD" → standard ASCII "AHMAD"
    full_width = "ＡＨＭＡＤ"
    assert normalize_name(full_width) == "AHMAD"
