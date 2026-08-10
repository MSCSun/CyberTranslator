# API 参考

后端基址：`http://localhost:5226`  
Swagger：`http://localhost:5226/swagger`

除标注「公开」外，均需 Header：`Authorization: Bearer {accessToken}`

SignalR 鉴权：连接 URL 追加 `?access_token={accessToken}`

---

## 健康检查

| Method | Path | 认证 | Description |
|--------|------|------|-------------|
| GET | `/api/health` | 公开 | 服务在线状态 |

---

## Auth

| Method | Path | 认证 | Description |
|--------|------|------|-------------|
| POST | `/api/auth/register` | 公开 | 邮箱注册，返回 JWT |
| POST | `/api/auth/login` | 公开 | 登录，返回 JWT |
| POST | `/api/auth/verify-email` | 公开 | 邮箱验证码验证（**占位**，直接返回 verified） |
| POST | `/api/auth/refresh-token` | 公开 | 刷新令牌（**占位**，未持久化校验） |

**Register / Login 请求体示例：**

```json
{
  "email": "demo@cyber.local",
  "password": "Demo@123456",
  "nickName": "Neon Runner"
}
```

---

## User

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/users/me` | 当前用户信息 |
| GET | `/api/users/preferences` | 用户偏好设置 |

---

## Translation

### REST

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/translation/history` | 翻译历史（分页） |
| GET | `/api/translation/favorites` | 收藏译文（分页） |
| POST | `/api/translation/{id}/favorite` | 收藏译文 |
| DELETE | `/api/translation/{id}/favorite` | 取消收藏 |
| POST | `/api/translation/similar` | Qdrant 相似翻译推荐 |
| POST | `/api/translation/feedback` | 纠错反馈（**占位**，未写入 DB） |

### SignalR Hub

**路径：** `/hubs/translation`

| 方向 | 名称 | 说明 |
|------|------|------|
| 客户端 → 服务端 | `StartTranslation` | 发起流式翻译 |
| 服务端 → 客户端 | `TranslationStarted` | 翻译开始 |
| 服务端 → 客户端 | `TranslationChunk` | 流式片段 |
| 服务端 → 客户端 | `TranslationCompleted` | 翻译完成 |
| 服务端 → 客户端 | `TranslationFailed` | 翻译失败 |

**StartTranslation 请求体：**

```json
{
  "sourceText": "Hello world",
  "sourceLang": "en",
  "targetLang": "zh",
  "modelName": "deepseek-r1:8b"
}
```

---

## Phrases（常用语）

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/phrases` | 常用语分页查询 |
| POST | `/api/phrases` | 新增常用语 |
| PUT | `/api/phrases/{id}` | 更新常用语 |
| DELETE | `/api/phrases/{id}` | 删除常用语 |

---

## Models

| Method | Path | 认证 | Description |
|--------|------|------|-------------|
| GET | `/api/models/ollama` | 公开 | Ollama 本地模型列表 |

---

## Model Providers（远程 LLM）

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/model-providers` | 列出远程模型提供商 |
| POST | `/api/model-providers` | 新增提供商 |
| PUT | `/api/model-providers/{id}` | 更新提供商 |
| DELETE | `/api/model-providers/{id}` | 删除提供商 |
| POST | `/api/model-providers/test` | 测试连接 |

> 小说模块的 LLM 调用通过 `ModelRouter` 优先使用已启用的远程 API，否则回退本地 Ollama。

---

## Novel（AI 小说写作）

### 项目类型

| ProjectType | 说明 |
|-------------|------|
| `0` | 创作项目 |
| `1` | 参考库项目（TXT 解析入库） |

参考库 `ParseStatus`：`0` 待解析 · `1` 切割中 · `2` 分析中 · `3` 已完成 · `-1` 失败

### REST 概览

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/novel` | 创作项目列表（`ProjectType=0`） |
| POST | `/api/novel` | 创建项目（旧版，可附带参考 TXT） |
| POST | `/api/novel/create-from-brief` | 详情创建：书名 + 概要 + 风格 |
| POST | `/api/novel/create-from-reference` | 基于参考库二创创建 |
| GET | `/api/novel/{id}` | 项目详情 |
| DELETE | `/api/novel/{id}` | 删除项目 |
| POST | `/api/novel/reference` | 上传 TXT 创建参考库 |
| GET | `/api/novel/reference` | 参考库列表 |
| GET | `/api/novel/reference/{id}` | 参考库详情 |
| POST | `/api/novel/reference/{id}/parse` | 触发参考库解析流水线 |
| GET | `/api/novel/reference/{id}/chapters` | 参考库章节概要 |
| GET | `/api/novel/reference/{id}/characters` | 参考库人物（含 MD） |
| POST | `/api/novel/{id}/parse` | 解析参考小说（旧版单次分析） |
| POST | `/api/novel/{id}/framework` | 生成创意框架 |
| GET | `/api/novel/{id}/characters` | 角色列表 |
| POST | `/api/novel/{id}/characters` | 新增角色 |
| PUT | `/api/novel/{id}/characters/{charId}` | 更新角色 |
| GET | `/api/novel/{id}/chapters` | 章节列表 |
| POST | `/api/novel/{id}/chapters` | 新增章节 |
| PUT | `/api/novel/{id}/chapters/{chapterId}` | 更新章节 |
| GET | `/api/novel/{id}/volumes` | 卷列表 |
| POST | `/api/novel/{id}/volumes` | 新增卷 |
| GET | `/api/novel/{id}/content/{chapterId}` | 章节内容 |
| POST | `/api/novel/{id}/consistency/{chapterId}` | 一致性检查 |
| POST | `/api/novel/{id}/polish/{chapterId}` | 章节润色 |
| GET | `/api/novel/{id}/skill` | 获取写作 SKILL |
| PUT | `/api/novel/{id}/skill` | 更新写作 SKILL |
| POST | `/api/novel/{id}/publish/{chapterId}` | 发布章节 |
| GET | `/api/novel/{id}/exports` | 导出列表 |
| POST | `/api/novel/{id}/export` | 导出小说 |

### SignalR Hub

**路径：** `/hubs/novel`

| 方向 | 名称 | 说明 |
|------|------|------|
| 客户端 → 服务端 | `AnalyzeNovel` | 流式解析分析（创作项目旧版） |
| 客户端 → 服务端 | `ParseReferenceNovel` | 参考库完整解析流水线 |
| 客户端 → 服务端 | `CreateFromReferenceHub` | 二创创建（同 REST create-from-reference） |
| 客户端 → 服务端 | `GenerateCreativeFramework` | 流式生成框架 |
| 客户端 → 服务端 | `GenerateChapterContent` | 流式生成章节 |
| 客户端 → 服务端 | `CheckAndPolishChapter` | 检查并润色 |
| 服务端 → 客户端 | `AnalysisStep` / `AnalysisCompleted` / `AnalysisFailed` | 分析进度 |
| 服务端 → 客户端 | `ContentChunk` / `ContentCompleted` / `ContentFailed` | 内容生成进度 |

---

## 错误响应

REST 错误通常返回 HTTP 4xx/5xx，body 可能含 `message` 字段。前端 `getErrorMessage()` 会优先读取该字段。

SignalR 失败通过 `TranslationFailed` / `AnalysisFailed` / `ContentFailed` 事件传递错误信息。

---

## 相关文档

- [项目文档](./项目文档.md)
- [故障排查指南](./故障排查指南.md)
