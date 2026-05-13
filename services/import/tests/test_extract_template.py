"""Unit tests for extract_categories_from_file pure function (Cycle 6.2 RED)."""

from __future__ import annotations

import pytest

from template import extract_categories_from_file
from models import TemplateImportResult, ImportedCategory


class TestDocxExtraction:
    """Tests for DOCX template extraction."""

    def test_docx_extract_categories(self, sample_template_docx_bytes: bytes) -> None:
        """Extract categories from DOCX; check structure."""
        result = extract_categories_from_file(
            sample_template_docx_bytes,
            mime="application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            filename="sample.docx",
        )
        assert isinstance(result, TemplateImportResult)
        assert len(result.categories) >= 1
        assert all(hasattr(c, "title") for c in result.categories)
        assert all(hasattr(c, "required_group") for c in result.categories)

    def test_group_hint_in_parentheses_parsed(
        self, sample_group_hint_docx_bytes: bytes
    ) -> None:
        """Parse group hint from parentheses suffix: 'Ketua Kelas (Lelaki)' → title, required_group."""
        result = extract_categories_from_file(
            sample_group_hint_docx_bytes,
            mime="application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            filename="group_hint.docx",
        )
        assert len(result.categories) == 1
        cat = result.categories[0]
        assert cat.title == "Ketua Kelas"
        assert cat.required_group == "Lelaki"

    def test_no_group_hint_defaults_null(
        self, sample_no_group_hint_docx_bytes: bytes
    ) -> None:
        """No parentheses suffix → required_group is None."""
        result = extract_categories_from_file(
            sample_no_group_hint_docx_bytes,
            mime="application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            filename="no_hint.docx",
        )
        assert len(result.categories) == 1
        cat = result.categories[0]
        assert cat.title == "President"
        assert cat.required_group is None


class TestPdfExtraction:
    """Tests for PDF template extraction (pdfplumber fallback)."""

    def test_pdf_extract_categories_fallback(self, sample_template_pdf_bytes: bytes) -> None:
        """Extract categories from PDF via pdfplumber fallback."""
        result = extract_categories_from_file(
            sample_template_pdf_bytes,
            mime="application/pdf",
            filename="sample.pdf",
        )
        assert isinstance(result, TemplateImportResult)
        assert len(result.categories) >= 1
        assert all(hasattr(c, "title") for c in result.categories)
