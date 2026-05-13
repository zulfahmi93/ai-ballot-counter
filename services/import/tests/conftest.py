"""Shared test fixtures for the import service test suite."""

import csv
import io
from types import SimpleNamespace
from typing import Any

import pytest


# ---------------------------------------------------------------------------
# Cycle 6.3 — FakeGeminiImageClient (moved from test_image_vlm.py)
#
# Kept in conftest.py so both test_image_vlm.py and test_metrics.py can
# access it.  test_image_vlm.py imports it via:
#   from tests.conftest import FakeGeminiImageClient
# (service root is on pythonpath; tests/ has __init__.py → package import).
# ---------------------------------------------------------------------------


class FakeGeminiImageClient:
    """Minimal fake that stands in for a real google.genai.Client.

    The ``models.generate_content`` method pops from a list of canned response
    texts.  Each call returns the next text in the list.

    Contents-shape validation (Cycle 1.3 / 2.2 follow-up obligation)
    ----------------------------------------------------------------
    The real google-genai SDK rejects raw bytes in the ``contents`` list with
    INVALID_ARGUMENT — binary inputs must be wrapped in a ``Part``-like object.
    This fake mirrors that constraint so the class of bug caught in Cycle 1.3's
    post-APPROVED pass fires at unit-test time rather than only at integration
    time.

    A content item is accepted if it:
    * has a ``mime_type`` attribute (Part-like), OR
    * has a ``from_bytes`` attribute (Part factory), OR
    * is a plain ``str`` (prompt text is passed as a string).

    Raw ``bytes`` are rejected with ``TypeError("must be Part-like, not bytes")``.
    """

    class _Models:
        def __init__(self, owner: "FakeGeminiImageClient") -> None:
            self._owner = owner

        def generate_content(
            self,
            model: str,
            contents: list[object],
            config: object = None,
        ) -> SimpleNamespace:
            """Return the next canned response text; validate contents shape."""
            for item in contents:
                if isinstance(item, bytes):
                    raise TypeError(
                        "contents item must be Part-like, not bytes — "
                        "wrap via Part.from_bytes(data=..., mime_type='image/jpeg')"
                    )
                # Accept: str, or any object with mime_type or from_bytes attribute
                # (mirrors real google-genai Part duck-typing)
                if not isinstance(item, str) and not (
                    hasattr(item, "mime_type") or hasattr(item, "from_bytes")
                ):
                    raise TypeError(
                        f"contents item must be str or Part-like, got {type(item)!r}"
                    )

            text = self._owner._responses[self._owner._call_index]
            self._owner._call_index += 1
            return SimpleNamespace(text=text)

    def __init__(self, responses: list[str]) -> None:
        self._responses = list(responses)
        self._call_index = 0
        self.models = FakeGeminiImageClient._Models(self)

    @property
    def call_count(self) -> int:
        """Number of times generate_content has been called."""
        return self._call_index


# ---------------------------------------------------------------------------
# Cycle 6.3 — Prometheus metrics fixtures
# ---------------------------------------------------------------------------


class MetricsCollector:
    """Introspect Prometheus metrics by full public sample name and labels.

    Uses the canonical ``REGISTRY.collect()`` introspection path: Counter
    samples carry the ``_total`` suffix in ``sample.name`` even though the
    family ``name`` is the stripped base form.  Returns ``0.0`` when a sample
    is absent — semantically equivalent to "never incremented".

    Pattern mirrored from services/ocr/tests/conftest.py (Cycle 2.5).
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


@pytest.fixture(autouse=True)
def metrics_collector():
    """Reset import metrics state before AND after each test; yield MetricsCollector.

    Clears ``import_category_extractions_total._metrics`` (labelset → child)
    pre- and post-yield.  This is the prometheus_client 0.21.x uniform reset
    path for Counters — same approach as services/ocr/tests/conftest.py.
    Without this, a test that increments a label leaves residual state for the
    next test because metrics are module-level singletons.
    """
    import metrics as metrics_module

    metrics_module.import_category_extractions_total._metrics.clear()

    yield MetricsCollector()

    metrics_module.import_category_extractions_total._metrics.clear()


@pytest.fixture
def fake_image_client_factory():
    """Return the FakeGeminiImageClient constructor.

    Design choice: FakeGeminiImageClient is defined in conftest.py (this file)
    so both test_image_vlm.py and test_metrics.py can use it without
    duplicating the class or importing across test modules.
    test_image_vlm.py imports it via ``from tests.conftest import FakeGeminiImageClient``.
    """
    return FakeGeminiImageClient

pytest.importorskip("openpyxl")

import openpyxl


def _build_xlsx(rows: list[dict[str, Any]]) -> bytes:
    """Build an in-memory XLSX workbook from a list of row dicts.

    Args:
        rows: List of dicts mapping column headers to cell values.
              First row becomes headers; subsequent rows are data.

    Returns:
        XLSX bytes (no file committed).
    """
    if not rows:
        return b""

    wb = openpyxl.Workbook()
    ws = wb.active

    # Header row from first dict's keys
    headers = list(rows[0].keys())
    for col_idx, header in enumerate(headers, start=1):
        ws.cell(row=1, column=col_idx, value=header)

    # Data rows
    for row_idx, row_dict in enumerate(rows, start=2):
        for col_idx, header in enumerate(headers, start=1):
            value = row_dict.get(header, "")
            ws.cell(row=row_idx, column=col_idx, value=value)

    # Serialize to bytes
    output = io.BytesIO()
    wb.save(output)
    output.seek(0)
    return output.getvalue()


def _build_csv(rows: list[dict[str, Any]], use_bom: bool = False) -> bytes:
    """Build an in-memory CSV from a list of row dicts.

    Args:
        rows: List of dicts mapping column headers to cell values.
        use_bom: If True, prepend UTF-8 BOM.

    Returns:
        CSV bytes.
    """
    if not rows:
        return b""

    output = io.StringIO(newline="")
    headers = list(rows[0].keys())

    writer = csv.writer(output, lineterminator="\n")
    writer.writerow(headers)
    for row_dict in rows:
        writer.writerow([str(row_dict.get(h, "")) for h in headers])

    csv_str = output.getvalue()
    csv_bytes = csv_str.encode("utf-8")

    if use_bom:
        csv_bytes = b"\xef\xbb\xbf" + csv_bytes

    return csv_bytes


@pytest.fixture
def sample_xlsx_bytes() -> bytes:
    """XLSX: 3 rows (Ali/M/Aly;Aliyu, Siti/F/blank, Hassan/M/Hass)."""
    rows = [
        {"Name": "Ali", "Gender": "M", "Aliases": "Aly;Aliyu"},
        {"Name": "Siti", "Gender": "F", "Aliases": ""},
        {"Name": "Hassan", "Gender": "M", "Aliases": "Hass"},
    ]
    return _build_xlsx(rows)


@pytest.fixture
def sample_csv_bom_bytes() -> bytes:
    """CSV with UTF-8 BOM: 2 rows (name,gender,aliases)."""
    rows = [
        {"name": "Ali", "gender": "M", "aliases": "Aly"},
        {"name": "Siti", "gender": "F", "aliases": ""},
    ]
    return _build_csv(rows, use_bom=True)


@pytest.fixture
def sample_dupes_xlsx_bytes() -> bytes:
    """XLSX: 4 rows with 2 dupe pairs (case/diacritic variation)."""
    rows = [
        {"Name": "Aishah", "Gender": "F", "Aliases": ""},
        {"Name": "aishah", "Gender": "F", "Aliases": ""},  # dup of row 1 (case variant)
        {"Name": "Hassan", "Gender": "M", "Aliases": ""},
        {"Name": "HASSAN", "Gender": "M", "Aliases": ""},  # dup of row 3 (case variant)
    ]
    return _build_xlsx(rows)


@pytest.fixture
def sample_no_name_column_xlsx_bytes() -> bytes:
    """XLSX missing a name column (only Gender, Aliases)."""
    rows = [
        {"Gender": "M", "Aliases": "Ali"},
        {"Gender": "F", "Aliases": ""},
    ]
    return _build_xlsx(rows)


def _build_docx(paragraphs: list[str]) -> bytes:
    """Build an in-memory DOCX from a list of paragraph strings.

    Args:
        paragraphs: List of strings; each becomes a paragraph.

    Returns:
        DOCX bytes (no file committed).
    """
    pytest.importorskip("docx")
    from docx import Document

    doc = Document()
    for para_text in paragraphs:
        doc.add_paragraph(para_text)

    output = io.BytesIO()
    doc.save(output)
    output.seek(0)
    return output.getvalue()


def _build_pdf(lines: list[str]) -> bytes:
    """Build an in-memory PDF from a list of text lines.

    Args:
        lines: List of strings; each becomes a separate line in the PDF.

    Returns:
        PDF bytes (no file committed).
    """
    pytest.importorskip("reportlab")
    from reportlab.pdfgen import canvas
    from reportlab.lib.pagesizes import letter

    output = io.BytesIO()
    c = canvas.Canvas(output, pagesize=letter)
    y_position = 750  # Start from top of page

    for line in lines:
        c.drawString(50, y_position, line)
        y_position -= 20

    c.save()
    output.seek(0)
    return output.getvalue()


@pytest.fixture
def sample_template_docx_bytes() -> bytes:
    """DOCX template: 3 categories including group hint and unrestricted."""
    paragraphs = [
        "Ketua Kelas (Lelaki)",
        "Wakil Ketua Kelas",
        "President",
    ]
    return _build_docx(paragraphs)


@pytest.fixture
def sample_template_pdf_bytes() -> bytes:
    """PDF template: 2 categories with mixed group hints."""
    lines = [
        "Ketua Kelas (Lelaki)",
        "President",
    ]
    return _build_pdf(lines)


@pytest.fixture
def sample_group_hint_docx_bytes() -> bytes:
    """DOCX template: single line with group hint."""
    return _build_docx(["Ketua Kelas (Lelaki)"])


@pytest.fixture
def sample_no_group_hint_docx_bytes() -> bytes:
    """DOCX template: single line without group hint."""
    return _build_docx(["President"])
