"""Tests for OCR service Prometheus metrics (Cycle 2.5).

Pins that metrics are emitted with correct labels, observation counts, and
bucket boundaries.  Lookups use the canonical ``REGISTRY.collect()`` path:
Counter samples carry the ``_total`` suffix in ``sample.name`` even though
the family ``name`` is the stripped base form, so tests pass the full
public sample name.
"""


_VALID_PAYLOAD = {
    "image_url": "http://x.com/b.jpg",
    "election_id": "uuid",
    "categories": [{"id": "c1", "title": "Cat A", "required_group": None}],
    "ballot_values": [{"id": "v1", "full_name": "Alice", "aliases": []}],
}


def test_ocr_emits_calls_total_on_success(client, metrics_collector):
    """POST /ocr success path emits ocr_calls_total counter with outcome='success'."""
    client.post("/ocr", json=_VALID_PAYLOAD)
    value = metrics_collector.get_counter_value(
        "ocr_calls_total", {"election_id": "uuid", "outcome": "success"}
    )
    assert value == 1


def test_ocr_emits_calls_total_quota_outcome_on_503(client_quota, metrics_collector):
    """POST /ocr quota path emits ocr_calls_total with outcome='quota_exceeded'."""
    client_quota.post("/ocr", json=_VALID_PAYLOAD)
    value = metrics_collector.get_counter_value(
        "ocr_calls_total", {"election_id": "uuid", "outcome": "quota_exceeded"}
    )
    assert value == 1


def test_ocr_emits_calls_total_network_outcome_on_502(client_network, metrics_collector):
    """POST /ocr network error path emits ocr_calls_total with outcome='network_error'."""
    client_network.post("/ocr", json=_VALID_PAYLOAD)
    value = metrics_collector.get_counter_value(
        "ocr_calls_total", {"election_id": "uuid", "outcome": "network_error"}
    )
    assert value == 1


def test_ocr_emits_calls_total_parse_outcome_on_500(client_parse_error, metrics_collector):
    """POST /ocr parse error path emits ocr_calls_total with outcome='parse_error'."""
    client_parse_error.post("/ocr", json=_VALID_PAYLOAD)
    value = metrics_collector.get_counter_value(
        "ocr_calls_total", {"election_id": "uuid", "outcome": "parse_error"}
    )
    assert value == 1


def test_ocr_emits_confidence_histogram_on_success(client, metrics_collector):
    """POST /ocr success path observes ocr_confidence histogram once per cell."""
    client.post("/ocr", json=_VALID_PAYLOAD)
    count = metrics_collector.get_histogram_count(
        "ocr_confidence", {"election_id": "uuid"}
    )
    assert count == 1


def test_ocr_emits_rosak_count_zero_when_no_rosak(client, metrics_collector):
    """POST /ocr increments ocr_rosak_count by sum of rosak flags (zero in this fixture).

    The fixture cell has ``rosak=False`` so the Counter is incremented by 0 —
    which still materialises the child (the sample exists with value 0.0).
    The Counter's public sample name is ``ocr_rosak_count_total``.
    """
    client.post("/ocr", json=_VALID_PAYLOAD)
    value = metrics_collector.get_counter_value(
        "ocr_rosak_count_total", {"election_id": "uuid"}
    )
    assert value == 0


def test_duration_histogram_observed_on_success(client, metrics_collector):
    """POST /ocr success path observes ocr_duration_seconds with outcome='success'."""
    client.post("/ocr", json=_VALID_PAYLOAD)
    count = metrics_collector.get_histogram_count(
        "ocr_duration_seconds", {"election_id": "uuid", "outcome": "success"}
    )
    duration_sum = metrics_collector.get_histogram_sum(
        "ocr_duration_seconds", {"election_id": "uuid", "outcome": "success"}
    )
    assert count == 1
    assert duration_sum > 0


def test_duration_histogram_observed_on_quota_error(client_quota, metrics_collector):
    """POST /ocr quota error path observes ocr_duration_seconds with outcome='quota_exceeded'."""
    r = client_quota.post("/ocr", json=_VALID_PAYLOAD)
    assert r.status_code == 503
    count = metrics_collector.get_histogram_count(
        "ocr_duration_seconds", {"election_id": "uuid", "outcome": "quota_exceeded"}
    )
    assert count == 1


def test_duration_histogram_observed_on_network_error(client_network, metrics_collector):
    """POST /ocr network error path observes ocr_duration_seconds with outcome='network_error'."""
    r = client_network.post("/ocr", json=_VALID_PAYLOAD)
    assert r.status_code == 502
    count = metrics_collector.get_histogram_count(
        "ocr_duration_seconds", {"election_id": "uuid", "outcome": "network_error"}
    )
    assert count == 1


def test_duration_histogram_observed_on_parse_error(client_parse_error, metrics_collector):
    """POST /ocr parse error path observes ocr_duration_seconds with outcome='parse_error'."""
    r = client_parse_error.post("/ocr", json=_VALID_PAYLOAD)
    assert r.status_code == 500
    count = metrics_collector.get_histogram_count(
        "ocr_duration_seconds", {"election_id": "uuid", "outcome": "parse_error"}
    )
    assert count == 1


def test_confidence_buckets_match_locked_spec(client, metrics_collector):
    """ocr_confidence buckets match architect-locked spec (0.1..1.0 + +Inf).

    Bucket boundaries are only materialised once a child labelset exists, so
    drive one observation via the success path before reading boundaries.
    """
    client.post("/ocr", json=_VALID_PAYLOAD)
    buckets = metrics_collector.get_histogram_buckets("ocr_confidence")
    assert buckets == (0.1, 0.25, 0.5, 0.7, 0.85, 0.95, 1.0, float("inf"))


def test_duration_buckets_match_locked_spec(client, metrics_collector):
    """ocr_duration_seconds buckets match architect-locked spec (0.25..30.0 + +Inf).

    Bucket boundaries are only materialised once a child labelset exists, so
    drive one observation via the success path before reading boundaries.
    """
    client.post("/ocr", json=_VALID_PAYLOAD)
    buckets = metrics_collector.get_histogram_buckets("ocr_duration_seconds")
    assert buckets == (0.25, 0.5, 1.0, 2.0, 5.0, 10.0, 30.0, float("inf"))


# ---------------------------------------------------------------------------
# Cycle 2.5 REFACTOR — /metrics endpoint + ocr_review_rate gauge
# ---------------------------------------------------------------------------


def test_metrics_endpoint_returns_prometheus_format(client, metrics_collector):
    """GET /metrics returns HTTP 200 with Prometheus text exposition Content-Type.

    The Content-Type is architect-locked: text/plain; version=0.0.4; charset=utf-8.
    The response body must contain the ocr_calls_total metric name to confirm
    that prometheus_client exposition is wired — not a stub response.
    """
    r = client.get("/metrics")
    assert r.status_code == 200
    assert r.headers["content-type"].startswith("text/plain; version=0.0.4; charset=utf-8")
    assert "ocr_calls_total" in r.text


def test_metrics_endpoint_includes_ocr_metric_names_after_call(client, metrics_collector):
    """GET /metrics after a POST /ocr includes all locked metric family names.

    A POST first materialises the labelsets so the families appear in the
    exposition output. Checks family-name substrings (not full sample names)
    because prometheus_client renders names like ocr_confidence_bucket etc.
    """
    client.post("/ocr", json=_VALID_PAYLOAD)
    r = client.get("/metrics")
    assert r.status_code == 200
    body = r.text
    assert "ocr_calls_total" in body
    assert "ocr_confidence" in body
    assert "ocr_rosak_count_total" in body
    assert "ocr_duration_seconds" in body
    assert "ocr_review_rate" in body


def test_review_rate_zero_when_no_review_needed(client, metrics_collector):
    """ocr_review_rate is 0.0 when all cells have confidence>=0.7, rosak=False, multi_name=False.

    The canned fake returns confidence=0.92, rosak=False, multi_name=False — no
    cell triggers the needs-review predicate, so the ring buffer records 0 and
    the gauge is set to 0.0.
    """
    client.post("/ocr", json=_VALID_PAYLOAD)
    value = metrics_collector.get_gauge_value("ocr_review_rate", {"election_id": "uuid"})
    assert value == 0.0


def test_review_rate_one_on_error_path(client_quota, metrics_collector):
    """ocr_review_rate is 1.0 after a single error-path call.

    Error-path calls (cells is None) always count as needs-review=1. With one
    call in the ring buffer [1], rate = 1/1 = 1.0.
    """
    client_quota.post("/ocr", json=_VALID_PAYLOAD)
    value = metrics_collector.get_gauge_value("ocr_review_rate", {"election_id": "uuid"})
    assert value == 1.0
