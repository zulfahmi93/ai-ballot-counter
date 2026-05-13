"""Roster extraction logic for XLSX and CSV import files."""

from __future__ import annotations

import csv
import io
from collections import defaultdict
from io import BytesIO
from typing import Iterator

import openpyxl

from models import Duplicate, ImportedCandidate, RosterImportResult
from normalize import normalize_name

# Column header sets — case-insensitive matching; cell values become free-text tags verbatim.
GROUP_COLUMN_HEADERS: frozenset[str] = frozenset(
    {"gender", "jantina", "sex", "kategori", "category", "group", "kumpulan"}
)
NAME_HEADERS: frozenset[str] = frozenset({"name", "nama", "full_name", "fullname"})
ALIAS_HEADERS: frozenset[str] = frozenset(
    {"aliases", "alias", "alternate_names", "nama_lain"}
)

_XLSX_MIMES: frozenset[str] = frozenset(
    {
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/vnd.ms-excel",
    }
)
_CSV_MIMES: frozenset[str] = frozenset({"text/csv", "application/csv"})
_XLSX_EXTENSIONS: frozenset[str] = frozenset({".xlsx", ".xls"})
_CSV_EXTENSIONS: frozenset[str] = frozenset({".csv"})


class UnsupportedMimeError(Exception):
    """Raised when the uploaded file's MIME type is not XLSX or CSV."""

    def __init__(self, mime: str) -> None:
        super().__init__(mime)
        self.mime = mime


class MissingNameColumnError(Exception):
    """Raised when no column matching NAME_HEADERS is found in the file."""

    def __init__(self, headers_seen: list[str]) -> None:
        super().__init__(headers_seen)
        self.headers_seen = headers_seen


def _find_header(headers: list[str], candidates: frozenset[str]) -> str | None:
    """Return the original-case header matching any candidate (case-insensitive, trimmed), or None if none match."""
    for h in headers:
        if h.strip().lower() in candidates:
            return h
    return None


def _split_groups(cell_value: str) -> list[str]:
    """Normalize and split a group cell into individual tags."""
    # Split on comma or semicolon, strip + upper, drop empties
    tags: list[str] = []
    for part in cell_value.replace(";", ",").split(","):
        tag = part.strip().upper()
        if tag:
            tags.append(tag)
    return tags


def _split_aliases(cell_value: str) -> list[str]:
    """Split a semicolon-separated alias cell into individual alias strings."""
    return [a.strip() for a in cell_value.split(";") if a.strip()]


def _build_result(rows: Iterator[tuple[int, dict[str, str]]]) -> RosterImportResult:
    """Convert an iterable of (row_number, row_dict) into a RosterImportResult."""
    name_col: str | None = None
    alias_col: str | None = None
    group_cols: list[str] = []

    # Collect all rows first so we can inspect headers
    all_rows: list[tuple[int, dict[str, str]]] = list(rows)

    if not all_rows:
        return RosterImportResult(candidates=[], duplicates=[], errors=[])

    first_row_dict = all_rows[0][1]
    headers = list(first_row_dict.keys())

    name_col = _find_header(headers, NAME_HEADERS)
    if name_col is None:
        raise MissingNameColumnError(headers_seen=headers)

    alias_col = _find_header(headers, ALIAS_HEADERS)
    group_cols = [h for h in headers if h.strip().lower() in GROUP_COLUMN_HEADERS]

    candidates: list[ImportedCandidate] = []
    norm_to_rows: dict[str, list[int]] = defaultdict(list)

    for row_number, row in all_rows:
        raw_name = str(row.get(name_col, "") or "").strip()
        if not raw_name:
            continue

        aliases: list[str] = []
        if alias_col:
            aliases = _split_aliases(str(row.get(alias_col, "") or ""))

        groups: list[str] = []
        for gc in group_cols:
            groups.extend(_split_groups(str(row.get(gc, "") or "")))

        candidate = ImportedCandidate(
            full_name=raw_name,
            aliases=aliases,
            groups=groups,
            row_number=row_number,
        )
        candidates.append(candidate)
        norm_to_rows[normalize_name(raw_name)].append(row_number)

    duplicates: list[Duplicate] = [
        Duplicate(normalized_name=norm, row_numbers=rows_list)
        for norm, rows_list in norm_to_rows.items()
        if len(rows_list) >= 2
    ]

    return RosterImportResult(candidates=candidates, duplicates=duplicates, errors=[])


def _xlsx_rows(data: bytes) -> Iterator[tuple[int, dict[str, str]]]:
    """Yield (row_number, row_dict) pairs from XLSX bytes.

    Header row = row 1; first data row = row 2.
    """
    wb = openpyxl.load_workbook(BytesIO(data), read_only=True, data_only=True)
    ws = wb.active
    headers: list[str] = []

    for excel_row_idx, row in enumerate(ws.iter_rows(values_only=True), start=1):
        values = [str(cell) if cell is not None else "" for cell in row]
        if excel_row_idx == 1:
            headers = values
            continue
        row_dict = dict(zip(headers, values))
        yield excel_row_idx, row_dict

    wb.close()


def _csv_rows(data: bytes) -> Iterator[tuple[int, dict[str, str]]]:
    """Yield (row_number, row_dict) pairs from CSV bytes.

    Decodes with utf-8-sig to handle BOM. Header row = row 1; first data row = row 2.
    """
    text = data.decode("utf-8-sig")
    reader = csv.DictReader(io.StringIO(text))
    for csv_row_idx, row in enumerate(reader, start=2):
        yield csv_row_idx, dict(row)


def extract_roster_from_file(
    data: bytes,
    mime: str,
    filename: str | None = None,
) -> RosterImportResult:
    """Parse an XLSX or CSV file and return a RosterImportResult.

    Args:
        data: Raw file bytes.
        mime: Content-Type reported by the client.
        filename: Optional filename used as fallback when mime is generic.

    Returns:
        RosterImportResult with candidates, duplicates, and errors.

    Raises:
        UnsupportedMimeError: When the file type cannot be determined.
        MissingNameColumnError: When no name column is found in the headers.
    """
    # Determine route via mime; fall back to filename extension
    effective_mime = mime.strip().lower().split(";")[0].strip()

    is_xlsx = effective_mime in _XLSX_MIMES
    is_csv = effective_mime in _CSV_MIMES

    if not is_xlsx and not is_csv and filename:
        ext = "." + filename.rsplit(".", 1)[-1].lower() if "." in filename else ""
        if ext in _XLSX_EXTENSIONS:
            is_xlsx = True
        elif ext in _CSV_EXTENSIONS:
            is_csv = True

    if is_xlsx:
        try:
            return _build_result(_xlsx_rows(data))
        except (UnsupportedMimeError, MissingNameColumnError):
            raise
        except UnicodeDecodeError:
            return RosterImportResult(candidates=[], duplicates=[], errors=["encoding"])

    if is_csv:
        try:
            return _build_result(_csv_rows(data))
        except (UnsupportedMimeError, MissingNameColumnError):
            raise
        except UnicodeDecodeError:
            return RosterImportResult(candidates=[], duplicates=[], errors=["encoding"])

    raise UnsupportedMimeError(mime=mime)
