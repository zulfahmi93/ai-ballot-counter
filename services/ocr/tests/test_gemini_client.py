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
)
from models import CandidateExtraction
from normalize import HONORIFIC_LIST_DEFAULT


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
