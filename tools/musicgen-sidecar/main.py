"""
MusicGen Sidecar — 本地音乐生成服务（FastAPI）
供 CyberTranslator.Api MusicGenSidecarProvider 调用。
"""
from __future__ import annotations

import io
import math
import struct
import threading
import time
import uuid
import wave
from dataclasses import dataclass, field
from typing import Dict, Optional

from fastapi import FastAPI, HTTPException
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, Field

app = FastAPI(title="MusicGen Sidecar", version="0.1.0")

JOBS: Dict[str, "JobState"] = {}
LOCK = threading.Lock()


@dataclass
class JobState:
    job_id: str
    prompt: str
    lyrics: Optional[str]
    duration_seconds: int
    status: str = "pending"
    progress: float = 0.0
    error: Optional[str] = None
    audio_bytes: Optional[bytes] = None
    submitted_at: float = field(default_factory=time.time)


class GenerateRequest(BaseModel):
    prompt: str = Field(..., min_length=1)
    lyrics: Optional[str] = None
    duration_seconds: int = Field(30, ge=3, le=240)


def _generate_tone_wav(duration_seconds: int, frequency: float = 330.0) -> bytes:
    sample_rate = 22050
    n_samples = sample_rate * duration_seconds
    buf = io.BytesIO()
    with wave.open(buf, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sample_rate)
        frames = bytearray()
        for i in range(n_samples):
            t = i / sample_rate
            sample = int(0.25 * 32767 * math.sin(2 * math.pi * frequency * t))
            frames.extend(struct.pack("<h", sample))
        wf.writeframes(frames)
    return buf.getvalue()


def _run_job(job_id: str) -> None:
    with LOCK:
        job = JOBS.get(job_id)
        if not job:
            return
        job.status = "processing"
        job.progress = 0.2

    try:
        # 占位实现：无 GPU 时生成测试音调。安装 audiocraft 后可替换为真实 MusicGen。
        time.sleep(2)
        with LOCK:
            job = JOBS[job_id]
            job.progress = 0.8
        audio = _generate_tone_wav(job.duration_seconds)
        with LOCK:
            job = JOBS[job_id]
            job.audio_bytes = audio
            job.status = "completed"
            job.progress = 1.0
    except Exception as ex:
        with LOCK:
            job = JOBS.get(job_id)
            if job:
                job.status = "failed"
                job.error = str(ex)
                job.progress = 1.0


@app.get("/health")
def health():
    return {"status": "ok", "service": "musicgen-sidecar"}


@app.post("/generate")
def submit(req: GenerateRequest):
    job_id = uuid.uuid4().hex
    state = JobState(
        job_id=job_id,
        prompt=req.prompt,
        lyrics=req.lyrics,
        duration_seconds=req.duration_seconds,
    )
    with LOCK:
        JOBS[job_id] = state
    threading.Thread(target=_run_job, args=(job_id,), daemon=True).start()
    return {"job_id": job_id, "status": "submitted"}


@app.get("/jobs/{job_id}")
def poll(job_id: str):
    with LOCK:
        job = JOBS.get(job_id)
    if not job:
        raise HTTPException(404, "job not found")
    return {
        "job_id": job.job_id,
        "status": job.status,
        "progress": job.progress,
        "error": job.error,
        "audio_url": f"/jobs/{job_id}/audio" if job.audio_bytes else None,
    }


@app.get("/jobs/{job_id}/audio")
def download(job_id: str):
    with LOCK:
        job = JOBS.get(job_id)
    if not job or not job.audio_bytes:
        raise HTTPException(404, "audio not ready")
    return StreamingResponse(
        io.BytesIO(job.audio_bytes),
        media_type="audio/wav",
        headers={"Content-Disposition": f'attachment; filename="{job_id}.wav"'},
    )


if __name__ == "__main__":
    import uvicorn

    uvicorn.run(app, host="0.0.0.0", port=8090)
