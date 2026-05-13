"""Category extraction logic for Word (DOCX) and PDF template import files."""

from __future__ import annotations

import io
import re
from pathlib import PurePosixPath

from extract import UnsupportedMimeError
from models import ImportedCategory, TemplateImportResult

_DOCX_MIMES: frozenset[str] = frozenset(
    {
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/msword",
    }
)
_PDF_MIMES: frozenset[str] = frozenset({"application/pdf"})
_DOCX_EXTENSIONS: frozenset[str] = frozenset({".docx", ".doc"})
_PDF_EXTENSIONS: frozenset[str] = frozenset({".pdf"})

# Matches a trailing parenthesised suffix: "Title (Group)".
# Capture group 1 = everything before the last '(' (title), group 2 = content inside.
_GROUP_HINT_RE: re.Pattern[str] = re.compile(
    r"^(.+?)\s*\(([^)]+)\)\s*$"
)


def _parse_line(line: str, row_number: int | None) -> ImportedCategory | None:
    """Parse a single text line into an ImportedCategory, or None if blank."""
    text = line.strip()
    if not text:
        return None

    match = _GROUP_HINT_RE.match(text)
    if match:
        title = match.group(1).strip()
        group_value = match.group(2).strip()
        # Empty parens "()" → required_group stays None
        required_group: str | None = group_value if group_value else None
        return ImportedCategory(title=title, required_group=required_group, row_number=row_number)

    return ImportedCategory(title=text, required_group=None, row_number=row_number)


def _extract_from_docx(data: bytes) -> TemplateImportResult:
    """Parse DOCX bytes and return a TemplateImportResult."""
    from docx import Document  # type: ignore[import-untyped]

    doc = Document(io.BytesIO(data))
    seen: set[str] = set()
    categories: list[ImportedCategory] = []
    row_counter = 0

    def _add(text: str) -> None:
        nonlocal row_counter
        stripped = text.strip()
        if not stripped or stripped in seen:
            return
        seen.add(stripped)
        row_counter += 1
        cat = _parse_line(stripped, row_number=row_counter)
        if cat is not None:
            categories.append(cat)

    for para in doc.paragraphs:
        _add(para.text)

    for table in doc.tables:
        for row in table.rows:
            for cell in row.cells:
                _add(cell.text)

    return TemplateImportResult(categories=categories, errors=[])


def _extract_from_pdf(data: bytes) -> TemplateImportResult:
    """Parse PDF bytes and return a TemplateImportResult."""
    import pdfplumber  # type: ignore[import-untyped]

    categories: list[ImportedCategory] = []
    row_counter = 0

    with pdfplumber.open(io.BytesIO(data)) as pdf:
        for page in pdf.pages:
            page_text = page.extract_text() or ""
            for line in page_text.splitlines():
                stripped = line.strip()
                if not stripped:
                    continue
                row_counter += 1
                cat = _parse_line(stripped, row_number=row_counter)
                if cat is not None:
                    categories.append(cat)

    return TemplateImportResult(categories=categories, errors=[])


def extract_categories_from_file(
    data: bytes,
    mime: str,
    filename: str | None = None,
) -> TemplateImportResult:
    """Parse a DOCX or PDF file and return a TemplateImportResult.

    Args:
        data: Raw file bytes.
        mime: Content-Type reported by the client.
        filename: Optional filename used as extension fallback when mime is generic.

    Returns:
        TemplateImportResult with categories and errors.

    Raises:
        UnsupportedMimeError: When the file type cannot be determined as DOCX or PDF.
    """
    effective_mime = mime.strip().lower().split(";")[0].strip()

    is_docx = effective_mime in _DOCX_MIMES
    is_pdf = effective_mime in _PDF_MIMES

    if not is_docx and not is_pdf and filename:
        ext = PurePosixPath(filename).suffix.lower()
        if ext in _DOCX_EXTENSIONS:
            is_docx = True
        elif ext in _PDF_EXTENSIONS:
            is_pdf = True

    if is_docx:
        return _extract_from_docx(data)

    if is_pdf:
        return _extract_from_pdf(data)

    raise UnsupportedMimeError(mime=mime)
