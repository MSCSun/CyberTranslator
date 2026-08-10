# knowledge-parse OCR sidecar

开发态版面 / OCR 服务，默认监听 `http://localhost:8095`，供 `Knowledge:LayoutParse` 调用。

## 启动

```bash
cd tools/knowledge-parse
pip install -r requirements.txt
python main.py
```

或：

```bash
uvicorn main:app --host 0.0.0.0 --port 8095
```

## API

`POST /parse`（multipart `file`）→

```json
{
  "title": "...",
  "markdown": "...",
  "engine": "stub|mineru",
  "blocks": [
    {
      "page": 1,
      "headingPath": "第1页",
      "kind": "text|image|ocr",
      "content": "...",
      "assetPath": null,
      "bbox": null
    }
  ]
}
```

## 配置（API）

```json
"Knowledge": {
  "LayoutParse": {
    "Enabled": true,
    "BaseUrl": "http://localhost:8095",
    "TimeoutSeconds": 600,
    "FallbackNative": true
  }
}
```

默认 `USE_MINERU=0` 时返回 stub，便于联调父子块流水线；生产可接入 MinerU。
