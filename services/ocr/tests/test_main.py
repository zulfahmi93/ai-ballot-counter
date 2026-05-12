"""Tests for the FastAPI POST /ocr endpoint (Cycle 2.3 RED phase + REFACTOR)."""


def test_post_ocr_valid_returns_200_with_cells(client, fake_genai_extract):
    """Pins that POST /ocr accepts image_url, election_id, categories, ballot_values and returns 200 + cells."""
    r = client.post(
        "/ocr",
        json={
            "image_url": "http://x.com/b.jpg",
            "election_id": "uuid",
            "categories": [{"id": "c1", "title": "Cat A", "required_group": None}],
            "ballot_values": [{"id": "v1", "full_name": "Alice", "aliases": []}],
        },
    )
    assert r.status_code == 200
    assert "cells" in r.json()
    assert len(r.json()["cells"]) == 1
    assert r.json()["cells"][0]["matched_value_id"] == "v1"


def test_post_ocr_missing_required_field_returns_422(client):
    """Pins that POST /ocr validates required fields and returns 422 on omission."""
    r = client.post("/ocr", json={"image_url": "http://x.com/b.jpg"})
    assert r.status_code == 422
    assert "detail" in r.json()


def test_route_uses_di_injected_client(client, fake_genai_extract):
    """Pins that the route resolves GeminiOCRClient via Depends, not a module singleton."""
    r = client.post(
        "/ocr",
        json={
            "image_url": "http://x.com/b.jpg",
            "election_id": "uuid",
            "categories": [{"id": "c1", "title": "Cat A", "required_group": None}],
            "ballot_values": [{"id": "v1", "full_name": "Alice", "aliases": []}],
        },
    )
    assert r.status_code == 200
    assert fake_genai_extract.models._call_count == 1


_VALID_PAYLOAD = {
    "image_url": "http://x.com/b.jpg",
    "election_id": "uuid",
    "categories": [{"id": "c1", "title": "Cat A", "required_group": None}],
    "ballot_values": [{"id": "v1", "full_name": "Alice", "aliases": []}],
}


def test_post_ocr_echoes_inbound_x_request_id(client, fake_genai_extract):
    """Pins that the response echoes the X-Request-ID header supplied by the caller."""
    r = client.post("/ocr", json=_VALID_PAYLOAD, headers={"X-Request-ID": "req-abc-123"})
    assert r.status_code == 200
    assert r.headers["X-Request-ID"] == "req-abc-123"


def test_post_ocr_generates_x_request_id_when_absent(client, fake_genai_extract):
    """Pins that the response carries a generated X-Request-ID when the caller omits it."""
    r = client.post("/ocr", json=_VALID_PAYLOAD)
    assert r.status_code == 200
    generated = r.headers.get("X-Request-ID")
    assert generated is not None
    assert len(generated) >= 16


def test_quota_exceeded_returns_503_with_retry_after(client_quota):
    """Pins that OcrQuotaError maps to 503 + Retry-After header with expected body."""
    r = client_quota.post("/ocr", json=_VALID_PAYLOAD)
    assert r.status_code == 503
    assert r.headers.get("Retry-After") == "60"
    body = r.json()
    assert body == {"error": "quota_exceeded", "retry_after": 60}


def test_network_error_returns_502(client_network):
    """Pins that OcrNetworkError maps to 502 with expected error body."""
    r = client_network.post("/ocr", json=_VALID_PAYLOAD)
    assert r.status_code == 502
    body = r.json()
    assert body == {"error": "network_error", "retry_after": None}
    assert "Retry-After" not in r.headers


def test_parse_error_returns_500(client_parse_error):
    """Pins that OcrParseError maps to 500 with expected error body."""
    r = client_parse_error.post("/ocr", json=_VALID_PAYLOAD)
    assert r.status_code == 500
    body = r.json()
    assert body == {"error": "parse_error", "retry_after": None}
    assert "Retry-After" not in r.headers


def test_error_response_shape_consistent_across_statuses(
    client_quota, client_network, client_parse_error
):
    """Pins that 503/502/500 bodies share the exact same key set: error + retry_after."""
    r_quota = client_quota.post("/ocr", json=_VALID_PAYLOAD)
    r_network = client_network.post("/ocr", json=_VALID_PAYLOAD)
    r_parse = client_parse_error.post("/ocr", json=_VALID_PAYLOAD)
    expected_keys = {"error", "retry_after"}
    assert set(r_quota.json().keys()) == expected_keys
    assert set(r_network.json().keys()) == expected_keys
    assert set(r_parse.json().keys()) == expected_keys
