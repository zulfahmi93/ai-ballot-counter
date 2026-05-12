"""Pydantic models for OCR extraction payloads.

These models double as the Gemini ``response_schema`` (JSON-mode) and the
internal contract used by the seed-teachers CLI + downstream code.
"""

from __future__ import annotations

from pydantic import BaseModel, ConfigDict, Field


class CandidateExtraction(BaseModel):
    """A single candidate extracted from a roster image.

    Attributes:
        full_name: Non-empty display name as extracted by the VLM.
        groups: Free-text classification tags (e.g. ``["M"]``, ``["Sedan"]``,
            ``[]`` meaning unrestricted).  Defaults to an empty list.
    """

    model_config = ConfigDict(extra="forbid")

    full_name: str = Field(min_length=1)
    groups: list[str] = Field(default_factory=list)


class RosterExtraction(BaseModel):
    """Root schema for a Gemini roster extraction response.

    A thin wrapper so the JSON-mode response_schema is a single object with a
    typed ``candidates`` array (rather than a bare array root, which some
    Gemini SDK versions handle inconsistently).
    """

    candidates: list[CandidateExtraction]
