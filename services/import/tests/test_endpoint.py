"""Integration tests for POST /import/roster endpoint."""

import pytest
from fastapi.testclient import TestClient

from main import app


class TestRosterOpenAPISchema:
    """Pin the OpenAPI schema for /import/roster so contract regressions are caught."""

    def test_openapi_roster_200_response_model(self) -> None:
        """POST /import/roster must advertise a 200 response with the RosterImportResult shape."""
        schema = app.openapi()
        responses = schema["paths"]["/import/roster"]["post"]["responses"]

        assert "200" in responses, "200 response missing from /import/roster OpenAPI schema"
        content = responses["200"].get("content", {})
        assert "application/json" in content, "200 response must have application/json content"
        ref = content["application/json"]["schema"].get("$ref", "")
        assert "RosterImportResult" in ref, (
            f"200 response schema must reference RosterImportResult; got {ref!r}"
        )

    def test_openapi_roster_415_response_present(self) -> None:
        """POST /import/roster must advertise a 415 response."""
        schema = app.openapi()
        responses = schema["paths"]["/import/roster"]["post"]["responses"]
        assert "415" in responses, "415 response missing from /import/roster OpenAPI schema"

    def test_openapi_roster_422_response_present(self) -> None:
        """POST /import/roster must advertise a 422 response."""
        schema = app.openapi()
        responses = schema["paths"]["/import/roster"]["post"]["responses"]
        assert "422" in responses, "422 response missing from /import/roster OpenAPI schema"

    def test_openapi_roster_501_response_present(self) -> None:
        """POST /import/roster must advertise a 501 response."""
        schema = app.openapi()
        responses = schema["paths"]["/import/roster"]["post"]["responses"]
        assert "501" in responses, "501 response missing from /import/roster OpenAPI schema"


@pytest.fixture
def client() -> TestClient:
    """FastAPI test client."""
    return TestClient(app)


class TestImportRosterEndpoint:
    """Tests for POST /import/roster endpoint."""

    def test_post_import_roster_xlsx_returns_preview(
        self,
        client: TestClient,
        sample_xlsx_bytes: bytes,
    ) -> None:
        """POST multipart XLSX should return 200 with candidates, duplicates, errors."""
        response = client.post(
            "/import/roster",
            files={"file": ("roster.xlsx", sample_xlsx_bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")},
        )

        assert response.status_code == 200
        data = response.json()

        # Response must have these top-level keys
        assert "candidates" in data
        assert "duplicates" in data
        assert "errors" in data

        # candidates should be non-empty for sample_xlsx_bytes
        assert len(data["candidates"]) > 0

        # duplicates and errors may be empty
        assert isinstance(data["duplicates"], list)
        assert isinstance(data["errors"], list)

    def test_post_import_roster_csv_returns_preview(
        self,
        client: TestClient,
        sample_csv_bom_bytes: bytes,
    ) -> None:
        """POST multipart CSV should return 200 with preview."""
        response = client.post(
            "/import/roster",
            files={"file": ("roster.csv", sample_csv_bom_bytes, "text/csv")},
        )

        assert response.status_code == 200
        data = response.json()

        assert "candidates" in data
        assert len(data["candidates"]) > 0

    def test_post_import_roster_missing_name_column_returns_422(
        self,
        client: TestClient,
        sample_no_name_column_xlsx_bytes: bytes,
    ) -> None:
        """XLSX missing required Name column should return 422 with error details."""
        response = client.post(
            "/import/roster",
            files={"file": ("no_name.xlsx", sample_no_name_column_xlsx_bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")},
        )

        assert response.status_code == 422
        data = response.json()

        # Response should indicate missing column
        assert "error" in data
        assert "details" in data

    def test_post_import_roster_unsupported_mime_returns_415(
        self,
        client: TestClient,
    ) -> None:
        """POST with unsupported MIME type (e.g. text/plain) should return 415."""
        response = client.post(
            "/import/roster",
            files={"file": ("doc.txt", b"plain text", "text/plain")},
        )

        assert response.status_code == 415


class TestImportRosterPreview:
    """Tests for the preview-vs-commit query parameter."""

    def test_post_import_roster_preview_true_is_default(
        self,
        client: TestClient,
        sample_xlsx_bytes: bytes,
    ) -> None:
        """No preview query param should default to preview=true and return 200 with parsed result."""
        response = client.post(
            "/import/roster",
            files={"file": ("roster.xlsx", sample_xlsx_bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")},
        )

        assert response.status_code == 200
        data = response.json()
        assert "candidates" in data
        assert "duplicates" in data
        assert "errors" in data
        assert len(data["candidates"]) > 0

    def test_post_import_roster_preview_false_returns_501(
        self,
        client: TestClient,
        sample_xlsx_bytes: bytes,
    ) -> None:
        """preview=false (commit path) is deferred; should return 501 with commit_not_implemented."""
        response = client.post(
            "/import/roster?preview=false",
            files={"file": ("roster.xlsx", sample_xlsx_bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")},
        )

        assert response.status_code == 501
        data = response.json()
        assert data["error"] == "commit_not_implemented"
        assert "details" in data
        assert "message" in data["details"]


class TestImportRosterDuplicates:
    """Tests for duplicate detection in endpoint responses."""

    def test_post_import_roster_with_duplicates(
        self,
        client: TestClient,
        sample_dupes_xlsx_bytes: bytes,
    ) -> None:
        """XLSX with duplicate names should return 200 with duplicates listed (not dropped)."""
        response = client.post(
            "/import/roster",
            files={"file": ("dupes.xlsx", sample_dupes_xlsx_bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")},
        )

        assert response.status_code == 200
        data = response.json()

        # Duplicates should be reported
        assert len(data["duplicates"]) > 0

        # Candidates should include all rows (not dropped)
        assert len(data["candidates"]) == 4


class TestImportTemplateEndpoint:
    """Tests for POST /import/template endpoint (Cycle 6.2)."""

    def test_post_import_template_docx_returns_categories(
        self,
        client: TestClient,
        sample_template_docx_bytes: bytes,
    ) -> None:
        """POST multipart DOCX to /import/template should return 200 with categories."""
        response = client.post(
            "/import/template",
            files={
                "file": (
                    "template.docx",
                    sample_template_docx_bytes,
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                )
            },
        )

        assert response.status_code == 200
        data = response.json()

        # Response must have categories key
        assert "categories" in data
        assert isinstance(data["categories"], list)
        assert len(data["categories"]) > 0

        # Each category should have required fields
        for cat in data["categories"]:
            assert "title" in cat
            assert "required_group" in cat
