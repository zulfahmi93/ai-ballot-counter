"""UNDI Import Service — FastAPI application."""

from __future__ import annotations

from pathlib import Path

from fastapi import Depends, FastAPI, Request, UploadFile
from fastapi.responses import JSONResponse
from prometheus_client import make_asgi_app

from extract import MissingNameColumnError, UnsupportedMimeError, extract_roster_from_file
from image_vlm import GeminiImageClient, VlmParseError, extract_categories_from_image, get_image_client
from models import (
    CategoryImportResult,
    RosterImportResult,
    TemplateImportResult,
    _ErrorBody415,
    _ErrorBody422,
    _ErrorBody501,
)
from template import extract_categories_from_file

# Mime allowlist for image uploads
_IMAGE_MIMES = {"image/jpeg", "image/png"}
_IMAGE_EXTENSIONS = {".jpg", ".jpeg", ".png"}

_COMMIT_NOT_IMPLEMENTED_MESSAGE = (
    "Confirm/persist endpoint will be wired in a later cycle "
    "(post-6.4 / API integration). Use preview=true to inspect parse result."
)

app = FastAPI(title="UNDI Import Service", version="0.1.0")
app.mount("/metrics", make_asgi_app())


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


@app.post(
    "/import/roster",
    response_model=None,
    responses={
        200: {"model": RosterImportResult, "description": "Parsed roster preview."},
        415: {
            "model": _ErrorBody415,
            "description": "Unsupported MIME type (only XLSX and CSV are accepted).",
        },
        422: {
            "model": _ErrorBody422,
            "description": "File parsed but required Name column is absent.",
        },
        501: {
            "model": _ErrorBody501,
            "description": "Commit path is not yet implemented (use preview=true).",
        },
    },
)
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


@app.exception_handler(VlmParseError)
async def _handle_vlm_parse_error(
    request: Request, exc: VlmParseError
) -> JSONResponse:
    return JSONResponse(
        status_code=422,
        content={
            "error": "vlm_parse_failed",
            "details": {"message": str(exc)},
        },
    )


def _resolve_image_mime(file: UploadFile) -> str | None:
    """Resolve the effective mime type for an uploaded image file.

    Tries ``file.content_type`` first.  For ``application/octet-stream`` or
    blank content-type, falls back to the file extension.

    Returns:
        A mime string from ``_IMAGE_MIMES`` if accepted; ``None`` otherwise.
    """
    ct = (file.content_type or "").lower().split(";")[0].strip()
    if ct in _IMAGE_MIMES:
        return ct
    if ct in ("application/octet-stream", ""):
        # Fall back to extension
        ext = Path(file.filename or "").suffix.lower()
        if ext in _IMAGE_EXTENSIONS:
            return "image/jpeg" if ext in (".jpg", ".jpeg") else "image/png"
    return None


@app.post("/import/image-template", response_model=None)
async def post_import_image_template(
    file: UploadFile,
    image_client: GeminiImageClient = Depends(get_image_client),
) -> CategoryImportResult | JSONResponse:
    """Extract voting categories from an uploaded ballot image using VLM.

    Accepts ``image/jpeg`` and ``image/png``.  For ``application/octet-stream``
    or blank content-type, falls back to the file extension (``.jpg``,
    ``.jpeg``, ``.png``).

    Returns:
        ``CategoryImportResult`` (200) on success.

    Errors:
        - Unsupported mime type → 415
        - ``VlmParseError`` (both attempts fail) → 422 with ``vlm_parse_failed``
    """
    mime = _resolve_image_mime(file)
    if mime is None:
        return JSONResponse(
            status_code=415,
            content={
                "error": "unsupported_mime",
                "details": {"mime": file.content_type or ""},
            },
        )

    data = await file.read()
    return extract_categories_from_image(data, client=image_client)
