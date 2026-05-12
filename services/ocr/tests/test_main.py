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
