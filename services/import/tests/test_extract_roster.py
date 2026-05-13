"""Unit tests for extract_roster_from_file pure function."""

import pytest

from extract import extract_roster_from_file


class TestXlsxExtraction:
    """Tests for XLSX file parsing."""

    def test_xlsx_extract_candidates(self, sample_xlsx_bytes: bytes) -> None:
        """Extract candidates from XLSX; check structure and groups."""
        result = extract_roster_from_file(
            sample_xlsx_bytes,
            mime="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        )
        candidates = [c.model_dump() for c in result.candidates]

        assert len(candidates) == 3
        assert all("full_name" in c for c in candidates)
        assert all(isinstance(c.get("groups", []), list) for c in candidates)

    def test_groups_inferred_from_gender_column(self, sample_xlsx_bytes: bytes) -> None:
        """Gender column M/F should map to groups; blanks should yield empty groups."""
        result = extract_roster_from_file(
            sample_xlsx_bytes,
            mime="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        )

        candidates = result.candidates
        # Row 1: Ali, Gender=M → groups should include "M"
        assert candidates[0].full_name == "Ali"
        assert "M" in candidates[0].groups

        # Row 2: Siti, Gender=F → groups should include "F"
        assert candidates[1].full_name == "Siti"
        assert "F" in candidates[1].groups

        # Row 3: Hassan, Gender=M → groups should include "M"
        assert candidates[2].full_name == "Hassan"
        assert "M" in candidates[2].groups

    def test_aliases_extracted(self, sample_xlsx_bytes: bytes) -> None:
        """Semicolon-separated aliases should be split into list."""
        result = extract_roster_from_file(
            sample_xlsx_bytes,
            mime="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        )

        candidates = result.candidates
        # Ali has aliases "Aly;Aliyu" → should split
        assert "Aly" in candidates[0].aliases
        assert "Aliyu" in candidates[0].aliases

        # Siti has blank aliases → empty list
        assert candidates[1].aliases == []

        # Hassan has aliases "Hass" → single-element list
        assert candidates[2].aliases == ["Hass"]


class TestCsvExtraction:
    """Tests for CSV file parsing."""

    def test_csv_extract_with_bom(self, sample_csv_bom_bytes: bytes) -> None:
        """CSV with UTF-8 BOM should parse cleanly; BOM must be stripped."""
        result = extract_roster_from_file(
            sample_csv_bom_bytes,
            mime="text/csv",
        )

        candidates = result.candidates
        assert len(candidates) == 2
        assert candidates[0].full_name == "Ali"
        assert candidates[1].full_name == "Siti"

    def test_csv_groups_inferred(self, sample_csv_bom_bytes: bytes) -> None:
        """CSV with gender column should infer groups."""
        result = extract_roster_from_file(
            sample_csv_bom_bytes,
            mime="text/csv",
        )

        candidates = result.candidates
        assert "M" in candidates[0].groups  # Ali
        assert "F" in candidates[1].groups  # Siti


class TestDuplicateDetection:
    """Tests for duplicate candidate detection."""

    def test_duplicate_detection(self, sample_dupes_xlsx_bytes: bytes) -> None:
        """Rows with same normalized name should appear in duplicates; row_numbers tracked."""
        result = extract_roster_from_file(
            sample_dupes_xlsx_bytes,
            mime="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        )

        duplicates = result.duplicates

        # Should detect 2 dup pairs
        assert len(duplicates) == 2

        # Check that Aishah/aishah (case variant) is detected
        aishah_dup = next(
            (d for d in duplicates if d.normalized_name.lower() == "aishah"), None
        )
        assert aishah_dup is not None
        assert len(aishah_dup.row_numbers) == 2

        # Check that Hassan/HASSAN (case variant) is detected
        hassan_dup = next(
            (d for d in duplicates if d.normalized_name.lower() == "hassan"), None
        )
        assert hassan_dup is not None
        assert len(hassan_dup.row_numbers) == 2

    def test_non_duplicate_not_reported(self, sample_xlsx_bytes: bytes) -> None:
        """Non-duplicate rows should not appear in duplicates."""
        result = extract_roster_from_file(
            sample_xlsx_bytes,
            mime="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        )

        # sample_xlsx_bytes has 3 distinct names; no duplicates expected
        assert len(result.duplicates) == 0


class TestRowNumbers:
    """Tests for row number tracking."""

    def test_row_numbers_tracked(self, sample_xlsx_bytes: bytes) -> None:
        """Each candidate should have row_number set correctly (1-indexed header, 2+ data)."""
        result = extract_roster_from_file(
            sample_xlsx_bytes,
            mime="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        )

        candidates = result.candidates
        # Row 2 (first data row after header)
        assert candidates[0].row_number == 2
        assert candidates[1].row_number == 3
        assert candidates[2].row_number == 4
