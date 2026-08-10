# Cursor Bridge

Python orchestrator that:

1. Ensures `续杯工具.exe` (and optionally `Cursor.exe`) is running
2. Creates a job folder under `outputRoot/{jobId}/`
3. Runs Cursor SDK `Agent.prompt` (or writes a fallback draft if no API key)
4. Prints one JSON line to stdout for the 90 API to parse

## Setup

```bash
cd tools/cursor_bridge
pip install -r requirements.txt
set CURSOR_API_KEY=your_key
```

## CLI

```bash
python run_job.py --job-id demo-001 --prompt "写一份产品需求说明" ^
  --cursor-home D:\cursor3.5 ^
  --relay-exe "D:\cursor-windows\版本3\续杯工具.exe" ^
  --output-root D:\cursor-jobs
```

Stdout example:

```json
{"ok":true,"jobId":"demo-001","resultPath":"D:\\cursor-jobs\\demo-001\\output\\result.md",...}
```
