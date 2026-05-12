"""Gemini client wrapper used by the OCR service.

This module exposes:

* ``GeminiOCRClient`` — a thin, dependency-injectable wrapper around the
  ``google.genai`` SDK whose responsibilities are roster extraction from a
  single image and ballot cell extraction via ``extract``.
* ``OcrError`` and three subclasses (``OcrQuotaError``, ``OcrNetworkError``,
  ``OcrParseError``).
* ``_map_sdk_exception`` — private helper that translates SDK / transport
  exceptions into the ``OcrError`` hierarchy using lazy imports so the
  module loads cleanly in unit-test environments where ``google-genai`` and
  ``httpx`` are absent.

Retry policy (Cycle 2.2):
  ``_call_gemini_for_extract`` is decorated with
  ``@retry(retry=retry_if_exception_type(OcrNetworkError),
           stop=stop_after_attempt(2), reraise=True)``.
  This gives one automatic retry for transient transport failures.
  ``OcrQuotaError`` and ``OcrParseError`` propagate immediately — retrying
  quota errors wastes budget; parse errors are deterministic.
"""

from __future__ import annotations

import json
from typing import Any

from tenacity import retry, retry_if_exception_type, stop_after_attempt

from pydantic import ValidationError

from models import CandidateExtraction, CellResult, OcrExtraction, RosterExtraction
from normalize import HONORIFIC_LIST_DEFAULT
from prompts import SYSTEM_PROMPT, USER_TEMPLATE


# ---------------------------------------------------------------------------
# Exception hierarchy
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
# SDK exception mapper
# ---------------------------------------------------------------------------


def _map_sdk_exception(exc: BaseException) -> OcrError | None:
    """Map a raw SDK / transport exception to an ``OcrError`` subclass.

    Returns an ``OcrError`` instance if a mapping applies; returns ``None``
    if the caller should re-raise the original exception unchanged.

    Design — lazy imports:
    ``google.genai``, ``google.api_core``, and ``httpx`` / ``requests`` are
    optional in the unit-test environment (only the Docker image installs the
    full set of runtime deps).  Every ``isinstance`` check is guarded by a
    try-import so an ``ImportError`` silently falls through to the next rule
    rather than crashing at module import time.  Attribute-based fallback
    (``getattr(exc, "code", None)``) covers both the real SDK types *and* the
    ``_QuotaSentinel``/``_NetworkSentinel`` fakes used in unit tests.

    Mapping rules (locked by Cycle 2.2 architect verdict §3):
    1. ``google.genai.errors.ClientError`` with ``code == 429``
       OR ``google.api_core.exceptions.ResourceExhausted`` → ``OcrQuotaError``
    2. ``google.genai.errors.ServerError`` (5xx)
       OR ``google.api_core.exceptions.DeadlineExceeded``
       OR ``requests``/``httpx`` ``ConnectionError``/``Timeout`` → ``OcrNetworkError``
    3. Fallthrough: any other ``google.genai.errors.APIError`` → ``OcrNetworkError``
    4. Attribute-based fallback: ``exc.code == 429`` → ``OcrQuotaError``;
       ``exc.code`` in 500-range → ``OcrNetworkError``.
    5. No mapping → return ``None`` (caller re-raises original).
    """
    # --- Rule 1a: google.genai ClientError with code 429 ---
    try:
        from google.genai import errors as _genai_errors  # type: ignore[import-not-found]

        if isinstance(exc, _genai_errors.ClientError) and getattr(exc, "code", None) == 429:
            return OcrQuotaError(str(exc))
    except ImportError:
        pass

    # --- Rule 1b: google.api_core ResourceExhausted ---
    try:
        from google.api_core import exceptions as _api_core_exc  # type: ignore[import-not-found]

        if isinstance(exc, _api_core_exc.ResourceExhausted):
            return OcrQuotaError(str(exc))
    except ImportError:
        pass

    # --- Rule 2a: google.genai ServerError (5xx) ---
    try:
        from google.genai import errors as _genai_errors  # type: ignore[import-not-found]  # noqa: F811

        if isinstance(exc, _genai_errors.ServerError):
            return OcrNetworkError(str(exc))
    except ImportError:
        pass

    # --- Rule 2b: google.api_core DeadlineExceeded ---
    try:
        from google.api_core import exceptions as _api_core_exc  # type: ignore[import-not-found]  # noqa: F811

        if isinstance(exc, _api_core_exc.DeadlineExceeded):
            return OcrNetworkError(str(exc))
    except ImportError:
        pass

    # --- Rule 2c: httpx transport errors ---
    try:
        import httpx  # type: ignore[import-not-found]

        if isinstance(exc, (httpx.ConnectError, httpx.TimeoutException)):
            return OcrNetworkError(str(exc))
    except ImportError:
        pass

    # --- Rule 2d: requests transport errors ---
    try:
        import requests  # type: ignore[import-not-found]

        if isinstance(exc, (requests.ConnectionError, requests.Timeout)):
            return OcrNetworkError(str(exc))
    except ImportError:
        pass

    # --- Rule 3: fallthrough for any other google.genai APIError ---
    try:
        from google.genai import errors as _genai_errors  # type: ignore[import-not-found]  # noqa: F811

        if isinstance(exc, _genai_errors.APIError):
            return OcrNetworkError(str(exc))
    except ImportError:
        pass

    # --- Rule 4: attribute-based fallback (covers unit-test sentinels) ---
    code = getattr(exc, "code", None)
    if code == 429:
        return OcrQuotaError(str(exc))
    if isinstance(code, int) and 500 <= code < 600:
        return OcrNetworkError(str(exc))

    # No mapping applies — caller re-raises.
    return None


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
        # responses (e.g. safety blocks).  Treat all of these as parse errors.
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

    def _build_image_part_from_uri(self, image_url: str) -> Any:
        """Wrap an image URL in a ``google.genai`` ``Part`` for the SDK.

        Mirrors ``_build_image_part`` but for URI-addressed images rather than
        raw bytes.  Used by ``extract`` (Cycle 2.2).

        Lazy import: unit tests use a fake client that never inspects the
        contents argument, so the SDK is only required when the real
        ``google.genai.Client`` is in use.
        """
        try:
            from google.genai import types  # type: ignore[import-not-found]
        except ImportError:
            # SDK not installed — return a duck-typed Part-like stub so the
            # fake client's contents-validation guard (which accepts objects
            # with a ``from_uri`` attribute) passes in unit tests.
            from types import SimpleNamespace  # noqa: PLC0415 — lazy import by design

            stub = SimpleNamespace(from_uri=lambda *a, **k: None)
            return stub

        return types.Part.from_uri(file_uri=image_url, mime_type="image/jpeg")

    @retry(
        retry=retry_if_exception_type(OcrNetworkError),
        stop=stop_after_attempt(2),
        reraise=True,
    )
    def _call_gemini_for_extract(self, image_part: Any, user_text: str) -> str:
        """Call ``generate_content`` for ballot extraction and return response text.

        Decorated with ``@retry`` so that an ``OcrNetworkError`` triggers one
        automatic retry (``stop_after_attempt(2)`` = 1 retry total).
        ``OcrQuotaError`` and ``OcrParseError`` propagate immediately — retrying
        quota errors wastes API budget; parse errors are deterministic.

        SDK exceptions are mapped to ``OcrError`` subclasses via
        ``_map_sdk_exception`` *inside* this method so the decorator sees the
        already-translated ``OcrNetworkError`` and retries accordingly.

        Args:
            image_part: A Part-like object wrapping the ballot image URI.
            user_text: The formatted USER_TEMPLATE string for this call.

        Returns:
            The raw text body from the Gemini response.

        Raises:
            OcrNetworkError: On transport failure; retried once automatically.
            OcrQuotaError: On quota exhaustion (429); NOT retried.
            OcrParseError: If ``response.text`` is empty or missing.
        """
        config = self._build_config()
        try:
            response = self.client.models.generate_content(
                model=self.model,
                contents=[image_part, SYSTEM_PROMPT, user_text],
                config=config,
            )
        except OcrError:
            # Already-mapped OcrError subclasses propagate unchanged.
            raise
        except Exception as exc:
            mapped = _map_sdk_exception(exc)
            if mapped is not None:
                raise mapped from exc
            raise

        text = getattr(response, "text", None)
        if not text:
            raise OcrParseError("Gemini returned an empty response body")
        return text

    def extract(
        self,
        *,
        image_url: str,
        categories: list[dict],
        ballot_values: list[dict],
    ) -> list[CellResult]:
        """Extract vote cells from a ballot image.

        Args:
            image_url: Public or GCS URI of the ballot JPEG image.
            categories: List of category dicts, each with keys ``id``,
                ``title``, and ``required_group``.
            ballot_values: List of candidate option dicts, each with keys
                ``id``, ``full_name``, and ``aliases``.

        Returns:
            A list of ``CellResult`` objects — one per category in ``categories``.

        Raises:
            OcrQuotaError: When the upstream Gemini API signals quota exhaustion.
            OcrNetworkError: On transport-layer failure after one retry.
            OcrParseError: When the response body is empty, not valid JSON, or
                fails ``OcrExtraction`` Pydantic validation.
        """
        image_part = self._build_image_part_from_uri(image_url)
        user_text = USER_TEMPLATE.format(
            n=len(categories),
            categories_json=json.dumps(categories),
            ballot_values_json=json.dumps(ballot_values),
        )

        # _call_gemini_for_extract handles SDK exception mapping + retry.
        # OcrParseError / OcrQuotaError / OcrNetworkError propagate unchanged.
        text = self._call_gemini_for_extract(image_part, user_text)

        try:
            payload = json.loads(text)
        except json.JSONDecodeError as exc:
            raise OcrParseError(
                f"Gemini response was not valid JSON: {exc}"
            ) from exc

        try:
            result = OcrExtraction.model_validate(payload)
        except ValidationError as exc:
            raise OcrParseError(
                f"Gemini response failed OcrExtraction validation: {exc}"
            ) from exc

        return result.cells
