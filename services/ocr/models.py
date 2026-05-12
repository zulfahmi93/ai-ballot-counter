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


class CellResult(BaseModel):
    """A single vote cell extracted from a ballot image.

    Represents the OCR result for one voting category on a ballot.
    Introduced in Cycle 2.2 as the return type for ``GeminiOCRClient.extract``.

    Attributes:
        category_id: UUID of the voting category this cell belongs to.
        raw_text: Verbatim handwritten text as read from the ballot image.
        matched_value_id: UUID of the matched candidate option, or ``None``
            if the cell is blank or unmatched.
        matched_value_name: ``full_name`` of the matched option, or ``None``.
        confidence: Gemini's confidence score in the range [0.0, 1.0].
        rosak: ``True`` when the cell contains illegible scribbling or
            crossing-out (spoiled vote).
        multi_name: ``True`` when multiple distinct names are written in a
            single cell.
    """

    model_config = ConfigDict(extra="forbid")

    category_id: str
    raw_text: str
    matched_value_id: str | None = None
    matched_value_name: str | None = None
    confidence: float = Field(ge=0.0, le=1.0)
    rosak: bool
    multi_name: bool


class OcrExtraction(BaseModel):
    """Root schema for a Gemini ballot extraction response.

    Wraps a list of ``CellResult`` objects — one per voting category.
    Validated via ``OcrExtraction.model_validate(json.loads(response.text))``
    in ``GeminiOCRClient.extract``.
    """

    cells: list[CellResult]
