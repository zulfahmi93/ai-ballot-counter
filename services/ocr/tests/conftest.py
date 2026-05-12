"""Shared test fixtures for the OCR service test suite."""

import json
from types import SimpleNamespace
from typing import Any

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


def _is_part_like(item: Any) -> bool:
    """Return True if *item* looks like a google.genai ``Part`` object.

    A Part-like object satisfies at least one of:
    - has a ``from_bytes`` attribute (class-level factory method on real Part)
    - has a ``from_uri``  attribute (class-level factory method on real Part)
    - its class is literally named ``"Part"`` (covers the real SDK type when
      the SDK is installed but type-checked via isinstance is impractical)

    This mirrors architect decision 5: binary/URL inputs must be wrapped;
    Part-like duck-typed objects are accepted.
    """
    return (
        hasattr(item, "from_bytes")
        or hasattr(item, "from_uri")
        or type(item).__name__ == "Part"
    )


def _validate_contents(contents: Any) -> None:
    """Raise ``TypeError`` if *contents* contains a raw ``bytes`` value or a
    bare URL string (``http://``, ``https://``, ``gs://``).

    Rationale (Cycle 1.3 post-APPROVED lesson): the real google-genai SDK
    rejects raw bytes / URL strings with INVALID_ARGUMENT — binary and URL
    inputs must be wrapped in a ``Part``.  The unit-test fake mirrors this so
    the same class of bug is caught at unit-test time rather than only at
    integration-test time.

    Strings that are *not* bare URLs (e.g. the SYSTEM_PROMPT or USER_TEMPLATE
    body) are allowed; they are regular text content, not resource references.
    Existing Cycle 1.3 tests pass through ``_build_image_part`` which already
    wraps bytes in a Part — they must keep working unmodified.
    """
    if not hasattr(contents, "__iter__") or isinstance(contents, (str, bytes)):
        return
    for item in contents:
        if isinstance(item, bytes):
            raise TypeError(
                "contents must wrap binary/URL inputs in a Part-like object; "
                f"got raw bytes of length {len(item)}"
            )
        if isinstance(item, str) and item.startswith(("http://", "https://", "gs://")):
            raise TypeError(
                "contents must wrap binary/URL inputs in a Part-like object; "
                f"got bare URL string: {item!r}"
            )


class _FakeModels:
    """Fake `.models` namespace on the Gemini client.

    Routes responses by call number so a two-image test receives distinct
    payloads without inspecting actual image bytes.

    Contents-validation guard (architect decision 5, Cycle 2.2):
    ``generate_content`` raises ``TypeError`` when ``contents`` contains a raw
    ``bytes`` value or a bare URL string that starts with ``http://``,
    ``https://``, or ``gs://``.  Part-like duck-typed objects pass through.
    Existing Cycle 1.3 tests already wrap via ``_build_image_part`` and are
    therefore unaffected.
    """

    def __init__(self, text: str | None = None) -> None:
        self._call_count = 0
        self._text = text  # when set, every call returns this text

    def generate_content(self, **kwargs: object) -> SimpleNamespace:
        _validate_contents(kwargs.get("contents", []))
        self._call_count += 1
        if self._text is not None:
            return SimpleNamespace(text=self._text)
        payload = _JSON_A if self._call_count == 1 else _JSON_B
        return SimpleNamespace(text=payload)


class _FakeGeminiClient:
    """Drop-in DI substitute for ``google.genai.Client``.

    Exposes the same ``.models.generate_content(...)`` interface used by
    ``GeminiOCRClient``.  Resetting ``models`` between tests is intentional —
    each fixture call creates a fresh ``_FakeModels`` with its own counter.
    """

    def __init__(self, text: str | None = None) -> None:
        self.models = _FakeModels(text=text)


def make_fake_gemini_client(text: str) -> _FakeGeminiClient:
    """Factory — return a ``_FakeGeminiClient`` whose every ``generate_content``
    call returns ``SimpleNamespace(text=text)``.

    Design choice: exposing a public factory (rather than importing the private
    class) keeps ``TestFakeClientContentsValidation`` decoupled from the
    internal class name while still exercising the real guard logic.
    """
    return _FakeGeminiClient(text=text)


# ---------------------------------------------------------------------------
# Canned Cycle 2.2 OCR extraction payload — valid against OcrExtraction /
# CellResult schema (architect decision 2).
# ---------------------------------------------------------------------------

_EXTRACT_JSON = json.dumps(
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


# ---------------------------------------------------------------------------
# Sentinel exception used by fake_genai_quota (architect decision 3).
#
# GREEN must catch any exception where ``exc.code == 429`` and map it to
# ``OcrQuotaError``.  Using a sentinel avoids a hard dependency on the real
# google.genai error types in the unit suite — the real SDK raises
# ``google.genai.errors.ClientError`` (or similar) with the same ``code``
# attribute.  GREEN can either:
#   (a) catch ``Exception`` and inspect ``.code``, or
#   (b) also catch the real SDK type alongside the sentinel.
# Either mapping satisfies this test.
# ---------------------------------------------------------------------------


class _QuotaSentinel(Exception):
    """Fake quota-exceeded error.  Carries ``code = 429`` as a contract hint
    for GREEN: map any exception with ``exc.code == 429`` → ``OcrQuotaError``.
    """

    code: int = 429


@pytest.fixture()
def fake_gemini_client_two_images() -> _FakeGeminiClient:
    """Return a fresh fake Gemini client for two-image extraction tests.

    First call to ``.models.generate_content(...)`` returns roster A;
    second call returns roster B.  Both payloads are valid against
    ``RosterExtraction`` with ≥6 candidates each and at least one shared
    name (Ahmad Zulkifli) for the dedup test.
    """
    return _FakeGeminiClient()


# ---------------------------------------------------------------------------
# Cycle 2.2 fixtures
# ---------------------------------------------------------------------------


@pytest.fixture()
def fake_genai_extract() -> _FakeGeminiClient:
    """Fake client that returns a valid single-cell OcrExtraction JSON payload.

    Used by ``TestExtractMethod.test_extract_returns_cell_results``.
    The canned response conforms to architect decision 2 (CellResult schema).
    """
    return make_fake_gemini_client(_EXTRACT_JSON)


@pytest.fixture()
def fake_genai_bad_json() -> _FakeGeminiClient:
    """Fake client whose ``generate_content`` returns malformed JSON.

    Intentionally *not* just a schema mismatch — the text is syntactically
    invalid JSON so ``json.JSONDecodeError`` fires, which GREEN must map to
    ``OcrParseError`` (architect decision 3).
    """
    return make_fake_gemini_client("not valid json {{{")


class _FakeModelsRaisingQuota:
    """``models`` stub that raises ``_QuotaSentinel`` (code=429) on every call."""

    def generate_content(self, **kwargs: object) -> SimpleNamespace:  # noqa: ARG002
        _validate_contents(kwargs.get("contents", []))
        raise _QuotaSentinel("quota exceeded (fake)")


class _FakeGeminiClientQuota:
    """Fake Gemini client for quota-error tests.

    ``generate_content`` raises ``_QuotaSentinel`` with ``code == 429``.
    GREEN contract: catch exception where ``exc.code == 429`` → ``OcrQuotaError``.
    """

    def __init__(self) -> None:
        self.models = _FakeModelsRaisingQuota()


@pytest.fixture()
def fake_genai_quota() -> _FakeGeminiClientQuota:
    """Fake client that raises a 429-coded sentinel exception on every call."""
    return _FakeGeminiClientQuota()


class _FakeModelsRaisingNetwork:
    """``models`` stub that raises ``OcrNetworkError`` on every call."""

    def generate_content(self, **kwargs: object) -> SimpleNamespace:  # noqa: ARG002
        _validate_contents(kwargs.get("contents", []))
        from gemini_client import OcrNetworkError

        raise OcrNetworkError("network down (fake)")


class _FakeGeminiClientNetwork:
    """Fake Gemini client for network-error tests.

    ``generate_content`` raises ``OcrNetworkError`` directly.
    This bypasses the SDK exception mapping (which is tested in Cycle 2.2).
    The test exercises only the route's exception handler.
    """

    def __init__(self) -> None:
        self.models = _FakeModelsRaisingNetwork()


@pytest.fixture()
def fake_genai_network() -> _FakeGeminiClientNetwork:
    """Fake client that raises OcrNetworkError on every call."""
    return _FakeGeminiClientNetwork()


@pytest.fixture()
def fake_gemini_factory():
    """Return the ``make_fake_gemini_client`` factory for use in tests.

    This fixture exists because ``conftest.py`` is loaded by pytest as a plugin
    — not as a regular importable module — so ``from conftest import ...`` fails
    when ``tests/`` is not on ``sys.path`` (``pythonpath = ["."]`` in
    ``pyproject.toml`` adds only the service root, not the tests sub-dir).

    Tests that need to construct a ``_FakeGeminiClient`` directly should accept
    this fixture and call ``fake_gemini_factory(text)`` instead of
    ``make_fake_gemini_client(text)`` via direct import.
    """
    return make_fake_gemini_client


# ---------------------------------------------------------------------------
# Scripted fake factory — for retry-behaviour tests (Cycle 2.2 REFACTOR)
# ---------------------------------------------------------------------------


class _ScriptedFakeModels:
    """``models`` stub that replays a fixed sequence of per-call behaviors.

    Each entry in ``behaviors`` is either:
    - An ``Exception`` instance → that call raises the exception.
    - A ``str`` → that call returns ``SimpleNamespace(text=<str>)``.

    When all scripted behaviors are exhausted any further call raises
    ``IndexError`` so tests catch accidental over-calling immediately.

    Contents-validation (Cycle 1.3 follow-up) still fires on every call.
    """

    def __init__(self, behaviors: list[Exception | str]) -> None:
        self._behaviors = list(behaviors)
        self.call_count = 0

    def generate_content(self, **kwargs: object) -> SimpleNamespace:
        _validate_contents(kwargs.get("contents", []))
        if self.call_count >= len(self._behaviors):
            raise IndexError(
                f"_ScriptedFakeModels exhausted after {len(self._behaviors)} call(s); "
                f"got unexpected call #{self.call_count + 1}"
            )
        behavior = self._behaviors[self.call_count]
        self.call_count += 1
        if isinstance(behavior, Exception):
            raise behavior
        return SimpleNamespace(text=behavior)


class _ScriptedFakeGeminiClient:
    """Drop-in DI substitute that replays a fixed call script.

    ``models.call_count`` is exposed so tests can assert exactly how many
    times ``generate_content`` was called — critical for pinning retry counts.
    """

    def __init__(self, behaviors: list[Exception | str]) -> None:
        self.models = _ScriptedFakeModels(behaviors)


def make_scripted_fake_client(behaviors: list[Exception | str]) -> _ScriptedFakeGeminiClient:
    """Factory — return a client that replays ``behaviors`` one entry per call.

    Args:
        behaviors: Ordered list of per-call outcomes.  Each item is either
            an ``Exception`` instance (the call raises it) or a ``str``
            (the call returns ``SimpleNamespace(text=<str>)``).

    Design choice: a scripted factory makes retry-count assertions
    deterministic without patching ``tenacity`` internals or using
    ``unittest.mock`` call-count tracking on anonymous lambdas.  The
    ``_ScriptedFakeModels.call_count`` attribute is the single source of
    truth for "how many times did the SDK get called?"
    """
    return _ScriptedFakeGeminiClient(behaviors)


@pytest.fixture()
def scripted_fake_factory():
    """Return the ``make_scripted_fake_client`` factory for use in tests.

    Parallel to ``fake_gemini_factory`` — avoids direct conftest imports.
    Use in tests as::

        def test_foo(scripted_fake_factory):
            fake = scripted_fake_factory([OcrNetworkError("boom"), valid_json])
            ...
    """
    return make_scripted_fake_client


# ---------------------------------------------------------------------------
# Cycle 2.3 fixture — FastAPI TestClient with DI override
# ---------------------------------------------------------------------------


@pytest.fixture()
def client(fake_genai_extract):
    """FastAPI TestClient with get_gemini_client overridden to the canned fake.

    Uses app.dependency_overrides so tests never reach the real google.genai SDK.
    The fake's _FakeModels._call_count is observable via fake_genai_extract.models._call_count.
    """
    from fastapi.testclient import TestClient
    from main import app, get_gemini_client
    from gemini_client import GeminiOCRClient

    app.dependency_overrides[get_gemini_client] = lambda: GeminiOCRClient(fake_genai_extract)
    try:
        with TestClient(app) as tc:
            yield tc
    finally:
        app.dependency_overrides.clear()


@pytest.fixture()
def client_quota(fake_genai_quota):
    """FastAPI TestClient with quota-error fake injected.

    Pins that OcrQuotaError exceptions are mapped to HTTP 503 + Retry-After header.
    """
    from fastapi.testclient import TestClient
    from main import app, get_gemini_client
    from gemini_client import GeminiOCRClient

    app.dependency_overrides[get_gemini_client] = lambda: GeminiOCRClient(fake_genai_quota)
    try:
        with TestClient(app) as tc:
            yield tc
    finally:
        app.dependency_overrides.clear()


@pytest.fixture()
def client_network(fake_genai_network):
    """FastAPI TestClient with network-error fake injected.

    Pins that OcrNetworkError exceptions are mapped to HTTP 502.
    """
    from fastapi.testclient import TestClient
    from main import app, get_gemini_client
    from gemini_client import GeminiOCRClient

    app.dependency_overrides[get_gemini_client] = lambda: GeminiOCRClient(fake_genai_network)
    try:
        with TestClient(app) as tc:
            yield tc
    finally:
        app.dependency_overrides.clear()


@pytest.fixture()
def client_parse_error(fake_genai_bad_json):
    """FastAPI TestClient with parse-error fake injected.

    Pins that OcrParseError exceptions are mapped to HTTP 500.
    """
    from fastapi.testclient import TestClient
    from main import app, get_gemini_client
    from gemini_client import GeminiOCRClient

    app.dependency_overrides[get_gemini_client] = lambda: GeminiOCRClient(fake_genai_bad_json)
    try:
        with TestClient(app) as tc:
            yield tc
    finally:
        app.dependency_overrides.clear()


# ---------------------------------------------------------------------------
# Cycle 2.5 fixture — metrics state collector
# ---------------------------------------------------------------------------


class MetricsCollector:
    """Introspect Prometheus metrics by full public sample name and labels.

    Uses the canonical ``REGISTRY.collect()`` introspection path: each lookup
    iterates metric families and matches samples by ``sample.name`` (the full
    public name — Counter samples carry the ``_total`` suffix even though the
    family ``name`` is the stripped base form).  Returns ``0.0`` when a sample
    is absent — semantically equivalent to "never observed/incremented".
    """

    def __init__(self) -> None:
        from prometheus_client import REGISTRY
        self.registry = REGISTRY

    def get_counter_value(self, name: str, labels: dict[str, str]) -> float:
        """Return a Counter sample's value, or 0.0 if absent (never incremented)."""
        for family in self.registry.collect():
            for sample in family.samples:
                if sample.name == name and sample.labels == labels:
                    return sample.value
        return 0.0

    def get_histogram_count(self, name: str, labels: dict[str, str]) -> float:
        """Return the ``<name>_count`` sample value, or 0.0 if no observation made."""
        target = f"{name}_count"
        for family in self.registry.collect():
            for sample in family.samples:
                if sample.name == target and sample.labels == labels:
                    return sample.value
        return 0.0

    def get_histogram_sum(self, name: str, labels: dict[str, str]) -> float:
        """Return the ``<name>_sum`` sample value, or 0.0 if no observation made."""
        target = f"{name}_sum"
        for family in self.registry.collect():
            for sample in family.samples:
                if sample.name == target and sample.labels == labels:
                    return sample.value
        return 0.0

    def get_histogram_buckets(self, name: str) -> tuple[float, ...]:
        """Return the histogram's upper-bound boundary sequence (including +Inf).

        Bucket boundaries are identical across labelsets, so the first
        non-empty family yields the full sequence.
        """
        target = f"{name}_bucket"
        boundaries: list[float] = []
        seen: set[float] = set()
        for family in self.registry.collect():
            for sample in family.samples:
                if sample.name == target:
                    le = float(sample.labels["le"])
                    if le not in seen:
                        boundaries.append(le)
                        seen.add(le)
            if boundaries:
                break
        return tuple(boundaries)

    def get_gauge_value(self, name: str, labels: dict[str, str]) -> float:
        """Return a Gauge sample's value, or 0.0 if absent.

        Gauge samples carry the family name verbatim (no _total suffix),
        so pass the base metric name (e.g. ``ocr_review_rate``).
        """
        for family in self.registry.collect():
            for sample in family.samples:
                if sample.name == name and sample.labels == labels:
                    return sample.value
        return 0.0


@pytest.fixture(autouse=True)
def metrics_collector():
    """Reset metric state before AND after each test, then yield a MetricsCollector.

    Clearing each metric's ``_metrics`` dict (labelset → child) is the
    prometheus_client 0.21.x reset path that works uniformly for Counter,
    Histogram, and Gauge children. Also clears the per-election ring buffers
    (_review_buffers) added in Cycle 2.5 REFACTOR so deque state cannot bleed
    across tests.
    """
    import metrics as metrics_module

    targets = (
        metrics_module.ocr_calls_total,
        metrics_module.ocr_confidence,
        metrics_module.ocr_rosak_count,
        metrics_module.ocr_duration_seconds,
        metrics_module.ocr_review_rate,
    )

    for m in targets:
        m._metrics.clear()
    metrics_module._review_buffers.clear()

    yield MetricsCollector()

    for m in targets:
        m._metrics.clear()
    metrics_module._review_buffers.clear()
