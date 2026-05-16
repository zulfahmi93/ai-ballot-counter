"""VLM image extraction for the UNDI Import Service (Cycle 6.3).

This module exposes:

* ``VlmParseError`` — raised when a Gemini response cannot be decoded as
  the expected schema after retry exhaustion.
* ``GeminiImageClient`` — thin, DI-friendly wrapper around ``google.genai``
  for category extraction from ballot images.
* ``CATEGORY_EXTRACTION_PROMPT`` — verbatim per LLM-architect locked verdict.
* ``CategoryExtractionResponse`` — Pydantic wrapper that validates the raw
  JSON returned by Gemini.
* ``extract_categories_from_image`` — single entry-point; handles retries.
* ``extract_categories_from_image_path`` — path-based convenience; resolves
  relative paths from the repo root.
* ``get_image_client`` — FastAPI dependency factory.

Design notes
------------
* ``response_schema`` is intentionally omitted from ``GenerateContentConfig``
  because Pydantic's ``extra="forbid"`` emits ``additionalProperties: false``
  which the Gemini API rejects with INVALID_ARGUMENT.  JSON mode is set via
  ``response_mime_type="application/json"`` only; strict shape is enforced
  post-call by our own ``model_validate``.  (Bug #2 from Cycle 1.3.)
* Image bytes are wrapped via ``Part.from_bytes(data=..., mime_type=...)``
  because google-genai v1.20+ rejects raw ``bytes`` in the contents list with
  INVALID_ARGUMENT.  (Bug #1 from Cycle 1.3.)
* Relative paths are anchored to the repo root via
  ``Path(__file__).resolve().parents[2]`` — ``image_vlm.py`` lives at
  ``services/import/image_vlm.py``; ``.parents[0]`` == ``services/import``,
  ``.parents[1]`` == ``services``, ``.parents[2]`` == repo root.
  (Bug #3 from Cycle 1.3.)
"""

from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any

from pydantic import BaseModel, ConfigDict, ValidationError

from models import CategoryImportResult, ImportedCategory


# ---------------------------------------------------------------------------
# Exception
# ---------------------------------------------------------------------------


class VlmParseError(Exception):
    """Raised when the Gemini response cannot be decoded as the expected schema.

    Raised after retry exhaustion (max 2 attempts).  Network errors propagate
    uncaught as the raw SDK exception.
    """


# ---------------------------------------------------------------------------
# Prompt — verbatim per LLM-architect locked verdict (Cycle 6.3)
# ---------------------------------------------------------------------------

CATEGORY_EXTRACTION_PROMPT = """\
You are extracting voting categories from a scanned ballot image.

Examine every section heading, label, or category block in the image.
For each voting category return:

* title: the category name exactly as written, trimmed of stray whitespace.
* required_group: any classification label visible next to the category
  (e.g. Lelaki, Perempuan, Male, Female, Sedan, SUV). Return null if no
  group restriction is visible.

Rules:
1. Return EVERY section heading or voting category visible in the image —
   include all of them, even if there are many.
2. Skip rows or cells that are clearly candidate names rather than category
   headings.
3. Do not invent group labels that are not visible.
4. Return JSON only — no prose, no markdown fences.
   Shape: {"categories": [{"title": "...", "required_group": "..." | null}]}
"""


# ---------------------------------------------------------------------------
# Pydantic models
# ---------------------------------------------------------------------------


class CategoryExtractionResponse(BaseModel):
    """Wrapper that validates the JSON structure returned by Gemini.

    ``extra="forbid"`` rejects hallucinated top-level fields.
    Uses ``ImportedCategory`` (the unified category model) so the validated
    list can be passed directly into ``CategoryImportResult.categories``.
    """

    model_config = ConfigDict(extra="forbid")

    categories: list[ImportedCategory]


# ---------------------------------------------------------------------------
# Client
# ---------------------------------------------------------------------------


class GeminiImageClient:
    """Thin, DI-friendly wrapper around ``google.genai`` for image extraction.

    Constructor takes any object that exposes ``.models.generate_content``
    — the real ``google.genai.Client`` in production, a fake in tests.

    Args:
        client: An object exposing ``.models.generate_content(...)``.
        model: Gemini model identifier.  Defaults to ``gemini-3.1-flash-lite``.
    """

    def __init__(
        self, client: Any, model: str = "gemini-3.1-flash-lite"
    ) -> None:
        self.client = client
        self.model = model

    def extract_categories(self, image_bytes: bytes) -> list[ImportedCategory]:
        """Extract voting categories from a single image.

        Makes one Gemini call, parses the JSON response, and validates it.
        Does NOT retry — the caller is responsible for retrying on
        ``VlmParseError``.

        Args:
            image_bytes: Raw bytes of a JPEG or PNG ballot image.

        Returns:
            A list of validated ``VlmCategory`` objects.

        Raises:
            VlmParseError: If the response is not valid JSON, missing the
                ``categories`` key, or fails Pydantic validation.
        """
        config = self._build_config()
        image_part = self._build_image_part(image_bytes)
        response = self.client.models.generate_content(
            model=self.model,
            contents=[image_part, CATEGORY_EXTRACTION_PROMPT],
            config=config,
        )

        text = getattr(response, "text", None)
        if not text:
            raise VlmParseError("Gemini returned an empty response body")

        try:
            payload = json.loads(text)
        except json.JSONDecodeError as exc:
            raise VlmParseError(
                f"Gemini response was not valid JSON: {exc}"
            ) from exc

        try:
            result = CategoryExtractionResponse.model_validate(payload)
        except ValidationError as exc:
            raise VlmParseError(
                f"Gemini response failed CategoryExtractionResponse validation: {exc}"
            ) from exc

        return result.categories

    # ------------------------------------------------------------------
    # Internals
    # ------------------------------------------------------------------

    def _build_image_part(self, image_bytes: bytes) -> Any:
        """Wrap raw image bytes in a ``google.genai`` ``Part`` for the SDK.

        Lazy import so unit tests (which use ``FakeGeminiImageClient`` and
        never require the real SDK) load cleanly without ``google-genai``
        installed.

        When the SDK is absent, returns a duck-typed stub with a ``mime_type``
        attribute so the ``FakeGeminiImageClient``'s contents-shape validation
        (which rejects raw ``bytes``) passes cleanly in unit tests.
        The stub carries the raw bytes so the fake can access them if needed.
        """
        try:
            from google.genai import types  # type: ignore[import-not-found]
        except ImportError:
            from types import SimpleNamespace  # noqa: PLC0415 — lazy import by design

            return SimpleNamespace(data=image_bytes, mime_type="image/jpeg")

        return types.Part.from_bytes(data=image_bytes, mime_type="image/jpeg")

    def _build_config(self) -> Any:
        """Build the ``GenerateContentConfig`` for a JSON-mode Gemini call.

        Only ``response_mime_type`` is set — ``response_schema`` is omitted
        because Pydantic v2's ``extra="forbid"`` emits
        ``additionalProperties: false`` which the Gemini API rejects with
        INVALID_ARGUMENT.  Strict schema enforcement is done post-call by
        ``CategoryExtractionResponse.model_validate``.

        Lazy import so unit tests load without the SDK installed.
        """
        try:
            from google.genai.types import GenerateContentConfig  # type: ignore[import-not-found]
        except ImportError:
            return {"response_mime_type": "application/json"}

        return GenerateContentConfig(response_mime_type="application/json")


# ---------------------------------------------------------------------------
# Entry-points
# ---------------------------------------------------------------------------


def extract_categories_from_image(
    data: bytes,
    client: Any,
) -> CategoryImportResult:
    """Extract voting categories from raw image bytes.

    Accepts either a ``GeminiImageClient`` instance (integration path where
    the caller already constructed the wrapper) or a raw SDK-interface client
    with a ``models.generate_content`` method (unit-test path where
    ``FakeGeminiImageClient`` is passed directly).  In the latter case, the
    client is wrapped in a ``GeminiImageClient`` automatically.

    Calls ``wrapped.extract_categories`` up to 2 times.  On a ``VlmParseError``
    from the first call, retries once.  If the second attempt also raises
    ``VlmParseError``, that error propagates to the caller.

    After a successful extraction:
    * Drops entries whose ``title`` is empty or whitespace-only.
    * Sets ``partial = True`` if fewer than 3 categories survive filtering.

    Args:
        data: Raw bytes of a JPEG or PNG ballot image.
        client: A ``GeminiImageClient`` or a raw SDK-interface object with
                ``models.generate_content`` (e.g. ``FakeGeminiImageClient``).

    Returns:
        A ``CategoryImportResult`` with the filtered categories, partial flag,
        and an empty errors list.

    Raises:
        VlmParseError: If both extraction attempts fail to produce valid JSON.
    """
    # Normalise: wrap raw SDK-interface fakes so we can always call
    # .extract_categories(...) below.
    if isinstance(client, GeminiImageClient):
        wrapped: GeminiImageClient = client
    else:
        wrapped = GeminiImageClient(client)

    from metrics import _record_extraction  # noqa: PLC0415 — lazy to mirror ocr/main.py

    categories: list[ImportedCategory]
    retried = False
    try:
        categories = wrapped.extract_categories(data)
    except VlmParseError:
        # First attempt failed — retry once.
        retried = True
        try:
            categories = wrapped.extract_categories(data)
        except VlmParseError:
            # Both attempts failed — emit metric before re-raising.
            _record_extraction("parse_error")
            raise

    # Drop entries with empty / whitespace-only titles.
    filtered = [c for c in categories if c.title.strip()]

    # partial=True when the extraction appears incomplete (fewer than 3
    # categories).  Pure threshold rule — locked by the architect verdict.
    partial = len(filtered) < 3

    # Emit outcome metric.  parse_retry_success wins over partial when both
    # apply — the retry signal is more operationally significant (see
    # services/import/metrics.py module docstring).
    if retried:
        _record_extraction("parse_retry_success")
    elif partial:
        _record_extraction("partial")
    else:
        _record_extraction("success")

    return CategoryImportResult(categories=filtered, partial=partial, errors=[])


def extract_categories_from_image_path(
    path: str | Path,
    client: Any,
) -> CategoryImportResult:
    """Extract voting categories from an image file on disk.

    Relative paths are resolved from the repository root, not the current
    working directory.  Repo root is ``Path(__file__).resolve().parents[2]``
    because ``image_vlm.py`` lives at ``services/import/image_vlm.py``:
    ``.parents[0]`` == ``services/import``,
    ``.parents[1]`` == ``services``,
    ``.parents[2]`` == repo root.

    Args:
        path: Path to the image file.  Absolute paths are used as-is;
              relative paths are anchored to the repo root.
        client: A ``GeminiImageClient`` (or compatible fake) for the API call.

    Returns:
        A ``CategoryImportResult`` as returned by
        ``extract_categories_from_image``.
    """
    p = Path(path)
    if not p.is_absolute():
        repo_root = Path(__file__).resolve().parents[2]
        p = repo_root / p

    image_bytes = p.read_bytes()
    return extract_categories_from_image(image_bytes, client=client)


# ---------------------------------------------------------------------------
# FastAPI dependency factory
# ---------------------------------------------------------------------------


def get_image_client() -> GeminiImageClient:
    """FastAPI dependency that constructs a real ``GeminiImageClient``.

    Reads ``GEMINI_API_KEY`` from the environment.  Tests override this
    dependency via ``app.dependency_overrides[get_image_client]``.

    Returns:
        A ``GeminiImageClient`` backed by a real ``google.genai.Client``.
    """
    import google.genai as genai  # type: ignore[import-not-found]  # noqa: PLC0415

    raw_client = genai.Client(api_key=os.environ["GEMINI_API_KEY"])
    return GeminiImageClient(raw_client)
