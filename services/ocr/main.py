import logging
import os
import time
import uuid

from fastapi import Depends, FastAPI, Header, Request, Response
from fastapi.responses import JSONResponse
from prometheus_client import make_asgi_app
from pydantic import BaseModel, ConfigDict, Field

from gemini_client import GeminiOCRClient, OcrNetworkError, OcrParseError, OcrQuotaError
from models import CellResult

app = FastAPI(title="UNDI OCR Service", version="0.1.0")
app.mount("/metrics", make_asgi_app())

logger = logging.getLogger(__name__)

RETRY_AFTER_QUOTA_SECONDS: int = 60


class ErrorResponse(BaseModel):
    model_config = ConfigDict(extra="forbid")

    error: str
    retry_after: int | None = None


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}


@app.exception_handler(OcrQuotaError)
async def _handle_quota(request: Request, exc: OcrQuotaError) -> JSONResponse:
    from metrics import _record_call

    election_id = getattr(request.state, "election_id", "unknown")
    started = getattr(request.state, "started_monotonic", None)
    duration_s = (time.monotonic() - started) if started is not None else 0.0
    _record_call(election_id, "quota_exceeded", None, duration_s)
    body = ErrorResponse(error="quota_exceeded", retry_after=RETRY_AFTER_QUOTA_SECONDS)
    return JSONResponse(
        status_code=503,
        content=body.model_dump(),
        headers={"Retry-After": str(RETRY_AFTER_QUOTA_SECONDS)},
    )


@app.exception_handler(OcrNetworkError)
async def _handle_network(request: Request, exc: OcrNetworkError) -> JSONResponse:
    from metrics import _record_call

    election_id = getattr(request.state, "election_id", "unknown")
    started = getattr(request.state, "started_monotonic", None)
    duration_s = (time.monotonic() - started) if started is not None else 0.0
    _record_call(election_id, "network_error", None, duration_s)
    body = ErrorResponse(error="network_error", retry_after=None)
    return JSONResponse(status_code=502, content=body.model_dump())


@app.exception_handler(OcrParseError)
async def _handle_parse(request: Request, exc: OcrParseError) -> JSONResponse:
    from metrics import _record_call

    election_id = getattr(request.state, "election_id", "unknown")
    started = getattr(request.state, "started_monotonic", None)
    duration_s = (time.monotonic() - started) if started is not None else 0.0
    _record_call(election_id, "parse_error", None, duration_s)
    body = ErrorResponse(error="parse_error", retry_after=None)
    return JSONResponse(status_code=500, content=body.model_dump())


class OcrRequest(BaseModel):
    model_config = ConfigDict(extra="forbid")

    image_url: str = Field(min_length=1)
    election_id: str = Field(min_length=1)
    categories: list[dict]
    ballot_values: list[dict]


class OcrResponse(BaseModel):
    cells: list[CellResult]


def get_gemini_client() -> GeminiOCRClient:
    """Lazy-construct the real Gemini client.

    Tests override via app.dependency_overrides[get_gemini_client] = ...
    Module-level construction is intentionally avoided — it would bypass overrides.
    """
    from google.genai import Client  # lazy: SDK absent in unit-test env

    return GeminiOCRClient(Client(api_key=os.environ["GEMINI_API_KEY"]))


@app.post("/ocr", response_model=OcrResponse)
def post_ocr(
    req: OcrRequest,
    request: Request,
    response: Response,
    x_request_id: str | None = Header(default=None, alias="X-Request-ID"),
    client: GeminiOCRClient = Depends(get_gemini_client),
) -> OcrResponse:
    """Extract vote cells from a ballot image.

    Errors (handled by module-level exception handlers):
      - OcrQuotaError → 503 + Retry-After header + structured ErrorResponse
      - OcrNetworkError → 502 + structured ErrorResponse
      - OcrParseError → 500 + structured ErrorResponse
    """
    request.state.election_id = req.election_id
    request.state.started_monotonic = time.monotonic()

    request_id = x_request_id or uuid.uuid4().hex
    response.headers["X-Request-ID"] = request_id

    started = request.state.started_monotonic
    cells = client.extract(
        image_url=req.image_url,
        categories=req.categories,
        ballot_values=req.ballot_values,
    )
    elapsed_s = time.monotonic() - started
    duration_ms = int(elapsed_s * 1000)

    confidence_avg = (
        round(sum(c.confidence for c in cells) / len(cells), 4) if cells else 0.0
    )
    logger.info(
        "ocr_request_completed",
        extra={
            "request_id": request_id,
            "election_id": req.election_id,
            "duration_ms": duration_ms,
            "cell_count": len(cells),
            "confidence_avg": confidence_avg,
        },
    )
    from metrics import _record_call

    _record_call(req.election_id, "success", cells, elapsed_s)
    return OcrResponse(cells=cells)
