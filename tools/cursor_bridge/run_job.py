#!/usr/bin/env python3
"""
Cursor bridge job runner.

Ensures 续杯工具 / Cursor processes, runs Cursor SDK Agent (or fallback writer),
writes docs under {outputRoot}/{jobId}/output/, prints one JSON line to stdout.
"""

from __future__ import annotations

import argparse
import json
import os
import sys
import time
import traceback
from datetime import datetime, timezone
from pathlib import Path

from process_util import ensure_running, resolve_cursor_exe

AGENTS_MD = """# External Agent Job Workspace

You are writing documentation for an automated pipeline.

## Rules
1. Put the final deliverable at `../output/result.md` (relative to this work folder).
2. `result.md` must be complete Markdown (title + body). Do not leave it empty.
3. You may add extra files under `../output/` if useful; keep `result.md` as the primary doc.
4. Do not modify files outside this job folder.
"""


def utc_now_iso() -> str:
    return datetime.now(timezone.utc).isoformat()


def emit(payload: dict, *, exit_code: int) -> None:
    sys.stdout.write(json.dumps(payload, ensure_ascii=False) + "\n")
    sys.stdout.flush()
    raise SystemExit(exit_code)


def prepare_job_dirs(output_root: Path, job_id: str, prompt: str) -> dict[str, Path]:
    root = output_root / job_id
    input_dir = root / "input"
    output_dir = root / "output"
    work_dir = root / "work"
    for d in (input_dir, output_dir, work_dir):
        d.mkdir(parents=True, exist_ok=True)

    prompt_path = input_dir / "prompt.md"
    prompt_path.write_text(prompt.strip() + "\n", encoding="utf-8")
    (work_dir / "AGENTS.md").write_text(AGENTS_MD, encoding="utf-8")
    (work_dir / "PROMPT.md").write_text(prompt.strip() + "\n", encoding="utf-8")
    return {
        "root": root,
        "input": input_dir,
        "output": output_dir,
        "work": work_dir,
        "prompt": prompt_path,
    }


def build_agent_prompt(user_prompt: str, output_dir: Path) -> str:
    out_abs = str(output_dir.resolve())
    return f"""请根据下列需求撰写完整 Markdown 文档。

【硬性要求】
1. 必须把最终文档写入绝对路径文件：`{out_abs}{os.sep}result.md`
2. 文件需使用 UTF-8 编码，内容为完整 Markdown（含标题与正文）。
3. 写完后不要删除该文件。

【用户需求】
{user_prompt.strip()}
"""


def run_cursor_sdk(api_key: str, work_dir: Path, prompt: str, model: str) -> dict:
    try:
        from cursor_sdk import Agent, AgentOptions, LocalAgentOptions  # type: ignore
    except ImportError:
        try:
            from cursor_sdk import Agent, LocalAgentOptions  # type: ignore

            AgentOptions = None  # type: ignore
        except ImportError as e:
            return {"ok": False, "error": f"cursor-sdk not installed: {e}"}

    try:
        if AgentOptions is not None:
            result = Agent.prompt(
                prompt,
                AgentOptions(
                    api_key=api_key,
                    model=model,
                    local=LocalAgentOptions(cwd=str(work_dir)),
                ),
            )
        else:
            result = Agent.prompt(
                prompt,
                api_key=api_key,
                model=model,
                local=LocalAgentOptions(cwd=str(work_dir)),
            )
        status = getattr(result, "status", None) or getattr(result, "Status", None)
        text = getattr(result, "result", None) or getattr(result, "Result", None) or ""
        return {"ok": True, "status": str(status), "resultText": str(text) if text else ""}
    except Exception as e:
        return {"ok": False, "error": f"Agent.prompt failed: {e}", "trace": traceback.format_exc()}


def fallback_write_result(output_dir: Path, user_prompt: str, reason: str) -> Path:
    """When SDK unavailable: write a structured draft so the pipeline remains testable."""
    body = f"""# 外部 Agent 任务草稿

> 自动生成（fallback）：{reason}
> 生成时间：{utc_now_iso()}

## 原始需求

{user_prompt.strip()}

## 说明

当前未通过 Cursor SDK 完成正式撰写。请配置 `CURSOR_API_KEY` 并安装 `cursor-sdk` 后重试，或在 Cursor 中打开本任务 `work/` 目录继续编辑，最终请保存为同目录上级的 `output/result.md`。
"""
    path = output_dir / "result.md"
    path.write_text(body, encoding="utf-8")
    return path


def write_manifest(output_dir: Path, data: dict) -> Path:
    path = output_dir / "manifest.json"
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")
    return path


def main() -> None:
    parser = argparse.ArgumentParser(description="Cursor bridge job runner")
    parser.add_argument("--job-id", required=True)
    parser.add_argument("--prompt", default="")
    parser.add_argument("--prompt-file", default="")
    parser.add_argument("--cursor-home", default=os.environ.get("CURSOR_HOME", r"D:\cursor3.5"))
    parser.add_argument(
        "--relay-exe",
        default=os.environ.get("RELAY_EXE", r"D:\cursor-windows\版本3\续杯工具.exe"),
    )
    parser.add_argument("--output-root", default=os.environ.get("OUTPUT_ROOT", r"D:\cursor-jobs"))
    parser.add_argument("--api-key", default=os.environ.get("CURSOR_API_KEY", ""))
    parser.add_argument("--model", default=os.environ.get("CURSOR_MODEL", "composer-2.5"))
    parser.add_argument("--start-cursor", action="store_true", help="Also ensure Cursor.exe is running")
    parser.add_argument(
        "--allow-fallback",
        action="store_true",
        default=True,
        help="If SDK/key missing, write draft result.md (default on)",
    )
    parser.add_argument("--no-fallback", action="store_true", help="Fail if SDK cannot run")
    args = parser.parse_args()

    allow_fallback = args.allow_fallback and not args.no_fallback
    started_at = time.time()

    prompt = (args.prompt or "").strip()
    if args.prompt_file:
        prompt = Path(args.prompt_file).read_text(encoding="utf-8").strip()
    if not prompt and not sys.stdin.isatty():
        raw = sys.stdin.read().strip()
        if raw.startswith("{"):
            try:
                prompt = str(json.loads(raw).get("prompt") or "").strip()
            except json.JSONDecodeError:
                prompt = raw
        else:
            prompt = raw

    if not prompt:
        emit({"ok": False, "jobId": args.job_id, "error": "prompt is empty"}, exit_code=2)

    output_root = Path(args.output_root)
    output_root.mkdir(parents=True, exist_ok=True)
    paths = prepare_job_dirs(output_root, args.job_id, prompt)

    relay_status = ensure_running(args.relay_exe)
    cursor_status = None
    if args.start_cursor:
        cursor_exe = resolve_cursor_exe(args.cursor_home)
        if cursor_exe:
            cursor_status = ensure_running(cursor_exe)
        else:
            cursor_status = {"ok": False, "error": f"Cursor.exe not found under {args.cursor_home}"}

    api_key = (args.api_key or "").strip()
    agent_info: dict = {}
    result_path = paths["output"] / "result.md"

    if api_key:
        agent_prompt = build_agent_prompt(prompt, paths["output"])
        agent_info = run_cursor_sdk(api_key, paths["work"], agent_prompt, args.model)
        if agent_info.get("ok") and not result_path.is_file():
            # Some agents only return text; persist it
            text = (agent_info.get("resultText") or "").strip()
            if text:
                result_path.write_text(text if text.lstrip().startswith("#") else f"# 结果\n\n{text}\n", encoding="utf-8")
        if not result_path.is_file() and allow_fallback:
            fallback_write_result(
                paths["output"],
                prompt,
                reason=agent_info.get("error") or "Agent finished but result.md missing",
            )
        elif not result_path.is_file():
            emit(
                {
                    "ok": False,
                    "jobId": args.job_id,
                    "error": agent_info.get("error") or "result.md was not created",
                    "relay": relay_status,
                    "cursor": cursor_status,
                    "agent": agent_info,
                },
                exit_code=3,
            )
    else:
        if not allow_fallback:
            emit(
                {
                    "ok": False,
                    "jobId": args.job_id,
                    "error": "CURSOR_API_KEY / --api-key is required",
                    "relay": relay_status,
                },
                exit_code=4,
            )
        fallback_write_result(paths["output"], prompt, reason="no CURSOR_API_KEY; fallback draft")
        agent_info = {"ok": False, "skipped": True, "error": "no api key"}

    elapsed = round(time.time() - started_at, 3)
    files = sorted(p.name for p in paths["output"].iterdir() if p.is_file())
    manifest = {
        "jobId": args.job_id,
        "ok": True,
        "createdAt": utc_now_iso(),
        "elapsedSeconds": elapsed,
        "files": files,
        "relay": relay_status,
        "cursor": cursor_status,
        "agent": {k: v for k, v in agent_info.items() if k != "trace"},
    }
    manifest_path = write_manifest(paths["output"], manifest)

    emit(
        {
            "ok": True,
            "jobId": args.job_id,
            "resultPath": str(result_path.resolve()),
            "resultDir": str(paths["output"].resolve()),
            "manifestPath": str(manifest_path.resolve()),
            "jobRoot": str(paths["root"].resolve()),
            "elapsedSeconds": elapsed,
            "relay": relay_status,
            "fallback": bool(agent_info.get("skipped") or (agent_info.get("ok") is False and allow_fallback)),
        },
        exit_code=0,
    )


if __name__ == "__main__":
    try:
        main()
    except SystemExit:
        raise
    except Exception as e:
        emit({"ok": False, "error": str(e), "trace": traceback.format_exc()}, exit_code=1)
