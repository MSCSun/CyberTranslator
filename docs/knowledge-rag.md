# 知识库问答（RAG）与知识资料

资料资产生产线：**知识资料**页上传 / URL / 白名单爬虫 → 模态分流（native / Layout OCR / Whisper）→ **父子块**结构化切分 → 统一文本化嵌入（`nomic-embed-text` → Qdrant `knowledge_chunks`）+ 可选多模态嵌入（`knowledge_multimodal`）→ **知识库问答**页检索融合与引用溯源。

## 前端入口

| 侧栏 | 职责 |
|------|------|
| **知识资料**（`menu.knowledge.assets`） | 上传、URL/爬虫、解析进度、父子块树预览、重索引 |
| **知识库问答**（`menu.knowledge`） | 多轮问答、引用证据（含章节/页码/时间码）、向量库调试、图谱实体 |

## 启动依赖

1. **SQL Server**：与现有 CyberTranslator 同库（CodeFirst + `KnowledgeSchemaMigrator` 加列）。
2. **Qdrant**（Docker）：

```bash
docker compose -f docker/docker-compose.yml up -d qdrant
```

确认 `Qdrant:Enabled=true`。

3. **Ollama 模型**：

```bash
ollama pull nomic-embed-text
ollama pull qwen2:7b
```

4. **OCR sidecar（可选，扫描件/图片）**：见 [tools/knowledge-parse/README.md](../tools/knowledge-parse/README.md)

```bash
cd tools/knowledge-parse && pip install -r requirements.txt && python main.py
```

5. **Whisper（音视频）**：配置 `Music:WhisperApiBaseUrl` + `WhisperApiKey`，本机 `ffmpeg`。

## 配置（`Knowledge` 段）

| 键 | 说明 | 默认 |
|----|------|------|
| `StorageRoot` | 原文落盘根目录 | `storage/knowledge` |
| `MaxUploadMb` | 单文件上限 | `200` |
| `ChunkSizeChars` / `ChunkOverlapChars` | 子块窗口 | `1500` / `200`（改后**旧资料须重索引**） |
| `MediaParentWindowMs` | 音视频父块时间窗 | `180000`（3 分钟） |
| `SearchTopK` / `ScoreThreshold` / `MinFinalScore` | 检索 TopK 与融合阈值 | `8` / `0.38` / `0.42` |
| `QueryRefineEnabled` | 检索前用 LLM 提炼口语问句（实体/意图/改写） | `true` |
| `QueryRefineModel` | 提炼模型；空则用 `ExtractModel` | 空 |
| `QueryRefineTimeoutSeconds` | 提炼超时，超时回退规则分词 | `12` |
| `QueryRefineSkipSimple` | 短句且规则已抽出实体时跳过 AI | `true` |
| `QdrantCollection` | 文本向量集合 | `knowledge_chunks` |
| `QdrantMultimodalCollection` | 多模态集合 | `knowledge_multimodal` |
| `LayoutParse` | OCR sidecar：`Enabled` / `BaseUrl` / `TimeoutSeconds` / `FallbackNative` | 默认关闭 |
| `MultimodalEmbed` | `Enabled` / `Provider`(Ollama\|OpenAICompatible) / `BaseUrl` / `ApiKey` / `Model` / `VectorSize` | 默认关闭 |
| `EnableMediaTranscription` | 音视频 Whisper | `true` |

路径：`storage/knowledge/{userId}/{spaceId}/{sourceId}/original.*`，另落 `fulltext.txt`、`asset_tree.json`。

## 入库策略：分类分流 + 父子块

```text
上传 → ModalityRouter
  ├─ 可复制文本 PDF/Office/TXT → native + 按页/段 parent→child
  ├─ 扫描 PDF / 图片 → LayoutParse OCR sidecar
  ├─ 音视频 → Whisper 段 → 时间窗 parent + 转写 child（带 StartMs/EndMs）
  └─ 双 Lane：textified（必选）+ multimodal（可选）
```

**不变量**：图注 / OCR / 转写 child 必须绑定页/章节/时间戳；检索命中 child 时展开 parent，并生成 `provenanceLabel`（如「《报告》第3章 · 12:00–12:40 · 柱状图」）。

## 支持格式

| 格式 | 策略 |
|------|------|
| TXT / MD / CSV | UTF-8/GBK |
| PDF | PdfPig；空文本走 OCR sidecar |
| DOCX / XLSX / PPTX | OpenXML |
| DOC / XLS / PPT / RTF | LibreOffice / 控制字 |
| 图片 png/jpg/webp/… | OCR sidecar 或占位描述 |
| 音频 / 视频 | Whisper 时间戳转写；失败则元数据 |

## API 摘要

- 空间 / 上传 / URL / 爬虫 / 重索引 / ask / search / export / qdrant / graph：同前缀 `/api/knowledge`
- Chunk DTO 含 `parentChunkId`、`chunkRole`、`modality`、`page`、`startMs`/`endMs`、`provenanceLabel`、`parentContent`、`assetPath`
- Citation 含同等溯源字段
- `GET /api/knowledge/chunks/{chunkId}/asset`：鉴权拉取配图（问答引用缩略图）

## 权限

- `knowledge.use`
- `menu.knowledge`（问答）
- `menu.knowledge.assets`（资料）

## 注意

- **策略或分块参数变更后**：在「知识资料」页对已有资料执行「重索引」，否则仍为旧扁平切片。
- OCR / 多模态关闭时，textified 路径仍可用；sidecar 不可达不拖垮 API。
- 旧扁平 chunk（无 `ParentChunkId`）检索与问答仍兼容。

## 演进

见 [knowledge-shuiyue-roadmap.md](./knowledge-shuiyue-roadmap.md)（P1 图谱已落地 · P2 OCR sidecar 已接线 · 多模态嵌入可配置）。
