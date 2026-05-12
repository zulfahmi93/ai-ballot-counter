"""Prometheus metrics for the OCR service.

Cardinality guardrail (architect verdict, Cycle 2.5 §3): the `election_id` label
is intentionally unbounded. Metrics live in the process registry only; container
restart cycles the label set. UNDI is single-tenant per host this phase
(<100 elections/year expected). Re-evaluate at Phase 5 deploy.

Per-election review-rate ring buffer (_review_buffers, Cycle 2.5 REFACTOR):
  - Module-level dict[str, deque[int]] keyed by election_id.
  - maxlen=100 enforces the sliding window (last 100 calls per election).
  - Values are 0/1 markers; 1 = call needs human review.
  - Buffer is process-resident; container restart resets all state.
  - Deletion is manual (not implemented this phase — cardinality bounded by
    election count, see cardinality guardrail above).
"""

import logging
from collections import deque

from prometheus_client import REGISTRY, Counter, Gauge, Histogram

logger = logging.getLogger(__name__)

# Per-election ring buffer (architect verdict 2e). Module-level state.
# Each value is a deque[int] of 0/1 markers — 1 if the call needs review.
# maxlen=100 enforces the sliding window. Per-election keys; deletion is
# manual (process-resident; container restart resets — see module docstring).
_review_buffers: dict[str, deque[int]] = {}

ocr_review_rate: Gauge = Gauge(
    "ocr_review_rate",
    "Fraction of the last 100 calls per election that need manual review.",
    labelnames=("election_id",),
    registry=REGISTRY,
)

ocr_calls_total: Counter = Counter(
    "ocr_calls_total",
    "Total number of OCR calls",
    labelnames=["election_id", "outcome"],
    registry=REGISTRY,
)

ocr_confidence: Histogram = Histogram(
    "ocr_confidence",
    "Confidence scores for cell extraction",
    labelnames=["election_id"],
    buckets=(0.1, 0.25, 0.5, 0.7, 0.85, 0.95, 1.0),
    registry=REGISTRY,
)

ocr_rosak_count: Counter = Counter(
    "ocr_rosak_count",
    "Total count of spoiled votes (rosak=True cells)",
    labelnames=["election_id"],
    registry=REGISTRY,
)

ocr_duration_seconds: Histogram = Histogram(
    "ocr_duration_seconds",
    "Duration of OCR calls in seconds",
    labelnames=["election_id", "outcome"],
    buckets=(0.25, 0.5, 1.0, 2.0, 5.0, 10.0, 30.0),
    registry=REGISTRY,
)


def _needs_review(cells: list | None) -> int:
    """Return 1 if this call's result needs human review, else 0.

    A call needs review when any cell has confidence<0.7 OR is rosak OR is
    multi_name. Error-path calls (cells is None) always need review.
    """
    if cells is None:
        return 1
    return 1 if any(
        c.confidence < 0.7 or c.rosak or c.multi_name for c in cells
    ) else 0


def _record_call(
    election_id: str,
    outcome: str,
    cells: list | None,
    duration_s: float,
) -> None:
    """Emit per-call OCR metrics. Never raises.

    Args:
        election_id: Election UUID for the label dimension.
        outcome: One of {success, quota_exceeded, network_error, parse_error}
            (matches Cycle 2.4 ErrorResponse.error slugs verbatim).
        cells: Result cells on success; None on error paths.
        duration_s: Wall clock seconds for the call.
    """
    try:
        ocr_calls_total.labels(election_id=election_id, outcome=outcome).inc()
        ocr_duration_seconds.labels(election_id=election_id, outcome=outcome).observe(duration_s)
        if cells is not None:
            for c in cells:
                ocr_confidence.labels(election_id=election_id).observe(c.confidence)
            ocr_rosak_count.labels(election_id=election_id).inc(sum(1 for c in cells if c.rosak))
        buf = _review_buffers.setdefault(election_id, deque(maxlen=100))
        buf.append(_needs_review(cells))
        rate = sum(buf) / len(buf)
        ocr_review_rate.labels(election_id=election_id).set(rate)
    except Exception:
        logger.exception(
            "metric_record_failed",
            extra={"election_id": election_id, "outcome": outcome},
        )
