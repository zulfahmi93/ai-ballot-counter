"""Honorific and whitespace normalization."""

import re

HONORIFIC_LIST_DEFAULT: tuple[str, ...] = (
    "cikgu", "cgu", "c.", "ustaz", "ust", "pn", "puan", "en", "encik",
    "miss", "sir", "mr", "mrs", "ms", "dr", "prof", "tuan", "dato", "datin",
)

# Compiled regex: case-insensitive match of common honorifics at the start of a string,
# anchored to word boundaries or followed by a period. Strips leading honorific + trailing whitespace.
_HONORIFIC_PATTERN = re.compile(
    r"^\s*(?:" + "|".join(re.escape(h) for h in HONORIFIC_LIST_DEFAULT) + r")"
    r"(?:\s+|$)",
    re.IGNORECASE,
)


def strip_honorifics(s: str) -> str:
    """
    Strip leading honorific titles and normalize to lowercase.

    Args:
        s: Input string, may contain leading honorific titles.

    Returns:
        String with leading honorific removed and converted to lowercase.
        Empty strings remain empty. Internal whitespace preserved.
    """
    trimmed = s.strip()
    if not trimmed:
        return ""
    result = _HONORIFIC_PATTERN.sub("", trimmed).strip()
    return result.lower()
