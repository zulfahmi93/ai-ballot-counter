"""Unit and integration tests for VLM image extraction (Cycle 6.3 RED).

Target module: ``services/import/image_vlm.py`` (does not exist yet).
All tests in this file are expected to FAIL with::

    ModuleNotFoundError: No module named 'image_vlm'

until GREEN ships the implementation.

Integration tests require:
  - ``GEMINI_API_KEY`` env var
  - ``ballots/b-00001.jpeg`` present in the repo root

Skip semantics are enforced by the ``real_gemini_client`` fixture and a
module-level guard that fires *before* any collection, keeping CI green
without credentials.

Deviation from plan-001 sketch
-------------------------------
plan-001 §CYCLE 6.3 listed the integration test as::

    cats = extract_categories_from_image("ballots/b-00001.jpeg")
    assert all("title" in c for c in cats)

The locked architect verdict changed the return type to a Pydantic
``CategoryImportResult`` (not a list of dicts), added explicit DI of
``client``, and renamed the path helper to
``extract_categories_from_image_path``.  Therefore:

* attribute access ``c.title`` replaces dict key access ``c["title"]``.
* named kwarg ``client=real_gemini_client`` makes the DI visible.
* return shape is ``CategoryImportResult`` (with ``.categories`` list).

These deviations encode the architect verdict verbatim; they are not
style preferences.
"""

from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Iterator

import pytest

# FakeGeminiImageClient moved to conftest.py (Cycle 6.3 REFACTOR) so that
# test_metrics.py can use it without duplicating the class or importing
# across test-module boundaries.  ``tests/`` is a package (has __init__.py);
# ``from tests.conftest import FakeGeminiImageClient`` works because the
# service root is on pythonpath (pyproject.toml: ``pythonpath = ["."``).
from tests.conftest import FakeGeminiImageClient  # noqa: E402

# ---------------------------------------------------------------------------
# Module-level skip guard for real-Gemini tests
#
# Fires before any test in this module is collected.  Two preconditions:
#   1. GEMINI_API_KEY env var is present.
#   2. ballots/b-00001.jpeg is reachable from the repo root.
#
# Anchored via Path(__file__).resolve().parents[3] (mirrors Cycle 1.3 fix).
# ---------------------------------------------------------------------------

_GEMINI_API_KEY = os.environ.get("GEMINI_API_KEY", "")
_BALLOT_IMAGE_PATH: Path = (
    Path(__file__).resolve().parents[3] / "ballots" / "b-00001.jpeg"
)

# Lazy imports so ModuleNotFoundError surfaces at test-run time, not during
# collection of the rest of the suite.  (Mirrors pattern from test_gemini_client.py.)


# ---------------------------------------------------------------------------
# Canned JSON payloads
# ---------------------------------------------------------------------------

_FIVE_CATEGORIES_JSON = json.dumps(
    {
        "categories": [
            {"title": "Presiden", "required_group": None},
            {"title": "Timbalan Presiden", "required_group": "Lelaki"},
            {"title": "Naib Presiden", "required_group": None},
            {"title": "Setiausaha", "required_group": None},
            {"title": "Bendahari", "required_group": "Perempuan"},
        ]
    }
)

_TWO_CATEGORIES_JSON = json.dumps(
    {
        "categories": [
            {"title": "Presiden", "required_group": None},
            {"title": "Timbalan Presiden", "required_group": "Lelaki"},
        ]
    }
)

_WITH_BLANK_TITLE_JSON = json.dumps(
    {
        "categories": [
            {"title": "Presiden", "required_group": None},
            {"title": "   ", "required_group": None},  # blank — must be dropped
            {"title": "VP", "required_group": None},
        ]
    }
)

_MALFORMED_JSON = "not valid json {{{"

_VALID_SINGLE_JSON = json.dumps(
    {"categories": [{"title": "Presiden", "required_group": None}]}
)


# ---------------------------------------------------------------------------
# Fixtures
# ---------------------------------------------------------------------------


@pytest.fixture
def fake_image_client_valid() -> FakeGeminiImageClient:
    """Fake client that returns 5 well-formed categories on its one call."""
    return FakeGeminiImageClient([_FIVE_CATEGORIES_JSON])


@pytest.fixture
def fake_image_client_invalid_then_valid() -> FakeGeminiImageClient:
    """Fake client: first call returns malformed JSON; second returns 5 valid categories.

    Uses ``_FIVE_CATEGORIES_JSON`` (not ``_VALID_SINGLE_JSON``) on retry so the
    retry-success path is isolated from the partial-threshold logic — the test
    that consumes this fixture asserts both ``call_count == 2`` (retry happened)
    and ``partial is False`` (because 5 >= 3 threshold).  Mixing a 1-category
    payload would conflate the retry-mechanics concern with the partial-flag
    concern and force the implementation to special-case retry+sparse.
    """
    return FakeGeminiImageClient([_MALFORMED_JSON, _FIVE_CATEGORIES_JSON])


@pytest.fixture
def fake_image_client_two_categories() -> FakeGeminiImageClient:
    """Fake client that returns exactly 2 categories — triggers partial=True."""
    return FakeGeminiImageClient([_TWO_CATEGORIES_JSON])


@pytest.fixture
def fake_image_client_blank_title() -> FakeGeminiImageClient:
    """Fake: returns 3 entries where one has a blank title (must be dropped)."""
    return FakeGeminiImageClient([_WITH_BLANK_TITLE_JSON])


@pytest.fixture
def fake_image_client_always_malformed() -> FakeGeminiImageClient:
    """Fake: both calls return malformed JSON — triggers VlmParseError after 2 attempts."""
    return FakeGeminiImageClient([_MALFORMED_JSON, _MALFORMED_JSON])


@pytest.fixture
def fake_image_client_raises_vlm() -> FakeGeminiImageClient:
    """Fake: raises VlmParseError on first call (for endpoint test)."""
    # Returns malformed JSON twice so image_vlm raises VlmParseError
    return FakeGeminiImageClient([_MALFORMED_JSON, _MALFORMED_JSON])


@pytest.fixture
def real_gemini_client() -> Iterator[object]:
    """Construct a real GeminiImageClient backed by google.genai.Client.

    Module-level skip is checked here — skips both when GEMINI_API_KEY is
    absent AND when ballots/b-00001.jpeg is absent.

    Anchored path: Path(__file__).resolve().parents[3] / "ballots" / "b-00001.jpeg"
    mirrors the Cycle 1.3 fix that resolved the wrong-cwd bug.
    """
    if not _GEMINI_API_KEY:
        pytest.skip(
            "GEMINI_API_KEY env var is not set — skipping real_gemini tests",
            allow_module_level=True,
        )
    if not _BALLOT_IMAGE_PATH.exists():
        pytest.skip(
            f"{_BALLOT_IMAGE_PATH} not found — skipping real_gemini tests",
            allow_module_level=True,
        )

    import google.genai as genai  # type: ignore[import]
    from image_vlm import GeminiImageClient  # noqa: PLC0415

    raw_client = genai.Client(api_key=_GEMINI_API_KEY)
    yield GeminiImageClient(raw_client)


# ---------------------------------------------------------------------------
# A. Real-Gemini integration test
# ---------------------------------------------------------------------------


@pytest.mark.real_gemini
def test_image_extract_categories(real_gemini_client: object) -> None:
    """Live Gemini call against ballots/b-00001.jpeg must return ≥ 5 categories.

    Path passed as a relative string ("ballots/b-00001.jpeg") — the
    implementation must resolve it from the repo root, NOT the pytest cwd.
    This mirrors the Cycle 1.3 Path(__file__).resolve().parents[N] fix.
    """
    from image_vlm import extract_categories_from_image_path  # noqa: PLC0415

    cats = extract_categories_from_image_path(
        "ballots/b-00001.jpeg", client=real_gemini_client
    )
    assert len(cats.categories) >= 5
    assert all(c.title for c in cats.categories)
    # required_group is str | None — both shapes are valid for real ballot
    assert all(hasattr(c, "required_group") for c in cats.categories)


# ---------------------------------------------------------------------------
# B. Unit tests with FakeGeminiImageClient
# ---------------------------------------------------------------------------


def test_mock_gemini_returns_valid_schema(
    fake_image_client_valid: FakeGeminiImageClient,
) -> None:
    """Fake returns 5-category JSON → CategoryImportResult with 5 entries, partial=False."""
    from image_vlm import extract_categories_from_image  # noqa: PLC0415

    cats = extract_categories_from_image(b"fake-image-bytes", client=fake_image_client_valid)
    assert len(cats.categories) == 5
    assert cats.partial is False
    titles = [c.title for c in cats.categories]
    assert "Presiden" in titles
    # required_group nullable — both shapes must appear
    assert any(c.required_group is None for c in cats.categories)
    assert any(c.required_group == "Lelaki" for c in cats.categories)


def test_mock_gemini_returns_invalid_json_retries(
    fake_image_client_invalid_then_valid: FakeGeminiImageClient,
) -> None:
    """First call returns malformed JSON → retry; second returns valid → succeeds.

    Locked architect verdict: catch OcrParseError / ValidationError once,
    re-call once, max 2 attempts total.  No tenacity.
    """
    from image_vlm import extract_categories_from_image  # noqa: PLC0415

    cats = extract_categories_from_image(
        b"fake-image-bytes", client=fake_image_client_invalid_then_valid
    )
    # Fixture's retry response returns >= 3 categories so partial-threshold
    # logic is exercised independently of retry-mechanics.
    assert len(cats.categories) >= 3
    assert cats.partial is False
    assert fake_image_client_invalid_then_valid.call_count == 2


def test_low_confidence_returns_partial_flag(
    fake_image_client_two_categories: FakeGeminiImageClient,
) -> None:
    """Fake returns 2 categories — below threshold of 3 → partial=True.

    Locked architect verdict: partial = len(categories) < 3 after dropping
    empty-title entries.
    """
    from image_vlm import extract_categories_from_image  # noqa: PLC0415

    cats = extract_categories_from_image(
        b"fake-image-bytes", client=fake_image_client_two_categories
    )
    assert len(cats.categories) == 2
    assert cats.partial is True


# ---------------------------------------------------------------------------
# C. Additional unit tests
# ---------------------------------------------------------------------------


def test_drops_empty_title_entries(
    fake_image_client_blank_title: FakeGeminiImageClient,
) -> None:
    """Parser drops entries with blank/whitespace-only titles.

    Fake returns [{title:"Presiden",...}, {title:"   ",...}, {title:"VP",...}].
    After dropping the blank-title entry: 2 categories survive → partial=True
    (because 2 < 3 threshold).
    """
    from image_vlm import extract_categories_from_image  # noqa: PLC0415

    cats = extract_categories_from_image(
        b"fake-image-bytes", client=fake_image_client_blank_title
    )
    assert len(cats.categories) == 2
    assert cats.partial is True
    titles = [c.title for c in cats.categories]
    assert "Presiden" in titles
    assert "VP" in titles
    # Blank-title entry must not survive
    assert all(t.strip() for t in titles)


def test_invalid_json_twice_raises_vlm_parse_error(
    fake_image_client_always_malformed: FakeGeminiImageClient,
) -> None:
    """Both attempts return malformed JSON → VlmParseError raised; call_count == 2.

    Locked architect verdict: max 2 attempts total, no tenacity.
    VlmParseError must NOT cross-import from services/ocr/.
    """
    from image_vlm import VlmParseError, extract_categories_from_image  # noqa: PLC0415

    with pytest.raises(VlmParseError):
        extract_categories_from_image(
            b"fake-image-bytes", client=fake_image_client_always_malformed
        )
    assert fake_image_client_always_malformed.call_count == 2


# ---------------------------------------------------------------------------
# C. Endpoint tests
# ---------------------------------------------------------------------------


def test_post_import_image_template_endpoint_returns_200() -> None:
    """POST /import/image-template with image/jpeg → 200, CategoryImportResult shape.

    Uses dependency override for get_image_client (GREEN's job to define in
    main.py).  Test fails now because both image_vlm and the endpoint route
    do not exist.
    """
    from fastapi.testclient import TestClient  # noqa: PLC0415
    from main import app  # noqa: PLC0415
    from image_vlm import get_image_client  # noqa: PLC0415

    def _override() -> FakeGeminiImageClient:
        return FakeGeminiImageClient([_FIVE_CATEGORIES_JSON])

    app.dependency_overrides[get_image_client] = _override
    try:
        tc = TestClient(app)
        response = tc.post(
            "/import/image-template",
            files={"file": ("ballot.jpg", b"fake-image-bytes", "image/jpeg")},
        )
        assert response.status_code == 200
        data = response.json()
        assert "categories" in data
        assert "partial" in data
        assert "errors" in data
    finally:
        app.dependency_overrides.pop(get_image_client, None)


def test_post_import_image_template_unsupported_mime_returns_415() -> None:
    """POST /import/image-template with text/plain → 415 Unsupported Media Type.

    Locked architect verdict: mime allowlist image/jpeg, image/png; extension
    fallback for application/octet-stream.  text/plain is rejected.
    """
    from fastapi.testclient import TestClient  # noqa: PLC0415
    from main import app  # noqa: PLC0415
    from image_vlm import get_image_client  # noqa: PLC0415

    def _override() -> FakeGeminiImageClient:
        return FakeGeminiImageClient([_FIVE_CATEGORIES_JSON])

    app.dependency_overrides[get_image_client] = _override
    try:
        tc = TestClient(app)
        response = tc.post(
            "/import/image-template",
            files={"file": ("doc.txt", b"plain text", "text/plain")},
        )
        assert response.status_code == 415
    finally:
        app.dependency_overrides.pop(get_image_client, None)


def test_post_import_image_template_parse_error_returns_422() -> None:
    """POST /import/image-template when VlmParseError raised → 422 with vlm_parse_failed.

    Locked architect verdict: 422 body must be {error: "vlm_parse_failed",
    details: {...}}.
    """
    from fastapi.testclient import TestClient  # noqa: PLC0415
    from main import app  # noqa: PLC0415
    from image_vlm import get_image_client  # noqa: PLC0415

    def _override() -> FakeGeminiImageClient:
        # Always-malformed → VlmParseError after 2 attempts
        return FakeGeminiImageClient([_MALFORMED_JSON, _MALFORMED_JSON])

    app.dependency_overrides[get_image_client] = _override
    try:
        tc = TestClient(app)
        response = tc.post(
            "/import/image-template",
            files={"file": ("ballot.jpg", b"fake-image-bytes", "image/jpeg")},
        )
        assert response.status_code == 422
        data = response.json()
        assert data["error"] == "vlm_parse_failed"
        assert "details" in data
    finally:
        app.dependency_overrides.pop(get_image_client, None)
