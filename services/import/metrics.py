"""Prometheus metrics for the UNDI Import Service.

Metric name + label set (Cycle 6.3, locked by llm-architect verdict):

    import_category_extractions_total — Counter
        labels: {outcome="success"|"partial"|"parse_error"|"parse_retry_success"}

Outcome semantics:
  success              — first attempt returned >= 3 categories (no retry needed).
  partial              — first attempt returned categories BUT len(filtered) < 3.
  parse_retry_success  — first attempt raised VlmParseError; second succeeded.
                         Wins over "partial" when both apply: increment ONE label
                         per call.  If the retry result has < 3 categories both
                         parse_retry_success AND partial are logically true, but
                         only parse_retry_success is recorded — the retry signal
                         is the more operationally significant fact.
  parse_error          — both attempts raised VlmParseError; error propagates.

Emission is wrapped in try/except so metric failures never break HTTP responses.
Precedent: services/ocr/metrics.py (Cycle 2.5).

No election_id label this cycle — VLM extraction happens pre-election (onboarding),
not against a specific election.  Cardinality is bounded at 4 outcomes.
Re-evaluate when Cycle 6.4 wires the UI.
"""

import logging

from prometheus_client import REGISTRY, Counter

logger = logging.getLogger(__name__)

import_category_extractions_total: Counter = Counter(
    "import_category_extractions_total",
    "VLM category extraction outcomes by result class.",
    labelnames=["outcome"],
    registry=REGISTRY,
)


def _record_extraction(outcome: str) -> None:
    """Emit one increment to import_category_extractions_total. Never raises.

    Args:
        outcome: One of {success, partial, parse_error, parse_retry_success}.
    """
    try:
        import_category_extractions_total.labels(outcome=outcome).inc()
    except Exception:
        logger.exception("metric_record_failed", extra={"outcome": outcome})
