"""UNDI Import Service — FastAPI application."""

from __future__ import annotations

from fastapi import FastAPI, Request, UploadFile
from fastapi.responses import JSONResponse

from extract import MissingNameColumnError, UnsupportedMimeError, extract_roster_from_file
from models import RosterImportResult, TemplateImportResult
from template import extract_categories_from_file

_COMMIT_NOT_IMPLEMENTED_MESSAGE = (
    "Confirm/persist endpoint will be wired in a later cycle "
    "(post-6.4 / API integration). Use preview=true to inspect parse result."
)

app = FastAPI(title="UNDI Import Service", version="0.1.0")


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}


@app.exception_handler(UnsupportedMimeError)
async def _handle_unsupported_mime(
    request: Request, exc: UnsupportedMimeError
) -> JSONResponse:
    return JSONResponse(
        status_code=415,
        content={"error": "unsupported_mime", "details": {"mime": exc.mime}},
    )


@app.exception_handler(MissingNameColumnError)
async def _handle_missing_name_column(
    request: Request, exc: MissingNameColumnError
) -> JSONResponse:
    return JSONResponse(
        status_code=422,
        content={
            "error": "missing_name_column",
            "details": {"headers_seen": exc.headers_seen},
        },
    )


@app.post("/import/roster", response_model=None)
async def post_import_roster(
    file: UploadFile, preview: bool = True
) -> RosterImportResult | JSONResponse:
    """Parse an uploaded XLSX or CSV file and return a roster preview.

    Query params:
      - preview=true (default): parse and return RosterImportResult (200).
      - preview=false: not yet implemented — returns 501. Persistence will be
        wired in a later cycle (post-6.4 / API integration).

    Errors:
      - UnsupportedMimeError → 415
      - MissingNameColumnError → 422
    """
    if not preview:
        return JSONResponse(
            status_code=501,
            content={
                "error": "commit_not_implemented",
                "details": {"message": _COMMIT_NOT_IMPLEMENTED_MESSAGE},
            },
        )

    data = await file.read()
    return extract_roster_from_file(
        data,
        mime=file.content_type or "",
        filename=file.filename,
    )


@app.post("/import/template", response_model=None)
async def post_import_template(file: UploadFile) -> TemplateImportResult:
    """Parse an uploaded DOCX or PDF template file and return a categories preview.

    Errors:
      - UnsupportedMimeError → 415
    """
    data = await file.read()
    return extract_categories_from_file(
        data,
        mime=file.content_type or "",
        filename=file.filename,
    )
