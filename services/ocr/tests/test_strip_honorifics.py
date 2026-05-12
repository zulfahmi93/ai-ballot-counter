"""Tests for strip_honorifics() in services/ocr/normalize.py."""

import pytest

from normalize import strip_honorifics


@pytest.mark.parametrize("inp,expected", [
    ("Cikgu Yahya", "yahya"),
    ("Pn Shu", "shu"),
    ("C. Asna", "asna"),
    ("Sir Dee", "dee"),
    ("Dr Ahmad", "ahmad"),
    ("Just A Name", "just a name"),
    ("", ""),
])
def test_strip_honorifics(inp, expected):
    assert strip_honorifics(inp) == expected
