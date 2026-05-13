"""Pydantic models for the UNDI import service."""

from __future__ import annotations

from pydantic import BaseModel, ConfigDict, Field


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
