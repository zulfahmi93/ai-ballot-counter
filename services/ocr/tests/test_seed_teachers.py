"""Unit tests for CLI helpers in services/ocr/scripts/seed_teachers.py."""

import json
import os
import tempfile

import pytest

from gemini_client import GeminiOCRClient
from models import CandidateExtraction
from scripts.seed_teachers import (
    extract_teachers_from_image,
    merge_and_dedup,
    normalize_name,
)


# ---------------------------------------------------------------------------
# extract_teachers_from_image
# ---------------------------------------------------------------------------


class TestExtractTeachersFromImage:
    def test_returns_at_least_six_candidates(
        self, fake_gemini_client_two_images: object
    ) -> None:
        """extract_teachers_from_image returns ≥6 candidates using the fake client."""
        ocr_client = GeminiOCRClient(fake_gemini_client_two_images)

        # Write a tiny temp JPEG so the function can open the path
        with tempfile.NamedTemporaryFile(suffix=".jpeg", delete=False) as f:
            f.write(b"\xff\xd8\xff\xe0" + b"\x00" * 20)  # minimal JPEG header bytes
            tmp_path = f.name

        try:
            result = extract_teachers_from_image(tmp_path, ocr_client)
        finally:
            os.unlink(tmp_path)

        assert len(result) >= 6

    def test_returns_list_of_candidate_extraction(
        self, fake_gemini_client_two_images: object
    ) -> None:
        ocr_client = GeminiOCRClient(fake_gemini_client_two_images)

        with tempfile.NamedTemporaryFile(suffix=".jpeg", delete=False) as f:
            f.write(b"\xff\xd8\xff\xe0" + b"\x00" * 20)
            tmp_path = f.name

        try:
            result = extract_teachers_from_image(tmp_path, ocr_client)
        finally:
            os.unlink(tmp_path)

        assert all(isinstance(c, CandidateExtraction) for c in result)

    def test_all_groups_are_list(self, fake_gemini_client_two_images: object) -> None:
        ocr_client = GeminiOCRClient(fake_gemini_client_two_images)

        with tempfile.NamedTemporaryFile(suffix=".jpeg", delete=False) as f:
            f.write(b"\xff\xd8\xff\xe0" + b"\x00" * 20)
            tmp_path = f.name

        try:
            result = extract_teachers_from_image(tmp_path, ocr_client)
        finally:
            os.unlink(tmp_path)

        assert all(isinstance(c.groups, list) for c in result)


# ---------------------------------------------------------------------------
# merge_and_dedup
# ---------------------------------------------------------------------------


class TestMergeAndDedup:
    def _make_roster(
        self, names_groups: list[tuple[str, list[str]]]
    ) -> list[CandidateExtraction]:
        return [
            CandidateExtraction(full_name=name, groups=groups)
            for name, groups in names_groups
        ]

    def test_dedup_removes_exact_name_duplicate(self) -> None:
        roster_a = self._make_roster([
            ("Ahmad Zulkifli", ["M"]),
            ("Siti Aminah", ["F"]),
        ])
        roster_b = self._make_roster([
            ("Ahmad Zulkifli", ["M"]),  # same name → should be deduped
            ("Zuraidah Md Nor", ["F"]),
        ])
        merged = merge_and_dedup([roster_a, roster_b])
        normalised_keys = [normalize_name(c.full_name) for c in merged]
        assert len(normalised_keys) == len(set(normalised_keys)), (
            "Merged result must not contain duplicate normalised keys"
        )

    def test_dedup_removes_case_variant_duplicate(self) -> None:
        roster_a = self._make_roster([("Ahmad Zulkifli", ["M"])])
        roster_b = self._make_roster([("ahmad zulkifli", ["M"])])  # lowercase variant
        merged = merge_and_dedup([roster_a, roster_b])
        assert len(merged) == 1

    def test_preserves_first_seen_order(self) -> None:
        roster_a = self._make_roster([
            ("Ahmad Zulkifli", ["M"]),
            ("Siti Aminah", ["F"]),
        ])
        roster_b = self._make_roster([
            ("Zuraidah Md Nor", ["F"]),
        ])
        merged = merge_and_dedup([roster_a, roster_b])
        names = [c.full_name for c in merged]
        # Ahmad Zulkifli and Siti Aminah appear first (from roster_a)
        assert names.index("Ahmad Zulkifli") < names.index("Zuraidah Md Nor")
        assert names.index("Siti Aminah") < names.index("Zuraidah Md Nor")

    def test_all_groups_are_list_in_merged_output(self) -> None:
        roster_a = self._make_roster([("Farah Nadia", [])])
        roster_b = self._make_roster([("Khairul Nizam", ["M"])])
        merged = merge_and_dedup([roster_a, roster_b])
        assert all(isinstance(c.groups, list) for c in merged)

    def test_empty_rosters_returns_empty(self) -> None:
        assert merge_and_dedup([]) == []

    def test_single_roster_returns_all(self) -> None:
        roster = self._make_roster([("Alice", ["M"]), ("Bob", ["F"])])
        merged = merge_and_dedup([roster])
        assert len(merged) == 2

    def test_two_images_full_cycle(
        self, fake_gemini_client_two_images: object
    ) -> None:
        """Integration-style unit test: two fake images → merge → unique keys."""
        ocr_client = GeminiOCRClient(fake_gemini_client_two_images)

        with tempfile.NamedTemporaryFile(suffix=".jpeg", delete=False) as f1:
            f1.write(b"\xff\xd8\xff\xe0" + b"\x00" * 20)
            path1 = f1.name

        with tempfile.NamedTemporaryFile(suffix=".jpeg", delete=False) as f2:
            f2.write(b"\xff\xd8\xff\xe0" + b"\x00" * 30)
            path2 = f2.name

        try:
            roster1 = extract_teachers_from_image(path1, ocr_client)
            roster2 = extract_teachers_from_image(path2, ocr_client)
            merged = merge_and_dedup([roster1, roster2])
        finally:
            os.unlink(path1)
            os.unlink(path2)

        keys = [normalize_name(c.full_name) for c in merged]
        assert len(keys) == len(set(keys)), "merge_and_dedup must yield unique normalised keys"
        # Both rosters contribute candidates; Ahmad Zulkifli is shared → one entry
        assert len(merged) == len(roster1) + len(roster2) - 1


# ---------------------------------------------------------------------------
# main() — CLI smoke test
# ---------------------------------------------------------------------------


class TestMainCLI:
    def test_main_returns_int(self, fake_gemini_client_two_images: object) -> None:
        """main() must return an integer exit code."""
        from scripts.seed_teachers import main

        with tempfile.NamedTemporaryFile(suffix=".jpeg", delete=False) as f:
            f.write(b"\xff\xd8\xff\xe0" + b"\x00" * 20)
            tmp_path = f.name

        try:
            # Passing a single image path; main() must not crash
            exit_code = main([tmp_path])
        finally:
            os.unlink(tmp_path)

        assert isinstance(exit_code, int)
