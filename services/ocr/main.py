import logging
import os
import time
import uuid

from fastapi import Depends, FastAPI, Header, Response
from pydantic import BaseModel, ConfigDict, Field

from gemini_client import GeminiOCRClient
from models import CellResult

app = FastAPI(title="UNDI OCR Service", version="0.1.0")

logger = logging.getLogger(__name__)


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}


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
    response: Response,
    x_request_id: str | None = Header(default=None, alias="X-Request-ID"),
    client: GeminiOCRClient = Depends(get_gemini_client),
) -> OcrResponse:
    """Extract vote cells from a ballot image.

    Errors:
      OcrQuotaError / OcrNetworkError / OcrParseError currently propagate as
      default 500. Cycle 2.4 adds exception handlers that translate these
      to 503 / 502 / 500 with structured error bodies.
    """
    request_id = x_request_id or uuid.uuid4().hex
    response.headers["X-Request-ID"] = request_id

    started = time.monotonic()
    cells = client.extract(
        image_url=req.image_url,
        categories=req.categories,
        ballot_values=req.ballot_values,
    )
    duration_ms = int((time.monotonic() - started) * 1000)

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
    return OcrResponse(cells=cells)
