"""Integration tests for seed_teachers — require GEMINI_API_KEY + teachers/1.jpeg.

These tests hit the real Gemini API.  They are automatically skipped in CI when
either the API key or the fixture image is absent, so the CI pipeline stays
green without credentials.

Run locally:
    docker compose -f infra/docker-compose.yml run --rm \\
        --env-file .env \\
        -v "$(pwd)/services/ocr:/app" \\
        -v "$(pwd)/teachers:/teachers" \\
        ocr bash -lc "pip install -q -r requirements-dev.txt && \\
                       pytest -v -m integration"
"""

import os
from pathlib import Path

import pytest

import google.genai as genai  # type: ignore[import]

from gemini_client import GeminiOCRClient
from models import CandidateExtraction
from scripts.seed_teachers import extract_teachers_from_image, normalize_name

# ---------------------------------------------------------------------------
# Module-level skip guard — runs before any test collection in this module.
# If either prerequisite is absent the whole module is skipped immediately,
# keeping CI green without requiring real credentials.
#
# Fixture path discovery: walk up from this file looking for a ``teachers``
# sibling. Works whether pytest runs from the repo root (parents[3] is the
# repo) or from inside the OCR container (only ``services/ocr`` is mounted at
# ``/app``, so parents[3] would IndexError). Either way, if no ``teachers``
# dir is reachable, the integration suite skips cleanly.
# ---------------------------------------------------------------------------

_GEMINI_API_KEY = os.environ.get("GEMINI_API_KEY", "")


def _find_teachers_image() -> str:
    env_override = os.environ.get("UNDI_TEACHERS_DIR")
    if env_override:
        return str(Path(env_override) / "1.jpeg")
    for parent in Path(__file__).resolve().parents:
        candidate = parent / "teachers" / "1.jpeg"
        if candidate.exists():
            return str(candidate)
    return ""


_TEACHER_IMAGE_PATH = _find_teachers_image()


@pytest.fixture(autouse=True, scope="module")
def _require_integration_prerequisites() -> None:
    """Skip the entire module when integration prerequisites are absent."""
    if not _GEMINI_API_KEY:
        pytest.skip("GEMINI_API_KEY env var is not set — skipping integration tests")
    if not os.path.exists(_TEACHER_IMAGE_PATH):
        pytest.skip(
            f"{_TEACHER_IMAGE_PATH} not found — skipping integration tests"
        )


# ---------------------------------------------------------------------------
# Integration tests
# ---------------------------------------------------------------------------


@pytest.mark.integration
def test_extract_teachers_from_real_image_returns_at_least_ten() -> None:
    """Real Gemini call on teachers/1.jpeg must return ≥ 10 candidates."""
    real_client = genai.Client(api_key=_GEMINI_API_KEY)
    ocr_client = GeminiOCRClient(real_client)

    result = extract_teachers_from_image(_TEACHER_IMAGE_PATH, ocr_client)

    assert isinstance(result, list), "Result must be a list"
    assert len(result) >= 10, f"Expected ≥10 candidates, got {len(result)}"


@pytest.mark.integration
def test_extract_teachers_all_full_names_non_empty() -> None:
    """All returned candidates must have a non-empty full_name."""
    real_client = genai.Client(api_key=_GEMINI_API_KEY)
    ocr_client = GeminiOCRClient(real_client)

    result = extract_teachers_from_image(_TEACHER_IMAGE_PATH, ocr_client)

    assert all(
        isinstance(c, CandidateExtraction) and len(c.full_name) > 0
        for c in result
    ), "All candidates must be CandidateExtraction with non-empty full_name"


@pytest.mark.integration
def test_extract_teachers_all_groups_are_list() -> None:
    """All returned candidates must have groups as a list (not None)."""
    real_client = genai.Client(api_key=_GEMINI_API_KEY)
    ocr_client = GeminiOCRClient(real_client)

    result = extract_teachers_from_image(_TEACHER_IMAGE_PATH, ocr_client)

    assert all(
        isinstance(c.groups, list) for c in result
    ), "All candidates must have groups as a list"


@pytest.mark.integration
def test_extract_teachers_normalised_keys_are_unique() -> None:
    """Normalised full_name keys must be unique — no duplicates from OCR output."""
    real_client = genai.Client(api_key=_GEMINI_API_KEY)
    ocr_client = GeminiOCRClient(real_client)

    result = extract_teachers_from_image(_TEACHER_IMAGE_PATH, ocr_client)

    keys = [normalize_name(c.full_name) for c in result]
    assert len(keys) == len(set(keys)), (
        "Normalised full_name values must be unique within a single image extraction"
    )
