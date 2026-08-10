# 知识库对齐「水跃中枢」演进路线图

> 依据：`docs/资料`（大坝知识图谱成果说明 + 水跃中枢方案 PPT）  
> 原则：**不另起模块**，全部挂在现有 `Knowledge`（空间 / 来源 / 分块 / Qdrant / 对话工作台）上增量演进。

对照资料中的目标链路：

```text
文档 → 结构化数据 → 知识图谱 → 向量+图谱混合检索 → RAG 问答 / 可视化
```

当前 CyberTranslator 已覆盖其中的 **文档入库 + 向量 RAG + 对话引用**；缺口主要在 **图谱** 与 **扫描件/复杂版面 OCR**。

---

## 现状锚点（P0，已落地）

| 能力 | 现状 | 代码触点 |
|------|------|----------|
| 空间隔离 | `KnowledgeSpace` | Entities / API |
| 多格式入库 | TXT/MD/PDF/Office/音视频/URL/爬虫 | `Services/Knowledge/*` |
| 分块 + 文档级打标 | Chunker + Ollama 千问 | `KnowledgeExtractService` |
| 向量检索 | Qdrant `knowledge_chunks` | `KnowledgeVectorStore` |
| 混合降级 | 向量失败 → SQL 关键词 | `KnowledgeService.RetrieveAsync` |
| 对话 UI | 多轮气泡 + 引用面板 | `KnowledgeWorkspace.vue` |
| 导出 | 引用包 ZIP | `export-brief` |

**刻意不做（留给后续）**：Neo4j 本体、MinerU/OCR、CAD/BIM、LightRAG 级图谱通道。

---

## 总览路线

```mermaid
flowchart LR
  P0[P0 文档向量 RAG<br/>已完成] --> P1[P1 领域图谱<br/>抽取+图存+双通道问答]
  P1 --> P2[P2 OCR/版式<br/>MinerU 类解析+扫描件]
  P2 --> P3[P3 多模态与运营<br/>可选：图纸/评测/协作]
```

| 阶段 | 目标一句话 | 对齐资料能力 |
|------|------------|--------------|
| **P1 图谱** | 从「段落引用」升级为「实体-关系可答」 | 抽取模块 + Neo4j + 向量∥图谱混合 |
| **P2 OCR** | 扫描 PDF / 复杂 PPT 图页也能进同一条流水线 | MinerU 路线：OCR→MD→再走 P0/P1 |
| P3（可选） | CAD/遥感/BIM、评测集、只读协作 | 水跃中枢「多模态数字孪生」愿景 |

建议交付节奏：**P1 ≈ 2–3 周，P2 ≈ 1.5–2.5 周**（视本机 GPU / OCR 部署而定）。

---

## P1 — 领域知识图谱（优先）

### 1.1 目标体验

在现有对话里，用户问：

- 「这座坝的主要缺陷有哪些？」
- 「某构筑物采取了哪些加固措施？」

回答除带 `[1][2]` 原文引用外，还能带 **实体卡片 / 关系路径**（如：大坝 → 存在缺陷 → 裂缝 → 采取措施 → 灌浆）。

### 1.2 数据模型（仍同库 SQL + 新增图库）

**SQL（权威作业与缓存，挂在 Space/Source 下）**

| 表 | 作用 |
|----|------|
| `KnowledgeOntology` | 空间级本体：实体类型、关系类型、字段 JSON（可内置「大坝安全」「水务调度」两套种子） |
| `KnowledgeExtractJob` | 对某 Source/Document 的抽取任务（Pending/Running/Ready/Failed） |
| `KnowledgeEntity` | 实体：`Type`、`Name`、`PropsJson`、`SourceId`、`DocumentId`、`GraphNodeId` |
| `KnowledgeRelation` | 关系：`Type`、`FromEntityId`、`ToEntityId`、`EvidenceChunkId`、`GraphEdgeId` |

**图库**

- Docker 增加 `neo4j`（或先用内存/SQLite 图适配器做开发态，生产再切 Neo4j）
- 节点/边 payload 必须带：`user_id`、`space_id`、`source_id`，与现有向量隔离策略一致

**配置（`Knowledge` 段扩展）**

```json
"Graph": {
  "Enabled": true,
  "Provider": "Neo4j",
  "Uri": "bolt://localhost:7687",
  "ExtractModel": "qwen2:7b",
  "DefaultOntology": "dam_safety"
}
```

### 1.3 本体种子（对齐资料字段）

**大坝安全（来自 `大坝知识图谱.docx`）**

- 实体：大坝、构筑物、缺陷、监测指标、加固措施、安全等级、运行单位  
- 关系：属于、存在缺陷、影响指标、采取措施、属安全等级  
- 属性示例：坝型、坝高、库容、位置、缺陷类型/位置、指标值、措施、时间  

**水务调度（来自水跃中枢 PPT）**

- 实体：水库、河流、闸门、泵站、调度规则  
- 属性：水位、流量、库容曲线  
- 关系：上下游、隶属、适用规则  

空间创建时可选择本体模板；允许管理员改 JSON（不先做可视化本体编辑器）。

### 1.4 流水线（挂在现有 Ingest 之后）

```text
Source Ready（P0 向量完成）
    → 可选自动 / 手动「深度抽取」
    → 按 Document 抽样或全文切片喂 ExtractModel（JSON 严格模式）
    → 写 KnowledgeEntity / KnowledgeRelation（带 EvidenceChunkId）
    → Upsert Neo4j
    → ExtractJob Ready
```

原则与 P0 一致：

- **抽取失败不阻断向量问答**（降级为纯 RAG）  
- 证据必须回挂 `chunk_id`，前端引用面板可跳转原文  

### 1.5 检索与问答编排

在 `KnowledgeService.RetrieveAsync` / `AskAsync` 增加双通道：

1. **向量通道**（现有）Top-K chunks  
2. **图谱通道**：从问题抽实体名 → Cypher 邻域/路径查询 → 序列化为「图谱上下文」  
3. **融合**：提示词同时吃「引用片段 + 图谱子图」；回答格式仍强制 `[n]` 引用 chunk；图谱部分用「实体：… / 关系：…」附言，避免假引用编号  

API 增量（仍在 `api/knowledge`）：

- `GET /spaces/{id}/ontology`  
- `POST /sources/{id}/extract`（入队抽取）  
- `GET /spaces/{id}/entities?q=`  
- `GET /entities/{id}/neighbors`  
- `POST /ask` 增加 `useGraph?: boolean`（默认 true）

### 1.6 前端（KnowledgeWorkspace）

- 左栏资料卡增加「抽取状态」与「深度抽取」按钮  
- 右栏在「引用证据」下增加 Tab：**引用 | 实体**  
- 对话气泡可展示少量实体 chip（点击右栏高亮邻居）  
- **暂不做**完整力导向图谱大屏（P1.5 / P3）；P1 用列表+关系表足够对齐「可答结构问题」

### 1.7 P1 验收标准

- [x] 用 `大坝知识图谱` 相关样例文档入库后，手工/自动抽取能产出 ≥1 个子图  
- [x] 问「主要缺陷 / 加固措施」类问题，答案含实体列表且能点到证据 chunk  
- [x] Neo4j 宕机时，问答自动降级为 P0 纯向量，任务不 Failed  
- [x] 权限仍走 `knowledge.use`，无新菜单模块

### 1.8 P1 主要代码触点

- `Infrastructure/Entities/KnowledgeGraphEntities.cs`  
- `Services/Knowledge/KnowledgeOntologyDefaults.cs`  
- `Services/Knowledge/KnowledgeGraphExtractService.cs`  
- `Services/Knowledge/KnowledgeGraphStore.cs`（Neo4j）  
- `KnowledgeService`：Retrieve/Ask 融合  
- `KnowledgeIngestWorker`：处理 ExtractJob  
- `docker-compose.yml`：`neo4j`  
- `KnowledgeWorkspace.vue`：抽取状态 + 实体 Tab  

---

## P2 — OCR / 复杂版式解析

### 2.1 目标体验

扫描版鉴定报告、纯图片 PPT（资料夹里大体积「水跃中枢」演示稿即此类）上传后：

- 不再只能 Failed / 空文本  
- 产出 Markdown（含标题层级、表格尽量还原）→ **复用 P0 分块向量 + P1 抽取**

### 2.2 策略（对齐资料中的 MinerU 路线）

| 输入 | P2 策略 |
|------|---------|
| 可选中文本的 PDF/Office | 继续走现有 Parser（快路径） |
| 扫描 PDF / 图片页 PPT | 走 **DocumentLayout** 管道：版面分析 + OCR → MD |
| 已是 MD/TXT | 跳过 |

实现建议（按侵入性从低到高选一）：

1. **推荐**：Sidecar 服务 `knowledge-parse`（Python：MinerU 或等价），API 用 HttpClient 调用；C# 只编排  
2. 备选：本机 CLI（配置 `Knowledge:MinerUCliPath`）  
3. 不推荐：在 ASP.NET 进程内嵌重型 OCR  

### 2.3 挂接现有 Ingest

```text
Upload
  → Mime/启发式判定 NeedOcr
  → Status=Parsing
  → 调用 Parse Sidecar → fulltext.md 落盘 StorageRoot
  → 后续与今天完全相同：Chunk → Extract(分类) → Embed → Qdrant
  → （可选）自动入队 P1 Graph Extract
```

新增 Source 字段/标志：`ParseEngine = Native|LayoutOcr`，`OcrPageCount`，失败原因区分「无文本」vs「OCR 服务不可用」。

### 2.4 配置

```json
"LayoutParse": {
  "Enabled": false,
  "BaseUrl": "http://localhost:8095",
  "TimeoutSeconds": 600,
  "FallbackNative": true
}
```

`FallbackNative=true`：OCR 挂了仍尝试 PdfPig；都失败才 Failed。

### 2.5 前端

- 上传提示：「扫描件将走版面 OCR，耗时更长」  
- 任务进度步骤增加 `ocr` / `layout`  
- 资料详情可预览生成的 `fulltext.md` 前几屏（便于质检）

### 2.6 P2 验收标准

- [x] Sidecar 骨架 `tools/knowledge-parse` + `LayoutOcrClient` + `KnowledgeModalityRouter` 已接线
- [x] 父子块 / 页码 / 时间戳 provenance 与「知识资料」页预览；问答页引用溯源 + 配图
- [x] 可配置多模态嵌入双集合融合（`MultimodalEmbed`，默认关闭）
- [ ] 任选一份扫描感强的 PDF，启用 MinerU 后 chunkCount > 0 且图注绑定页上下文（生产 OCR 引擎联调）
- [x] OCR 服务关闭时有降级/明确错误，不拖垮 API 进程
- [x] 音视频 Whisper 段保留 StartMs/EndMs 父子结构

### 2.7 P2 主要代码触点

- `Services/Knowledge/LayoutOcrClient.cs`  
- `IDocumentParser` 前增加 `IKnowledgeParseRouter`  
- `docker/` 或 `tools/knowledge-parse/` Sidecar  
- `KnowledgeOptions.LayoutParse`  
- Worker 进度步骤与 UI  

---

## 与「水跃中枢」能力映射

| 资料描述 | 落点阶段 |
|----------|----------|
| 文档→MD→NER/三元组→Neo4j | **P1** |
| 向量库 + 图谱混合问答 / LightRAG 类 | **P1**（先自研融合，不绑死 LightRAG 品牌） |
| MinerU / 扫描 OCR / 表格还原 | **P2** |
| 前端录入·列表·问答 | P0 已有雏形；P1 补实体面板 |
| 图谱力导向大屏 | P1 不做，标为 **P3** |
| CAD / 遥感 / BIM 语义 | **P3** |
| 冲突检测、增量校验、版本管理 | P1 末或 P3（先做抽取幂等与 Source 级重建） |

---

## 风险与对策

| 风险 | 对策 |
|------|------|
| 本机 7B 抽三元组质量不足 | 本体约束 JSON Schema；允许 HyunAPI 更大模型只用于 Extract；人工「确认实体」可二期 |
| Neo4j 运维成本 | Compose 一键；`Graph:Enabled=false` 时整条图谱短路 |
| OCR 显存/耗时 | Sidecar 队列化；按页限流；大 PPT 先抽文本层再决定是否 OCR |
| 与翻译 Qdrant 混用 | 继续独立 collection + `user_id`/`space_id` |
| 范围膨胀到数字孪生 | 路线图冻结 P3 之前不接 CAD/BIM |

---

## 建议落地顺序（执行清单）

### P1 迭代切片

1. Ontology 种子 + SQL 表 + 配置开关  
2. ExtractJob + LLM JSON 抽取（大坝安全模板）写 SQL  
3. Neo4j Upsert + neighbors API  
4. Ask 双通道融合 + 前端实体 Tab  
5. 水务调度第二套本体（可并行）

### P2 迭代切片

1. ParseRouter + LayoutParse 配置与健康检查  
2. Sidecar MVP（PDF 扫描 → MD）  
3. 图片型 PPT/PDF 接入与进度  
4. 与 P1 串联回归（OCR MD → 抽取 → 问答）

---

## 非目标（本路线明确不做）

- 新建独立「水跃」产品线或新菜单模块  
- 替换现有对话 UI 主题  
- P1 同步上线完整图谱可视化编辑器  
- 用商业闭源图谱套件绑定核心路径  

---

## 相关文档

- 现网能力与启动：[`knowledge-rag.md`](./knowledge-rag.md)  
- 推断依据样例：`docs/资料/大坝知识图谱.docx`、`docs/资料/水跃中枢_*.pptx`
