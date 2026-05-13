"""Tests for Import Service Prometheus metrics (Cycle 6.3 REFACTOR).

Pins that ``import_category_extractions_total`` is incremented with the correct
outcome label on each code path through ``extract_categories_from_image``.

Counter introspection uses the canonical ``REGISTRY.collect()`` path (same
as services/ocr/tests/test_metrics.py, Cycle 2.5): Counter samples carry the
``_total`` suffix in ``sample.name`` even though the family ``name`` is the
stripped base form.  ``metrics_collector.get_counter_value`` accepts the full
public name (with ``_total`` suffix).

The ``fake_image_client_factory`` fixture (conftest.py) provides
``FakeGeminiImageClient`` without duplicating the class or editing
test_image_vlm.py.
"""

from __future__ import annotations

import json

import pytest

# ---------------------------------------------------------------------------
# Canned JSON payloads (minimal, local to this module)
# ---------------------------------------------------------------------------

_FIVE_CATS = json.dumps(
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

_TWO_CATS = json.dumps(
    {
        "categories": [
            {"title": "Presiden", "required_group": None},
            {"title": "Timbalan Presiden", "required_group": "Lelaki"},
        ]
    }
)

_MALFORMED = "not valid json {{{"


# ---------------------------------------------------------------------------
# Helper
# ---------------------------------------------------------------------------

_COUNTER_NAME = "import_category_extractions_total"


def _call_extract(fake_client):
    """Invoke extract_categories_from_image with a fake client."""
    from image_vlm import extract_categories_from_image  # noqa: PLC0415

    return extract_categories_from_image(b"fake-image-bytes", client=fake_client)


# ---------------------------------------------------------------------------
# Outcome tests — one per locked label value
# ---------------------------------------------------------------------------


def test_success_path_increments_success_counter(
    fake_image_client_factory, metrics_collector
):
    """First attempt returns >= 3 categories → outcome='success' incremented by 1."""
    fake = fake_image_client_factory([_FIVE_CATS])
    _call_extract(fake)
    value = metrics_collector.get_counter_value(
        _COUNTER_NAME, {"outcome": "success"}
    )
    assert value == 1.0


def test_partial_path_increments_partial_counter(
    fake_image_client_factory, metrics_collector
):
    """First attempt returns < 3 categories → outcome='partial' incremented by 1."""
    fake = fake_image_client_factory([_TWO_CATS])
    _call_extract(fake)
    value = metrics_collector.get_counter_value(
        _COUNTER_NAME, {"outcome": "partial"}
    )
    assert value == 1.0
    # success counter must NOT be incremented
    assert metrics_collector.get_counter_value(_COUNTER_NAME, {"outcome": "success"}) == 0.0


def test_parse_retry_success_increments_retry_counter(
    fake_image_client_factory, metrics_collector
):
    """First attempt raises VlmParseError; second succeeds → outcome='parse_retry_success'.

    parse_retry_success wins over partial even if the retry result has < 3
    categories (spec: one label per call; retry signal is more significant).
    """
    fake = fake_image_client_factory([_MALFORMED, _FIVE_CATS])
    _call_extract(fake)
    value = metrics_collector.get_counter_value(
        _COUNTER_NAME, {"outcome": "parse_retry_success"}
    )
    assert value == 1.0
    # partial and success counters must NOT be incremented
    assert metrics_collector.get_counter_value(_COUNTER_NAME, {"outcome": "partial"}) == 0.0
    assert metrics_collector.get_counter_value(_COUNTER_NAME, {"outcome": "success"}) == 0.0


def test_parse_error_increments_parse_error_counter(
    fake_image_client_factory, metrics_collector
):
    """Both attempts raise VlmParseError → outcome='parse_error' incremented by 1."""
    from image_vlm import VlmParseError  # noqa: PLC0415

    fake = fake_image_client_factory([_MALFORMED, _MALFORMED])
    with pytest.raises(VlmParseError):
        _call_extract(fake)
    value = metrics_collector.get_counter_value(
        _COUNTER_NAME, {"outcome": "parse_error"}
    )
    assert value == 1.0


# ---------------------------------------------------------------------------
# Endpoint tests
# ---------------------------------------------------------------------------


def test_metrics_endpoint_returns_prometheus_format(metrics_collector):
    """GET /metrics returns 200 with text/plain Prometheus content-type."""
    from fastapi.testclient import TestClient  # noqa: PLC0415
    from main import app  # noqa: PLC0415

    tc = TestClient(app)
    response = tc.get("/metrics")
    assert response.status_code == 200
    content_type = response.headers.get("content-type", "")
    assert "text/plain" in content_type


def test_metrics_endpoint_includes_counter_name_after_call(
    fake_image_client_factory, metrics_collector
):
    """After a successful extraction, /metrics body includes the counter name."""
    from fastapi.testclient import TestClient  # noqa: PLC0415
    from main import app  # noqa: PLC0415
    from image_vlm import get_image_client  # noqa: PLC0415

    fake = fake_image_client_factory([_FIVE_CATS])

    app.dependency_overrides[get_image_client] = lambda: fake
    try:
        tc = TestClient(app)
        tc.post(
            "/import/image-template",
            files={"file": ("ballot.jpg", b"fake-image-bytes", "image/jpeg")},
        )
        response = tc.get("/metrics")
        assert "import_category_extractions_total" in response.text
    finally:
        app.dependency_overrides.pop(get_image_client, None)
