# 汇云 API（HyunAPI）项目内说明

> 官方文档入口：[引言 · Apifox](https://hyunapi.apifox.cn/doc-8713534)  
> 文档站点根目录：https://hyunapi.apifox.cn/  
> 本文是 **90 / CyberTranslator** 的本地摘要与接入约定，便于后续会话直接按本文改代码，而不必每次重爬 Apifox。

**维护约定：** 若官方文档与本文冲突，以官方为准，并回写本文；项目内渠道清单见 `apps/desktop/src/config/aiProviderCatalog.ts`。

---

## 1. 服务是什么

汇云 API（文档中亦称「汇云API / HyunAPI」）是 **OpenAI 协议兼容的 AI 聚合中转**：

- 一个 API Key 可调用多厂商模型（OpenAI / Claude / Gemini / DeepSeek / Qwen 等）
- 国内可直连，无需科学上网访问官方源站
- Chat 主协议兼容 OpenAI `chat/completions`
- 另提供绘画、视频、音频、Embeddings 等非 Chat 能力（协议不同，本项目多数尚未接进「模型配置」选填）

官方对比表要点（摘自 [引言](https://hyunapi.apifox.cn/doc-8713534)）：

| 项 | 汇云 API | 官方 OpenAI |
|----|----------|-------------|
| 接口地址 | `https://ai.hyunapi.top` | `https://api.openai.com` |
| 协议 | 兼容各平台接口协议 | OpenAI 官方 |
| 计费 | 折扣价（按令牌分组倍率） | 原价 |

---

## 2. 本项目推荐配置

| 项 | 值 |
|----|-----|
| ProviderName | `HyunAPI` |
| API Base URL | `https://ai.hyunapi.top/v1` |
| 鉴权 | `Authorization: Bearer <API_KEY>` |
| Chat 路径 | `POST {base}/chat/completions` → 实际 `https://ai.hyunapi.top/v1/chat/completions` |
| 配置入口 | 桌面端「系统 → AI 模型配置」；可从渠道资料库选「汇云 API」自动回填 |

后端客户端：`OpenAIChatClient`（`apps/server/CyberTranslator.Api/Services/OpenAIChatClient.cs`）  
路由：`ModelRouter` 按用途（Writing / Translation / …）取用户激活的远程供应商。

### 最小请求示例（官方「发出请求」）

来源：[发出请求](https://hyunapi.apifox.cn/doc-8713536)

```bash
curl https://ai.hyunapi.top/v1/chat/completions \
  -H 'Content-Type: application/json' \
  -H 'Authorization: Bearer YOUR_API_KEY' \
  -d '{
    "model": "gpt-4o",
    "messages": [{"role": "user", "content": "Say this is a test!"}],
    "temperature": 0.7
  }'
```

**Base URL 填写注意（本项目）：**

- 填 `https://ai.hyunapi.top/v1` 或 `https://ai.hyunapi.top` 均可；`OpenAIChatClient.ResolveEndpoint` 会拼 `chat/completions`
- **不要**把完整路径 `.../v1/chat/completions` 填进 Base URL（会被剥离，但易混淆）
- DeepSeek 官方常填 `https://api.deepseek.com`（无 `/v1`）；HyunAPI 建议带 `/v1`，与资料库一致

---

## 3. 令牌分组与费率（影响稳定性 / 价格）

令牌可绑定不同「分组」。分组决定可用模型渠道与倍率。摘要来自 [分组详细表格](https://hyunapi.apifox.cn/doc-8713539)：

| 分组 | 大致费率 | 备注 |
|------|----------|------|
| default 默认 | ×1 | 混合：ChatGPT(AZ) + Claude(逆向) + MJ + 国产 |
| 企业级高可用大模型 | ×1 | 国产 DeepSeek / Qwen |
| 限时特价 | ×0.6 | 国产 + Gemini + ChatGPT(AZ) |
| 纯 AZ | ×1.5 | ChatGPT(AZ) + 部分国产 |
| 逆向 | ×1.4 | GPT / Claude / Gemini / Grok（非官方接口） |
| 官转 | ×3 | 官方渠道为主 |
| 官转 OPENAI / 优质官转 | ×6 ~ ×8 | 更贵、更稳 |
| 优质 / 官转 gemini | ×1 / ×3 | Google 渠道 |
| 官转 / 直连克劳德 | ×6 ~ ×16 | Claude 官方系 |
| Claude code 专属 | ×1.5 | Claude Code |

**项目建议：**

- 写作 / 短篇批量：优先稳定分组；Free / 低额度档注意 **RPM**（本项目已遇过 Free **1 RPM** → HTTP 429）
- 批量任务默认并发保持 **1**
- **全局限流**：`appsettings.json` → `RemoteApi:MinIntervalSeconds`（默认 **62**），两次远程 `chat/completions` 之间强制间隔；流式开流也会排队并在 429 后自动重试
- 付费提高 RPM 后可将 `MinIntervalSeconds` 改为 `0`～`3`
- 单篇短篇可能含多次调用（正文 / 扩写 / 一致性 / 润色），Free 档下完成一篇往往需要数分钟
相关页面：

- [如何新建指定分组的令牌](https://hyunapi.apifox.cn/doc-8713541)
- [分组的特殊性及价格差异](https://hyunapi.apifox.cn/doc-8713540)

---

## 4. 地址与额度查询

来源：[代理接口调用地址](https://hyunapi.apifox.cn/doc-8713542)、[API Key 额度查询](https://hyunapi.apifox.cn/doc-8713543)

| 用途 | 地址 |
|------|------|
| Chat / 兼容 API 主站 | `https://ai.hyunapi.top` |
| OpenAI 兼容前缀 | `https://ai.hyunapi.top/v1` |
| 注册 | `https://ai.hyunapi.top/register` |
| 额度网页查询 | `https://chaxun.wlai.vip/` 、 `https://cx.tpkcur.click/` |
| 其它查询镜像 | `https://cx.zhongzhuan.chat` 等（文档称数据互通） |

控制台侧可能还有：

- `https://ai.hyunapi.top/api/token/search`
- `https://ai.hyunapi.top/api/usage/token/`

（以官网当前为准；本项目暂未封装额度查询 UI。）

---

## 5. 能力地图（Chat vs 非 Chat）

官方 Apifox 侧栏覆盖大量端点。对本项目有意义的分类：

### 5.1 已接入（OpenAI Chat 兼容）

| 能力 | 路径 | 本项目用法 |
|------|------|------------|
| 聊天补全 | `POST /v1/chat/completions` | 翻译、写作、短篇、漫剧脚本、助手、UI 原型等 |
| 流式 SSE | 同上，`stream: true` | 章节生成、短篇流式等 |

资料库可选模型（手维，非实时爬取）：见 `AI_PROVIDER_CATALOG` → `hyunapi`。

### 5.2 协议兼容但本项目另有本地回退

| 能力 | 路径 | 说明 |
|------|------|------|
| Embeddings | `POST /v1/embeddings` | 记忆 / 向量检索当前仍多用本地 Ollama `nomic-embed-text`；勿把 embeddings 流量误判为「写作还在用本地模型」 |

### 5.3 官方有、本项目未接入「模型配置」选填（info_only）

这些在资料库里标为说明项，**不能**当 Chat 模型填进 Writing：

| 能力 | 典型路径 / 说明 |
|------|-----------------|
| 文生图 | `/v1/images/generations`、Ideogram、FLUX 等 |
| Midjourney | 异步任务（非 chat） |
| 视频 | `/v1/aigc-video`、`/v1/image_to_video`、veo / sora / 可灵等 |
| 音频 | `/v1/audio/transcriptions`（Whisper）、`/v1/audio/speech` / TTS |
| 音乐 Suno | 异步；本项目走「音乐提供商」独立配置 |
| Completions 旧接口 | `/v1/completions`（优先用 chat） |

接入新能力时：先查 Apifox 对应 `api-*` 页，再决定是否新建独立 Provider（不要硬塞进 `OpenAIChatClient`）。

---

## 6. 官方文档导航（便于深挖）

文档首页侧栏（节选，完整见 https://hyunapi.apifox.cn/）：

| 页面 | URL |
|------|-----|
| 引言 | https://hyunapi.apifox.cn/doc-8713534 |
| 在线调试说明 | https://hyunapi.apifox.cn/doc-8713535 |
| 发出请求 | https://hyunapi.apifox.cn/doc-8713536 |
| API 快速开始指南 | https://hyunapi.apifox.cn/doc-8713537 |
| 分组详细表格 | https://hyunapi.apifox.cn/doc-8713539 |
| 分组特殊性及价格差异 | https://hyunapi.apifox.cn/doc-8713540 |
| 新建指定分组令牌 | https://hyunapi.apifox.cn/doc-8713541 |
| 代理接口调用地址 | https://hyunapi.apifox.cn/doc-8713542 |
| API Key 额度查询 | https://hyunapi.apifox.cn/doc-8713543 |
| 聊天完成对象 | https://hyunapi.apifox.cn/doc-8713545 |
| Responses API vs Chat API | https://hyunapi.apifox.cn/doc-8713551 |
| Cursor 配置教程（第三方） | https://hyunapi.apifox.cn/doc-8713605 |

接口示例页以 `/api-********` 编号；Chat 相关常见标题含「创建聊天补全（流式/非流）」「列出模型」等。

---

## 7. 本项目代码锚点

| 主题 | 路径 |
|------|------|
| 前端渠道资料库 | `apps/desktop/src/config/aiProviderCatalog.ts` |
| AI 模型设置 UI | `apps/desktop/src/components/system/AiModelSettings.vue` |
| OpenAI 兼容客户端 | `apps/server/CyberTranslator.Api/Services/OpenAIChatClient.cs` |
| 用途路由 | `apps/server/CyberTranslator.Api/Services/ModelRouter.cs` |
| 用途枚举 | `apps/server/CyberTranslator.Api/Services/ModelPurpose.cs` |
| 429 重试 | `apps/server/CyberTranslator.Api/Services/HttpRetryHelper.cs` |
| 短篇批量 | `apps/server/.../ShortStoryBatch/` + `ShortStoryBatchWorkspace.vue` |
| 漫剧脚本 LLM | `DramaScriptService` + 用途 `DramaScript` / `DramaStoryboard` / `DramaCharacter` |
| 漫剧图/视频 Provider | `DramaProviderSettings` + `HyunApiDramaProvider` / Jimeng（独立于 Chat） |

**常见误判：**

1. 日志里出现 `NovelOllamaService` ≠ 一定在用本地 Ollama；远程写作仍可能经该类调 `OpenAIChatClient`
2. `localhost:11434/embeddings` 是向量记忆，不是写作 Chat
3. Free 档 1 RPM + 短篇多轮调用（正文 / 一致性 / 润色 / 扩写）极易 429 — 降并发、拉长间隔、升级额度

---

## 8. 漫剧选型（HyunAPI）

漫剧七阶段：**剧本 → 分镜 → 人物表 → 情绪版 → 分镜图 → 动态 → 合成**。  
原则：**Chat 只做文本结构化**；图/视频/TTS **独立异步接口**，不要塞进 `chat/completions`。

| 阶段 | 推荐 HyunAPI 能力 | 建议模型 / 路径 | 本项目适配 |
|------|-------------------|-----------------|------------|
| 剧本 | Chat | **`grok-4` / `grok-4.5`**（或 `claude-sonnet-4` / `qwen-max`）；`POST /v1/chat/completions` | 用途 `DramaScript`；生成前可选温度 / ExtraHint |
| 分镜细化 | Chat | 同上 | 用途 `DramaStoryboard`；可选 MaxShots |
| 人物表 | Chat | 同上 | 用途 `DramaCharacter` |
| 情绪版 / 分镜静帧 | 文生图 | **`grok-imagine-image` / `grok-imagine-image-pro`**；`POST /v1/images/generations`；竖屏 **9:16**；提示词用**纯中文画面描述**；国内优先 **`response_format=b64_json`**（`imgen.x.ai` URL 常超时） | **已接入** Provider 名 `HyunAPI`（用途 Image）；亦可 Jimeng Seedream |
| 动态镜头 | 图生视频 | **即梦 Seedance**（账号欠费时不可用）；汇云优先 **`MiniMax-Hailuo-2.3`** 专用口 `POST /minimax/v1/video_generation` + `GET /minimax/v1/query/video_generation`；可灵备用 `POST /kling/v1/videos/image2video`。通用口 `/v1/video/generations` 对多数厂商会拒。 | Jimeng Video；HyunAPI Video（已接 MiniMax/可灵专用口） |
| 配音 | TTS | `/v1/audio/speech` 等 | **已接入** `DramaTtsService`（HyunAPI → Windows 系统语音；失败中止，无静音假成功） |
| BGM | Suno 异步 | 音乐模块 Provider | 与漫剧 Chat 分离 |
| 令牌分组 | default / 限时特价 / 官转克劳德 | Free **1 RPM** 不适合连跑七阶段 | 与写作共用 `RemoteApi:MinIntervalSeconds` |

**用途码（系统 → AI 模型配置）：**

| Purpose | 阶段 |
|---------|------|
| `DramaScript` | 生成剧本 / 流式剧本 |
| `DramaStoryboard` | 补充分镜 |
| `DramaCharacter` | 生成人物表 |
| `Drama` | 子用途未配置时的回退 |

**媒体 Provider（漫剧 → 提供商设置，非 Chat 资料库）：** `Image` / `Video`。

**配置 HyunAPI 图/视频（推荐）：**

1. 打开「漫剧 → Provider」，新增两条：`HyunAPI` + 用途 Image、`HyunAPI` + 用途 Video  
2. API 地址：`https://ai.hyunapi.top/v1`；Key：汇云令牌（可与 Chat 同一把）  
3. Image 模型示例：`flux-schnell`（需令牌分组有 FLUX 渠道）；Video 优先用即梦 Seedance（本账号实测 `doubao-seedance-1-0-pro-250528`）；HyunAPI 通用视频口为 `POST /v1/video/generations`（`image_to_video` 当前 404）  
4. TTS：`POST /v1/audio/speech`，模型 `tts-1`（本账号已通）  
5. 生成前参数面板可改画幅 / 尺寸 / 镜头时长；请求走 `DramaMediaOptions`  

实现类：`HyunApiDramaProvider`（独立于 `OpenAIChatClient`）。

---

## 9. 改代码时的检查清单

涉及 HyunAPI / 远程写作时：

1. 读本文 + 必要时打开对应 Apifox 页核对路径与参数  
2. Chat 类改动优先落在 `OpenAIChatClient` / `ModelRouter`，保持 OpenAI 兼容  
3. 新增模型 ID → 同步 `aiProviderCatalog.ts`（手维清单）  
4. 非 Chat（图/视频/音频）→ 独立服务，勿塞进 Chat 用途  
5. 批量 / 长文：考虑 RPM、超时（推理模型建议 600–900s）、字数目标与扩写逻辑  
6. 错误信息保留上游 body 摘要（便于区分 401 / 404 / 429 / 分组无权限）  
7. 漫剧：文本用 Drama* 用途；图/视频用 Drama Provider；生成前参数走 `DramaLlmOptions` / `DramaMediaOptions`

---

## 10. 修订记录

| 日期 | 说明 |
|------|------|
| 2026-07-17 | 初版：据 Apifox 引言/发出请求/分组/地址/额度页 + 本项目接入整理 |
| 2026-07-17 | 增补漫剧选型、用途码与图/视频边界；生成前参数可选 |
| 2026-07-17 | 接入 `HyunApiDramaProvider`（images/generations + image_to_video 等） |
| 2026-07-20 | TTS 走 HyunAPI `/audio/speech`；BGM 成片选择器；禁止 Jimeng/Sidecar/Replicate 静默 Demo 回退 |
| 2026-07-20 | 实测：HyunAPI `tts-1` 可用；`image_to_video`/`aigc-video` 404，通用口为 `/v1/video/generations`；当前令牌分组下可灵/VIDU/Wan 多需专属口或专用 Key。即梦视频可用模型：`doubao-seedance-1-0-pro-250528`（旧 `…-1-5-pro-251215` 对本账号 404） |
| 2026-07-20 | 精致成片：禁画面文字提示、镜头 7–10s、TTS+音效+智能高潮 BGM；合成禁止 `-shortest` 裁镜；成片对话框默认「一键精致」 |
| 2026-07-20 | 图生视频：即梦欠费时改用汇云 **MiniMax-Hailuo-2.3**（`/minimax/v1/video_generation`）与可灵备用（`/kling/v1/videos/image2video`）；三国高潮 7–9 镜已换真 i2v 成片 |
