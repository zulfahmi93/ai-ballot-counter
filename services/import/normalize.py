"""Name normalization for duplicate detection."""

from __future__ import annotations

import unicodedata


def normalize_name(s: str) -> str:
    """Return a canonical form of a name for equality comparison.

    Steps: NFKD decompose, drop combining marks, casefold, collapse whitespace.

    Args:
        s: Raw name string.

    Returns:
        Normalized string suitable for duplicate keying.
    """
    decomposed = unicodedata.normalize("NFKD", s)
    stripped = "".join(ch for ch in decomposed if not unicodedata.combining(ch))
    casefolded = stripped.casefold()
    return " ".join(casefolded.split())
