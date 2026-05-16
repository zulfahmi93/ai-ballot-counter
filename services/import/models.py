"""Pydantic models for the UNDI import service."""

from __future__ import annotations

from pydantic import BaseModel, ConfigDict, Field


class VlmCategory(BaseModel):
    """A single voting category extracted from a ballot image via VLM.

    Used by ``CategoryExtractionResponse`` (Gemini JSON parsing) and as the
    element type of ``CategoryImportResult.categories``.

    ``extra="forbid"`` ensures hallucinated Gemini fields are rejected at
    validation time rather than silently swallowed.
    """

    model_config = ConfigDict(extra="forbid")

    title: str = Field(min_length=1)
    required_group: str | None = None


class CategoryImportResult(BaseModel):
    """Result returned by the VLM image extraction path.

    Mirrors the shape of ``RosterImportResult`` so consumers have a consistent
    import-service response contract.
    """

    categories: list[VlmCategory]
    partial: bool
    errors: list[str]


class ImportedCandidate(BaseModel):
    """A single candidate row parsed from an import file."""

    model_config = ConfigDict(extra="forbid")

    full_name: str = Field(min_length=1)
    aliases: list[str] = Field(default_factory=list)
    groups: list[str] = Field(default_factory=list)
    row_number: int


class Duplicate(BaseModel):
    """A normalized name that appears on more than one row."""

    model_config = ConfigDict(extra="forbid")

    normalized_name: str
    row_numbers: list[int]


class RosterImportResult(BaseModel):
    """The full result returned by extract_roster_from_file and the import endpoint."""

    candidates: list[ImportedCandidate]
    duplicates: list[Duplicate]
    errors: list[str]


class ImportedCategory(BaseModel):
    """A single category parsed from a template file."""

    model_config = ConfigDict(extra="forbid")

    title: str = Field(min_length=1)
    required_group: str | None = None
    row_number: int | None = None


class TemplateImportResult(BaseModel):
    """The full result returned by extract_categories_from_file and /import/template endpoint."""

    categories: list[ImportedCategory]
    errors: list[str] = Field(default_factory=list)


# ---------------------------------------------------------------------------
# OpenAPI error response shapes (used in `responses=` dicts on route decorators)
# ---------------------------------------------------------------------------


class _ErrorDetails415(BaseModel):
    """Detail payload for 415 Unsupported Media Type."""

    mime: str


class _ErrorBody415(BaseModel):
    """Response body for 415 Unsupported Media Type."""

    error: str
    details: _ErrorDetails415


class _ErrorDetails422(BaseModel):
    """Detail payload for 422 Unprocessable Entity (missing name column)."""

    headers_seen: list[str]


class _ErrorBody422(BaseModel):
    """Response body for 422 Unprocessable Entity."""

    error: str
    details: _ErrorDetails422


class _ErrorDetails501(BaseModel):
    """Detail payload for 501 Not Implemented."""

    message: str


class _ErrorBody501(BaseModel):
    """Response body for 501 Not Implemented (commit path deferred)."""

    error: str
    details: _ErrorDetails501
