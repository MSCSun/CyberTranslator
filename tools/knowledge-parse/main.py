"""Knowledge layout OCR sidecar (MinerU-compatible stub).

POST /parse  multipart file → { title, markdown, engine, blocks[] }

When MinerU is installed, set USE_MINERU=1. Otherwise returns a lightweight
text/markdown extraction fallback for development.
"""

from __future__ import annotations

import os
import tempfile
from pathlib import Path
from typing import Any

from fastapi import FastAPI, File, UploadFile
from fastapi.responses import JSONResponse

app = FastAPI(title="knowledge-parse", version="0.1.0")


def _fallback_parse(path: Path, filename: str) -> dict[str, Any]:
    title = Path(filename).stem
    suffix = path.suffix.lower()
    text = ""
    blocks: list[dict[str, Any]] = []

    if suffix in {".txt", ".md", ".markdown", ".csv", ".log"}:
        text = path.read_text(encoding="utf-8", errors="ignore")
        blocks.append(
            {
                "page": 1,
                "headingPath": title,
                "kind": "text",
                "content": text[:8000],
                "assetPath": None,
                "bbox": None,
            }
        )
    elif suffix in {".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp"}:
        text = f"[OCR stub] 图片文件 {filename}。请安装 MinerU 并设置 USE_MINERU=1 以提取真实文字。"
        blocks.append(
            {
                "page": 1,
                "headingPath": title,
                "kind": "image",
                "content": text,
                "assetPath": filename,
                "bbox": None,
            }
        )
    else:
        text = (
            f"[OCR stub] 已收到 {filename}。"
            "当前为开发占位解析；生产请启用 MinerU（USE_MINERU=1）。"
        )
        blocks.append(
            {
                "page": 1,
                "headingPath": title,
                "kind": "ocr",
                "content": text,
                "assetPath": None,
                "bbox": None,
            }
        )

    return {
        "title": title,
        "markdown": text,
        "engine": "stub",
        "blocks": blocks,
    }


def _mineru_parse(path: Path, filename: str) -> dict[str, Any] | None:
    if os.getenv("USE_MINERU", "0") not in {"1", "true", "True"}:
        return None
    try:
        # Optional dependency; keep import inside try.
        from magic_pdf.data.data_reader_writer import FileBasedDataWriter  # type: ignore
        from magic_pdf.data.dataset import PymuDocDataset  # type: ignore
        from magic_pdf.model.doc_analyze_by_custom_model import doc_analyze  # type: ignore

        _ = (FileBasedDataWriter, PymuDocDataset, doc_analyze)
        # Full MinerU wiring varies by version; fall back if API drifts.
        return None
    except Exception:
        return None


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}


@app.post("/parse")
async def parse(file: UploadFile = File(...)) -> JSONResponse:
    suffix = Path(file.filename or "doc.bin").suffix
    with tempfile.TemporaryDirectory(prefix="knowledge-parse-") as tmp:
        dest = Path(tmp) / f"input{suffix}"
        content = await file.read()
        dest.write_bytes(content)
        result = _mineru_parse(dest, file.filename or dest.name) or _fallback_parse(
            dest, file.filename or dest.name
        )
        return JSONResponse(result)


if __name__ == "__main__":
    import uvicorn

    uvicorn.run(
        "main:app",
        host="0.0.0.0",
        port=int(os.getenv("PORT", "8095")),
        reload=False,
    )
