"""Tests for Pydantic models in services/ocr/models.py."""

import pytest
from pydantic import ValidationError

from models import CandidateExtraction, RosterExtraction


class TestCandidateExtraction:
    def test_accepts_full_name_and_groups(self) -> None:
        c = CandidateExtraction(full_name="Ahmad Zulkifli", groups=["M"])
        assert c.full_name == "Ahmad Zulkifli"
        assert c.groups == ["M"]

    def test_groups_defaults_to_empty_list(self) -> None:
        c = CandidateExtraction(full_name="Siti Aminah")
        assert c.groups == []

    def test_rejects_unknown_fields(self) -> None:
        with pytest.raises(ValidationError):
            CandidateExtraction(full_name="Ahmad", groups=[], extra_field="bad")  # type: ignore[call-arg]

    def test_rejects_empty_full_name(self) -> None:
        with pytest.raises(ValidationError):
            CandidateExtraction(full_name="", groups=[])

    def test_groups_can_be_mixed_tags(self) -> None:
        c = CandidateExtraction(full_name="Proton Saga", groups=["Sedan", "Economy"])
        assert "Sedan" in c.groups
        assert "Economy" in c.groups

    def test_groups_can_be_empty_list(self) -> None:
        c = CandidateExtraction(full_name="Unrestricted Candidate", groups=[])
        assert c.groups == []


class TestRosterExtraction:
    def test_round_trips_json(self) -> None:
        data = {
            "candidates": [
                {"full_name": "Ahmad Zulkifli", "groups": ["M"]},
                {"full_name": "Siti Aminah", "groups": []},
            ]
        }
        roster = RosterExtraction.model_validate(data)
        assert len(roster.candidates) == 2
        assert roster.candidates[0].full_name == "Ahmad Zulkifli"
        assert roster.candidates[1].groups == []

    def test_empty_candidates_list_is_valid(self) -> None:
        roster = RosterExtraction(candidates=[])
        assert roster.candidates == []

    def test_serialises_back_to_dict(self) -> None:
        roster = RosterExtraction(
            candidates=[CandidateExtraction(full_name="Test Name", groups=["F"])]
        )
        d = roster.model_dump()
        assert d["candidates"][0]["full_name"] == "Test Name"
        assert d["candidates"][0]["groups"] == ["F"]
