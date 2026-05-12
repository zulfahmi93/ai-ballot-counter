"""Unit tests for GeminiOCRClient in services/ocr/gemini_client.py."""

import json
from types import SimpleNamespace

import pytest

from gemini_client import (
    GeminiOCRClient,
    OcrError,
    OcrNetworkError,
    OcrParseError,
    OcrQuotaError,
    ROSTER_EXTRACTION_PROMPT,
    _map_sdk_exception,
)
from models import CandidateExtraction
from normalize import HONORIFIC_LIST_DEFAULT
from prompts import SYSTEM_PROMPT


# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------

_VALID_ROSTER_JSON = json.dumps(
    {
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
)


def _make_fake_client(text: str) -> object:
    """Return a minimal fake Gemini client whose generate_content returns ``text``."""

    class _FakeModels:
        def generate_content(self, **kwargs: object) -> SimpleNamespace:
            return SimpleNamespace(text=text)

    class _FakeClient:
        models = _FakeModels()

    return _FakeClient()


def _make_raising_client(exc: Exception) -> object:
    """Return a fake client whose generate_content raises ``exc``."""

    class _FakeModels:
        def generate_content(self, **kwargs: object) -> SimpleNamespace:
            raise exc

    class _FakeClient:
        models = _FakeModels()

    return _FakeClient()


# ---------------------------------------------------------------------------
# extract_roster — happy path
# ---------------------------------------------------------------------------


class TestExtractRosterHappyPath:
    def test_returns_list_of_candidate_extraction(self) -> None:
        client = GeminiOCRClient(_make_fake_client(_VALID_ROSTER_JSON))
        result = client.extract_roster(b"fake-image-bytes")
        assert isinstance(result, list)
        assert len(result) >= 6

    def test_all_items_are_candidate_extraction_instances(self) -> None:
        client = GeminiOCRClient(_make_fake_client(_VALID_ROSTER_JSON))
        result = client.extract_roster(b"fake-image-bytes")
        assert all(isinstance(c, CandidateExtraction) for c in result)

    def test_all_full_names_non_empty(self) -> None:
        client = GeminiOCRClient(_make_fake_client(_VALID_ROSTER_JSON))
        result = client.extract_roster(b"fake-image-bytes")
        assert all(len(c.full_name) > 0 for c in result)

    def test_all_groups_are_list_of_str(self) -> None:
        client = GeminiOCRClient(_make_fake_client(_VALID_ROSTER_JSON))
        result = client.extract_roster(b"fake-image-bytes")
        for candidate in result:
            assert isinstance(candidate.groups, list)
            assert all(isinstance(g, str) for g in candidate.groups)

    def test_default_model_is_gemini_flash_lite(self) -> None:
        client = GeminiOCRClient(_make_fake_client(_VALID_ROSTER_JSON))
        assert client.model == "gemini-3.1-flash-lite"

    def test_custom_model_is_stored(self) -> None:
        client = GeminiOCRClient(_make_fake_client(_VALID_ROSTER_JSON), model="custom-model")
        assert client.model == "custom-model"


# ---------------------------------------------------------------------------
# extract_roster — error paths
# ---------------------------------------------------------------------------


class TestExtractRosterErrors:
    def test_bad_json_raises_ocr_parse_error(self) -> None:
        client = GeminiOCRClient(_make_fake_client("not valid json {{{"))
        with pytest.raises(OcrParseError):
            client.extract_roster(b"fake-image-bytes")

    def test_json_missing_candidates_key_raises_ocr_parse_error(self) -> None:
        client = GeminiOCRClient(_make_fake_client('{"wrong_key": []}'))
        with pytest.raises(OcrParseError):
            client.extract_roster(b"fake-image-bytes")

    def test_empty_text_response_raises_ocr_parse_error(self) -> None:
        client = GeminiOCRClient(_make_fake_client(""))
        with pytest.raises(OcrParseError):
            client.extract_roster(b"fake-image-bytes")

    def test_candidate_with_empty_full_name_raises_ocr_parse_error(self) -> None:
        bad_json = json.dumps({"candidates": [{"full_name": "", "groups": []}]})
        client = GeminiOCRClient(_make_fake_client(bad_json))
        with pytest.raises(OcrParseError):
            client.extract_roster(b"fake-image-bytes")


# ---------------------------------------------------------------------------
# Exception hierarchy
# ---------------------------------------------------------------------------


class TestExceptionHierarchy:
    def test_ocr_quota_error_is_subclass_of_ocr_error(self) -> None:
        assert issubclass(OcrQuotaError, OcrError)

    def test_ocr_network_error_is_subclass_of_ocr_error(self) -> None:
        assert issubclass(OcrNetworkError, OcrError)

    def test_ocr_parse_error_is_subclass_of_ocr_error(self) -> None:
        assert issubclass(OcrParseError, OcrError)

    def test_ocr_error_is_subclass_of_exception(self) -> None:
        assert issubclass(OcrError, Exception)

    def test_ocr_quota_error_can_be_raised_and_caught_as_ocr_error(self) -> None:
        with pytest.raises(OcrError):
            raise OcrQuotaError("quota exceeded")

    def test_ocr_network_error_can_be_raised_and_caught_as_ocr_error(self) -> None:
        with pytest.raises(OcrError):
            raise OcrNetworkError("network failure")

    def test_ocr_parse_error_can_be_raised_and_caught_as_ocr_error(self) -> None:
        with pytest.raises(OcrError):
            raise OcrParseError("parse failure")


# ---------------------------------------------------------------------------
# Honorific list wiring (lock-in test)
# ---------------------------------------------------------------------------


class TestHonorificListWiring:
    def test_honorific_list_default_is_non_empty_tuple_of_strings(self) -> None:
        assert isinstance(HONORIFIC_LIST_DEFAULT, tuple)
        assert len(HONORIFIC_LIST_DEFAULT) > 0
        assert all(isinstance(h, str) for h in HONORIFIC_LIST_DEFAULT)

    @pytest.mark.parametrize("honorific", HONORIFIC_LIST_DEFAULT)
    def test_every_honorific_appears_in_prompt(self, honorific: str) -> None:
        assert honorific in ROSTER_EXTRACTION_PROMPT

    @pytest.mark.parametrize("honorific", HONORIFIC_LIST_DEFAULT)
    def test_every_honorific_appears_in_system_prompt(self, honorific: str) -> None:
        """Every honorific in HONORIFIC_LIST_DEFAULT must appear in SYSTEM_PROMPT.

        SYSTEM_PROMPT tells the ballot OCR model which title prefixes to strip
        before matching.  A missing honorific would cause silent match failures
        at inference time.  This test pins the wiring so any future edit to
        HONORIFIC_LIST_DEFAULT that is not reflected in SYSTEM_PROMPT fails
        loudly here rather than silently in production.
        """
        assert honorific in SYSTEM_PROMPT


# ---------------------------------------------------------------------------
# Cycle 2.2 — GeminiOCRClient.extract contract
# ---------------------------------------------------------------------------


class TestExtractMethod:
    """Tests for ``GeminiOCRClient.extract`` (new in Cycle 2.2).

    All tests expect ``extract`` to be a kwargs-only method with the signature::

        def extract(
            self,
            *,
            image_url: str,
            categories: list[dict],
            ballot_values: list[dict],
        ) -> list[CellResult]:

    These tests will fail with ``AttributeError`` (no ``extract`` attribute) or
    ``ImportError`` (``CellResult`` not yet in ``models.py``) until GREEN ships.
    """

    def test_extract_returns_cell_results(self, fake_genai_extract: object) -> None:
        """Happy path: extract returns a non-empty list of CellResult instances.

        Canned response has one cell with category_id="c1", matched_value_id="v1".
        Asserts every public field has the correct type and valid range.

        ``CellResult`` is imported inside the test body so that a missing symbol
        raises ``ImportError`` at *test run time* (not collection time), keeping
        the pre-existing 89 tests collectable while the RED gate is in place.
        """
        from models import CellResult  # noqa: PLC0415 — intentional lazy import for RED phase

        client = GeminiOCRClient(fake_genai_extract)
        result = client.extract(
            image_url="http://example.com/ballot.jpg",
            categories=[{"id": "c1", "title": "Best Category", "required_group": None}],
            ballot_values=[{"id": "v1", "full_name": "Alice Smith", "aliases": ["alice"]}],
        )
        assert isinstance(result, list)
        assert len(result) == 1
        cell = result[0]
        assert isinstance(cell, CellResult)
        assert cell.category_id == "c1"
        assert cell.matched_value_id == "v1"
        assert cell.matched_value_name == "Alice Smith"
        assert 0.0 <= cell.confidence <= 1.0
        assert cell.rosak is False
        assert cell.multi_name is False
        assert isinstance(cell.raw_text, str)

    def test_quota_exceeded_raises_ocrquotaerror(
        self, fake_genai_quota: object
    ) -> None:
        """Quota sentinel (code=429) from the fake client must surface as OcrQuotaError.

        GREEN contract: catch any exception where ``exc.code == 429`` and raise
        ``OcrQuotaError``.  See ``_QuotaSentinel`` docstring in conftest.py.
        """
        client = GeminiOCRClient(fake_genai_quota)
        with pytest.raises(OcrQuotaError):
            client.extract(
                image_url="http://example.com/ballot.jpg",
                categories=[{"id": "c1", "title": "X", "required_group": None}],
                ballot_values=[{"id": "v1", "full_name": "A", "aliases": []}],
            )

    def test_parse_failure_raises_ocrparseerror(
        self, fake_genai_bad_json: object
    ) -> None:
        """Malformed JSON response must raise OcrParseError (not propagate JSONDecodeError).

        The canned text ``"not valid json {{{"`` is syntactically invalid JSON,
        not merely a schema mismatch.  GREEN must catch ``json.JSONDecodeError``
        and re-raise as ``OcrParseError`` (architect decision 3).
        """
        client = GeminiOCRClient(fake_genai_bad_json)
        with pytest.raises(OcrParseError):
            client.extract(
                image_url="http://example.com/ballot.jpg",
                categories=[{"id": "c1", "title": "X", "required_group": None}],
                ballot_values=[{"id": "v1", "full_name": "A", "aliases": []}],
            )


# ---------------------------------------------------------------------------
# Cycle 2.2 — fake-client contents-validation contract (1.3 follow-up lock)
# ---------------------------------------------------------------------------


class TestFakeClientContentsValidation:
    """Pins the Cycle 1.3 follow-up: fake must reject raw bytes / URL strings in contents.

    Real google-genai SDK rejects raw bytes / URL strings with INVALID_ARGUMENT —
    binary/URL inputs must be wrapped in a Part.  The unit-test fake mirrors
    this so the same class of bug fires at unit-test time rather than only at
    integration-test time.

    These tests call the fake *directly* (bypassing GeminiOCRClient) to verify
    the guard in isolation.  Instantiation uses ``make_fake_gemini_client``
    (the public factory from conftest.py) to avoid coupling to the private
    class name.
    """

    def test_raw_bytes_in_contents_raises_typeerror(
        self, fake_gemini_factory: object
    ) -> None:
        """Raw ``bytes`` item in contents list must raise ``TypeError``.

        Uses the ``fake_gemini_factory`` fixture (not a direct import) because
        conftest.py is loaded as a pytest plugin, not a regular module —
        ``from conftest import ...`` fails when ``tests/`` is absent from
        ``sys.path`` (``pythonpath = ["."]`` in pyproject.toml).
        """
        fake = fake_gemini_factory("{}")
        with pytest.raises(TypeError, match="Part-like"):
            fake.models.generate_content(
                model="x", contents=[b"\xff\xd8\xff\xe0raw-image-bytes"]
            )

    def test_bare_url_string_in_contents_raises_typeerror(
        self, fake_gemini_factory: object
    ) -> None:
        """A bare URL string in contents (not wrapped in a Part) must raise ``TypeError``."""
        fake = fake_gemini_factory("{}")
        with pytest.raises(TypeError, match="Part-like"):
            fake.models.generate_content(
                model="x", contents=["https://storage.googleapis.com/ballot.jpg"]
            )

    def test_part_like_object_in_contents_is_accepted(
        self, fake_gemini_factory: object
    ) -> None:
        """A duck-typed Part-like object (has ``from_uri``) must NOT raise."""
        fake = fake_gemini_factory('{"cells": []}')
        part_like = SimpleNamespace(from_uri=lambda *a, **k: None)
        # Should complete without raising; we don't care about the return value.
        fake.models.generate_content(model="x", contents=[part_like, "SYSTEM_PROMPT"])


# ---------------------------------------------------------------------------
# Cycle 2.2 REFACTOR — retry behaviour (pins @retry decorator contract)
# ---------------------------------------------------------------------------

# Shared valid extract JSON for retry tests (one cell, matches conftest _EXTRACT_JSON).
_VALID_EXTRACT_JSON = json.dumps(
    {
        "cells": [
            {
                "category_id": "c1",
                "raw_text": "Alice S.",
                "matched_value_id": "v1",
                "matched_value_name": "Alice Smith",
                "confidence": 0.92,
                "rosak": False,
                "multi_name": False,
            }
        ]
    }
)

_EXTRACT_KWARGS: dict = dict(
    image_url="http://example.com/ballot.jpg",
    categories=[{"id": "c1", "title": "Best Category", "required_group": None}],
    ballot_values=[{"id": "v1", "full_name": "Alice Smith", "aliases": ["alice"]}],
)


class TestRetryBehaviour:
    """Pins the ``@retry`` decorator contract on ``_call_gemini_for_extract``.

    All three tests use ``scripted_fake_factory`` (conftest.py) to script
    per-call behaviour and ``fake.models.call_count`` to assert exactly how
    many times the SDK was invoked.
    """

    def test_extract_retries_once_on_network_error_then_succeeds(
        self, scripted_fake_factory: object
    ) -> None:
        """OcrNetworkError on first attempt → @retry kicks in → second attempt succeeds."""
        from models import CellResult  # noqa: PLC0415

        fake = scripted_fake_factory(
            [OcrNetworkError("transient TCP failure"), _VALID_EXTRACT_JSON]
        )
        client = GeminiOCRClient(fake)
        result = client.extract(**_EXTRACT_KWARGS)
        assert fake.models.call_count == 2
        assert len(result) == 1
        assert isinstance(result[0], CellResult)

    def test_extract_does_not_retry_on_quota_error(
        self, scripted_fake_factory: object
    ) -> None:
        """OcrQuotaError must NOT retry — fail fast after one attempt."""
        fake = scripted_fake_factory([OcrQuotaError("quota (fake)")])
        client = GeminiOCRClient(fake)
        with pytest.raises(OcrQuotaError):
            client.extract(**_EXTRACT_KWARGS)
        assert fake.models.call_count == 1

    def test_extract_gives_up_after_two_network_error_attempts(
        self, scripted_fake_factory: object
    ) -> None:
        """stop_after_attempt(2) → second OcrNetworkError propagates, no further retry."""
        fake = scripted_fake_factory(
            [OcrNetworkError("attempt 1"), OcrNetworkError("attempt 2")]
        )
        client = GeminiOCRClient(fake)
        with pytest.raises(OcrNetworkError):
            client.extract(**_EXTRACT_KWARGS)
        assert fake.models.call_count == 2


# ---------------------------------------------------------------------------
# Cycle 2.2 REFACTOR — _map_sdk_exception (attribute-based fallback branch)
# ---------------------------------------------------------------------------


class TestMapSdkException:
    """Smoke-tests for ``_map_sdk_exception`` attribute-based fallback rules.

    These tests exercise the path taken when the real google-genai / httpx
    SDKs are absent (the common unit-test scenario).  They use plain
    ``Exception`` subclasses that carry a ``code`` attribute — the same
    pattern used by ``_QuotaSentinel`` and ``_NetworkSentinel`` in conftest.
    """

    def _exc_with_code(self, code: int) -> Exception:
        exc = Exception(f"fake exception code={code}")
        exc.code = code  # type: ignore[attr-defined]
        return exc

    def test_code_429_maps_to_quota_error(self) -> None:
        """Exception with code=429 → OcrQuotaError via attribute fallback."""
        result = _map_sdk_exception(self._exc_with_code(429))
        assert isinstance(result, OcrQuotaError)

    def test_code_503_maps_to_network_error(self) -> None:
        """Exception with code=503 → OcrNetworkError via attribute fallback."""
        result = _map_sdk_exception(self._exc_with_code(503))
        assert isinstance(result, OcrNetworkError)

    def test_code_500_maps_to_network_error(self) -> None:
        """Exception with code=500 → OcrNetworkError via attribute fallback."""
        result = _map_sdk_exception(self._exc_with_code(500))
        assert isinstance(result, OcrNetworkError)

    def test_unknown_exception_returns_none(self) -> None:
        """Exception with no code attribute → None (caller re-raises)."""
        result = _map_sdk_exception(ValueError("something unexpected"))
        assert result is None

    def test_extract_maps_sentinel_429_to_quota_error(
        self, scripted_fake_factory: object
    ) -> None:
        """Smoke: a sentinel with code=429 raised by fake → OcrQuotaError from extract."""

        class _NetworkSentinel(Exception):
            code: int = 429

        fake = scripted_fake_factory([_NetworkSentinel("quota sentinel")])
        client = GeminiOCRClient(fake)
        with pytest.raises(OcrQuotaError):
            client.extract(**_EXTRACT_KWARGS)
        assert fake.models.call_count == 1

    def test_extract_maps_sentinel_503_to_network_error_and_retries(
        self, scripted_fake_factory: object
    ) -> None:
        """Smoke: a sentinel with code=503 → OcrNetworkError → retry → second call succeeds."""
        from models import CellResult  # noqa: PLC0415

        class _NetworkSentinel(Exception):
            code: int = 503

        fake = scripted_fake_factory(
            [_NetworkSentinel("503 sentinel"), _VALID_EXTRACT_JSON]
        )
        client = GeminiOCRClient(fake)
        result = client.extract(**_EXTRACT_KWARGS)
        assert fake.models.call_count == 2
        assert isinstance(result[0], CellResult)

