"""Process helpers: start/ensure GUI tools are running."""

from __future__ import annotations

import os
import subprocess
import sys
import time
from pathlib import Path


def process_running_by_name(exe_name: str) -> bool:
    name = exe_name.lower()
    if sys.platform != "win32":
        try:
            out = subprocess.check_output(["pgrep", "-f", exe_name], text=True, stderr=subprocess.DEVNULL)
            return bool(out.strip())
        except (subprocess.CalledProcessError, FileNotFoundError):
            return False

    # Windows: tasklist
    try:
        out = subprocess.check_output(
            ["tasklist", "/FI", f"IMAGENAME eq {exe_name}", "/NH"],
            text=True,
            stderr=subprocess.DEVNULL,
            encoding="utf-8",
            errors="ignore",
        )
        return name in out.lower() and "info:" not in out.lower()
    except (subprocess.CalledProcessError, FileNotFoundError):
        return False


def ensure_running(exe_path: str | Path, *, wait_seconds: float = 1.5) -> dict:
    """Start exe if not already running. Returns status dict."""
    path = Path(exe_path)
    if not path.is_file():
        return {"ok": False, "started": False, "error": f"exe not found: {path}"}

    name = path.name
    if process_running_by_name(name):
        return {"ok": True, "started": False, "alreadyRunning": True, "exe": str(path)}

    try:
        kwargs: dict = {
            "cwd": str(path.parent),
            "stdout": subprocess.DEVNULL,
            "stderr": subprocess.DEVNULL,
        }
        if sys.platform == "win32":
            # Detach from parent console so API process is not blocked
            CREATE_NEW_PROCESS_GROUP = 0x00000200
            DETACHED_PROCESS = 0x00000008
            kwargs["creationflags"] = CREATE_NEW_PROCESS_GROUP | DETACHED_PROCESS
            kwargs["close_fds"] = True

        subprocess.Popen([str(path)], **kwargs)
        time.sleep(wait_seconds)
        return {
            "ok": True,
            "started": True,
            "alreadyRunning": False,
            "exe": str(path),
            "running": process_running_by_name(name),
        }
    except OSError as e:
        return {"ok": False, "started": False, "error": str(e), "exe": str(path)}


def resolve_cursor_exe(cursor_home: str | Path) -> Path | None:
    home = Path(cursor_home)
    candidate = home / "Cursor.exe"
    if candidate.is_file():
        return candidate
    # allow pointing directly at exe
    if home.is_file() and home.suffix.lower() == ".exe":
        return home
    return None
