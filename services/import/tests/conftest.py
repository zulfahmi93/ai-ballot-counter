"""Shared test fixtures for the import service test suite."""

import csv
import io
from typing import Any

import pytest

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
