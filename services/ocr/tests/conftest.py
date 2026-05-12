"""Shared test fixtures for the OCR service test suite."""

import json
from types import SimpleNamespace

import pytest

# ---------------------------------------------------------------------------
# Canned JSON payloads — valid against RosterExtraction schema.
# Image A has 7 candidates; image B has 7 candidates; Ahmad Zulkifli appears
# in both so the dedup test can assert de-duplication.
# ---------------------------------------------------------------------------

_ROSTER_A = {
    "candidates": [
        {"full_name": "Ahmad Zulkifli", "groups": ["M"]},
        {"full_name": "Siti Aminah", "groups": ["F"]},
        {"full_name": "Mohd Hafiz", "groups": ["M"]},
        {"full_name": "Nurul Huda", "groups": ["F"]},
        {"full_name": "Razif Hamdan", "groups": ["M"]},
        {"full_name": "Farah Nadia", "groups": []},
        {"full_name": "Shamsul Bahari", "groups": ["M"]},
    ]
}

_ROSTER_B = {
    "candidates": [
        {"full_name": "Ahmad Zulkifli", "groups": ["M"]},   # duplicate
        {"full_name": "Zuraidah Md Nor", "groups": ["F"]},
        {"full_name": "Hafizuddin Kamal", "groups": ["M"]},
        {"full_name": "Noraini Yusoff", "groups": ["F"]},
        {"full_name": "Khairul Nizam", "groups": ["M"]},
        {"full_name": "Salmah Ismail", "groups": []},
        {"full_name": "Zainudin Ariffin", "groups": ["M"]},
    ]
}

_JSON_A = json.dumps(_ROSTER_A)
_JSON_B = json.dumps(_ROSTER_B)

# We route canned responses by call count (first call → A, second → B).
# The fixture wraps generate_content to track invocations.


class _FakeModels:
    """Fake `.models` namespace on the Gemini client.

    Routes responses by call number so a two-image test receives distinct
    payloads without inspecting actual image bytes.
    """

    def __init__(self) -> None:
        self._call_count = 0

    def generate_content(self, **kwargs: object) -> SimpleNamespace:
        self._call_count += 1
        payload = _JSON_A if self._call_count == 1 else _JSON_B
        return SimpleNamespace(text=payload)


class _FakeGeminiClient:
    """Drop-in DI substitute for ``google.genai.Client``.

    Exposes the same ``.models.generate_content(...)`` interface used by
    ``GeminiOCRClient``.  Resetting ``models`` between tests is intentional —
    each fixture call creates a fresh ``_FakeModels`` with its own counter.
    """

    def __init__(self) -> None:
        self.models = _FakeModels()


@pytest.fixture()
def fake_gemini_client_two_images() -> _FakeGeminiClient:
    """Return a fresh fake Gemini client for two-image extraction tests.

    First call to ``.models.generate_content(...)`` returns roster A;
    second call returns roster B.  Both payloads are valid against
    ``RosterExtraction`` with ≥6 candidates each and at least one shared
    name (Ahmad Zulkifli) for the dedup test.
    """
    return _FakeGeminiClient()
