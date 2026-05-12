"""Gemini client wrapper used by the OCR service.

This module exposes:

* ``GeminiOCRClient`` — a thin, dependency-injectable wrapper around the
  ``google.genai`` SDK whose only Cycle-1.3 responsibility is roster
  extraction from a single image.
* ``OcrError`` and three subclasses (``OcrQuotaError``, ``OcrNetworkError``,
  ``OcrParseError``).  Only ``OcrParseError`` is raised by this module
  today; the other two are stubs that Cycle 2.2 will start emitting when
  retry / quota / network error mapping is added.
"""

from __future__ import annotations

import json
from typing import Any

from pydantic import ValidationError

from models import CandidateExtraction, RosterExtraction
from normalize import HONORIFIC_LIST_DEFAULT


# ---------------------------------------------------------------------------
# Exception hierarchy (Cycle 2.2 will extend retry / mapping logic)
# ---------------------------------------------------------------------------


class OcrError(Exception):
    """Base class for all OCR-layer errors raised by the Gemini client."""


class OcrQuotaError(OcrError):
    """Raised when Gemini reports quota exhaustion (rate limit / billing)."""


class OcrNetworkError(OcrError):
    """Raised on transport-layer failure (DNS, TCP, TLS, timeout)."""


class OcrParseError(OcrError):
    """Raised when the Gemini response cannot be decoded into the expected schema."""


# ---------------------------------------------------------------------------
# Prompt — locked verbatim by the architect for Cycle 1.3
# ---------------------------------------------------------------------------

_HONORIFICS_STR = ", ".join(HONORIFIC_LIST_DEFAULT)
ROSTER_EXTRACTION_PROMPT = f"""\
You are extracting a roster from a scanned document.

Read every legible name in the image.  For each entry return:

* `full_name`: the person's name exactly as written, trimmed of stray
  whitespace.  Do NOT prefix honorifics ({_HONORIFICS_STR}); strip
  them.  Preserve original casing where possible.
* `groups`: a list of classification tags visible on the row.  Common
  tags include gender (`M` for male / lelaki, `F` for female / perempuan)
  but may include any other column-derived label (e.g. department).
  If no classification is visible, return an empty list `[]`.

Rules:

1. Skip header rows, column titles, and totals — only return individual
   people.
2. Skip illegible entries entirely rather than guessing.
3. Do not invent groups that are not visible on the row.
4. Return JSON only — no prose, no markdown fences.  The shape is
   `{{"candidates": [{{"full_name": "...", "groups": ["..."]}}]}}`.
"""


# ---------------------------------------------------------------------------
# Client
# ---------------------------------------------------------------------------


class GeminiOCRClient:
    """Dependency-injected wrapper around the Gemini SDK for roster OCR.

    Constructor takes any object that exposes
    ``.models.generate_content(...)`` — the real ``google.genai.Client`` in
    production, a fake in tests.  This keeps unit tests free of network
    calls while pinning the public surface used downstream.
    """

    def __init__(self, client: Any, model: str = "gemini-3.1-flash-lite") -> None:
        self.client = client
        self.model = model

    def extract_roster(self, image_bytes: bytes) -> list[CandidateExtraction]:
        """Extract a list of candidates from a single roster image.

        Args:
            image_bytes: Raw bytes of a JPEG/PNG image.

        Returns:
            A list of validated ``CandidateExtraction`` objects.

        Raises:
            OcrParseError: If the response cannot be parsed as JSON, lacks
                the ``candidates`` key, or fails Pydantic validation.
        """
        config = self._build_config()
        image_part = self._build_image_part(image_bytes)
        response = self.client.models.generate_content(
            model=self.model,
            contents=[image_part, ROSTER_EXTRACTION_PROMPT],
            config=config,
        )

        # Defensive: response.text may be None or missing on certain SDK
        # responses (e.g. safety blocks).  Treat all of these as parse errors;
        # Cycle 2.2 will refine the mapping.
        text = getattr(response, "text", None)
        if not text:
            raise OcrParseError("Gemini returned an empty response body")

        try:
            payload = json.loads(text)
        except json.JSONDecodeError as exc:
            raise OcrParseError(f"Gemini response was not valid JSON: {exc}") from exc

        try:
            roster = RosterExtraction.model_validate(payload)
        except ValidationError as exc:
            raise OcrParseError(
                f"Gemini response failed RosterExtraction validation: {exc}"
            ) from exc

        return roster.candidates

    # ------------------------------------------------------------------
    # Internals
    # ------------------------------------------------------------------

    def _build_image_part(self, image_bytes: bytes) -> Any:
        """Wrap raw image bytes in a ``google.genai`` ``Part`` for the SDK.

        Lazy import: unit tests pass through raw bytes (the fake client
        ignores the contents argument entirely), so the SDK is only required
        when the real ``google.genai.Client`` is in use.
        """
        try:
            from google.genai import types  # type: ignore[import-not-found]
        except ImportError:
            return image_bytes

        return types.Part.from_bytes(data=image_bytes, mime_type="image/jpeg")

    def _build_config(self) -> Any:
        """Build the ``GenerateContentConfig`` for a JSON-mode call.

        Imported lazily so unit tests (which mock ``client.models.generate_content``
        and never touch the real SDK) do not require ``google-genai`` to be
        installed at import time.  The integration test installs the SDK and
        hits this branch.

        Only ``response_mime_type`` is set: Pydantic's
        ``CandidateExtraction.model_config = ConfigDict(extra="forbid")``
        emits ``additionalProperties: false`` when serialised as a JSON
        schema, which the Gemini API rejects with INVALID_ARGUMENT.  We
        therefore omit ``response_schema`` and rely on the prompt + our own
        ``RosterExtraction.model_validate`` to enforce the contract.
        """
        try:
            from google.genai.types import GenerateContentConfig  # type: ignore[import-not-found]
        except ImportError:
            # SDK not installed — fall back to a plain dict.  The fake client
            # in unit tests ignores this argument entirely.
            return {"response_mime_type": "application/json"}

        return GenerateContentConfig(response_mime_type="application/json")
