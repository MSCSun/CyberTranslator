# 人声克隆与指定人声生成 API

> **重要提示：克隆人声可能过期。**
>
> 人声克隆生成的 `voice_id` / `voice_task_id` 不是永久可用资源，可能因上游有效期、账号状态、平台清理或人声状态变化而失效。接入方不要只在首次克隆成功后永久复用本地缓存的人声 ID。
>
> 推荐做法：
>
> - 保存 `voice_task_id`、`voice_id`、`is_available`、`updated_at` 和最近一次生成成功时间。
> - 每次使用已克隆人声生成前，先调用 `GET /api/voice/clone/tasks/{voice_task_id}` 或 `POST /api/voice/clone/tasks/{voice_task_id}/check` 确认 `is_available=true`。
> - 如果接口返回人声不可用、任务不存在、`selected voice is not ready` 等错误，请提示用户重新克隆或重新选择可用人声。
> - 不建议把克隆人声做成“永久资产”承诺给终端用户；应在产品界面中提示“人声可能过期，需要重新校验或重新克隆”。

## 接口说明

本组接口用于创建可复用的人声，并使用该人声生成歌曲。调用方只需要使用平台发放的 API Key，服务端会统一处理任务提交、状态同步、计费和下载。

**认证方式**: `Authorization: Bearer YOUR_API_KEY`

**计费**:

- 人声校验、人声克隆、状态查询、删除、下载：免费。
- 使用已克隆人声生成歌曲：收费，固定 1.2 元/次，每次通常返回 2 个占位任务。

## 调用流程

1. 调用 `POST /api/voice/clone/validate` 上传源人声，获取 `voice_task_id`。
2. 等待或轮询 `GET /api/voice/clone/tasks/{voice_task_id}`，拿到 `validate_info`。
3. 用户按 `validate_info` 朗读并录制验证音频。
4. 调用 `POST /api/voice/clone/tasks/{voice_task_id}/generate` 提交验证音频。
5. 调用 `POST /api/voice/clone/tasks/{voice_task_id}/check` 或继续查询任务，直到 `is_available=true`。
6. 调用 `POST /api/music/generate-with-voice` 使用该人声生成歌曲。
7. 生成接口会先返回占位任务；歌曲生成完成并拿到实际 `song_id` 后，可用下载接口下载单文件或打包文件。

## 人声任务字段

| 字段 | 类型 | 说明 |
|---|---|---|
| `voice_task_id` | number | 平台内的人声任务 ID，后续接口都使用这个 ID |
| `voice_id` | string | 可用于生成歌曲的人声 ID，任务可用后返回 |
| `voice_name` | string | 人声名称 |
| `description` | string | 人声描述 |
| `style` | string | 人声风格 |
| `singer_skill_level` | string | 演唱水平，常用值：`beginner`、`intermediate`、`professional` |
| `language` | string | 源人声语言，例如 `zh`、`en` |
| `validate_info` | string | 需要朗读的验证文本 |
| `validate_status` | string | 校验任务状态 |
| `voice_status` | string | 人声生成状态 |
| `is_available` | boolean | 是否已经可用于生成歌曲 |
| `status` | string | 平台任务状态 |
| `stage` | string | 当前阶段 |
| `error_code` | string | 失败错误码 |
| `error_message` | string | 失败原因 |
| `source_duration_seconds` | number | 源音频时长，单位秒 |
| `created_at` | number | 创建时间戳 |
| `updated_at` | number | 更新时间戳 |
| `completed_at` | number | 完成时间戳 |

## 1. 提交源人声校验

**接口地址**: `POST /api/voice/clone/validate`

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|---|---|---|---|---|
| `voice_url` | string | 否 | - | 源人声音频 URL。与 `file_base64` 二选一 |
| `file_base64` | string | 否 | - | Base64 音频。与 `voice_url` 二选一 |
| `file_name` | string | 否 | - | 文件名，使用 `file_base64` 时建议传入 |
| `voice_name` | string | 否 | 自动生成 | 人声名称 |
| `description` | string | 否 | - | 人声描述 |
| `style` | string | 否 | - | 人声风格 |
| `singer_skill_level` | string | 否 | `beginner` | 演唱水平 |
| `language` | string | 否 | `zh` | 源人声语言 |
| `vocal_start_s` | number | 是 | - | 有效人声开始秒数 |
| `vocal_end_s` | number | 是 | - | 有效人声结束秒数 |
| `source_duration_seconds` | number | 否 | - | 源音频总时长，单位秒 |

> `vocal_end_s - vocal_start_s` 需要满足最短人声片段要求。建议上传清晰、无明显伴奏和噪声的人声录音。

### 请求示例

```bash
curl -X POST https://www.suno-api.io/api/voice/clone/validate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "voice_url": "https://example.com/source-voice.wav",
    "voice_name": "我的中文女声",
    "description": "清亮自然的中文女声",
    "style": "Mandopop",
    "singer_skill_level": "intermediate",
    "language": "zh",
    "vocal_start_s": 1.2,
    "vocal_end_s": 18.5,
    "source_duration_seconds": 20
  }'
```

### 响应示例

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "voice": {
      "voice_task_id": 123,
      "voice_name": "我的中文女声",
      "language": "zh",
      "validate_status": "submitted",
      "is_available": false,
      "status": "validate_submitted",
      "stage": "validate_submitted",
      "created_at": 1780480000,
      "updated_at": 1780480000
    }
  }
}
```

## 2. 查询人声任务

**接口地址**: `GET /api/voice/clone/tasks/{voice_task_id}`

### 请求示例

```bash
curl https://www.suno-api.io/api/voice/clone/tasks/123 \
  -H "Authorization: Bearer YOUR_API_KEY"
```

### 响应示例

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "voice": {
      "voice_task_id": 123,
      "voice_name": "我的中文女声",
      "validate_info": "请朗读这里返回的验证文本",
      "validate_status": "success",
      "is_available": false,
      "status": "validate_ready",
      "stage": "validate_callback"
    }
  }
}
```

## 3. 重新生成验证文本

**接口地址**: `POST /api/voice/clone/tasks/{voice_task_id}/regenerate`

当验证文本不适合朗读或需要重新校验时可调用。

```bash
curl -X POST https://www.suno-api.io/api/voice/clone/tasks/123/regenerate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{}'
```

## 4. 提交验证音频并创建人声

**接口地址**: `POST /api/voice/clone/tasks/{voice_task_id}/generate`

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|---|---|---|---|---|
| `verify_url` | string | 否 | - | 按验证文本朗读的音频 URL。与 `file_base64` 二选一 |
| `file_base64` | string | 否 | - | Base64 验证音频。与 `verify_url` 二选一 |
| `file_name` | string | 否 | - | 文件名，使用 `file_base64` 时建议传入 |
| `voice_name` | string | 否 | 沿用任务名称 | 人声名称 |
| `description` | string | 否 | 沿用任务描述 | 人声描述 |
| `style` | string | 否 | 沿用任务风格 | 人声风格 |
| `singer_skill_level` | string | 否 | 沿用任务设置 | 演唱水平 |

### 请求示例

```bash
curl -X POST https://www.suno-api.io/api/voice/clone/tasks/123/generate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "verify_url": "https://example.com/verify-voice.wav",
    "voice_name": "我的中文女声"
  }'
```

## 5. 检查人声是否可用

**接口地址**: `POST /api/voice/clone/tasks/{voice_task_id}/check`

```bash
curl -X POST https://www.suno-api.io/api/voice/clone/tasks/123/check \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{}'
```

任务可用时响应中的 `is_available` 为 `true`，并返回 `voice_id`。

## 6. 删除人声

**接口地址**: `DELETE /api/voice/clone/voices/{voice_task_id}`

```bash
curl -X DELETE https://www.suno-api.io/api/voice/clone/voices/123 \
  -H "Authorization: Bearer YOUR_API_KEY"
```

### 响应示例

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "voice_task_id": 123,
    "deleted": true
  }
}
```

## 7. 使用已克隆人声生成歌曲

**接口地址**: `POST /api/music/generate-with-voice`

**计费**: 1.2 元/次。

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|---|---|---|---|---|
| `voice_task_id` | number | 是 | - | 已可用的人声任务 ID |
| `voice_id` | string | 否 | - | 可选校验字段；传入时必须和任务中的 `voice_id` 一致 |
| `customMode` | boolean | 否 | false | 是否专业模式 |
| `prompt` | string | 是 | - | 歌词或灵感描述 |
| `style` | string | 否 | - | 风格标签。专业模式建议填写 |
| `title` | string | 否 | - | 歌曲标题 |
| `negativeTags` | string | 否 | - | 负向风格 |
| `instrumental` | boolean | 否 | false | 是否纯音乐。使用人声生成时通常为 false |
| `model` | string | 否 | `suno-v5-5` | 模型版本 |
| `vocalGender` | string | 否 | - | 人声性别偏好 |
| `lyricsMode` | string | 否 | - | 歌词模式 |
| `weirdnessConstraint` | number | 否 | - | 创意强度 |
| `styleWeight` | number | 否 | - | 风格权重 |

### 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/generate-with-voice \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "voice_task_id": 123,
    "customMode": true,
    "prompt": "写一首关于夏夜海边的中文流行歌曲",
    "style": "Mandopop, warm piano, emotional",
    "title": "夏夜海风",
    "negativeTags": "noise, low quality",
    "instrumental": false,
    "model": "suno-v5-5"
  }'
```

### 响应示例

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "client_request_id": "cu_1780480000_abcd1234",
    "items": [
      {
        "placeholder_id": "pending:cu_1780480000_abcd1234:0",
        "client_request_id": "cu_1780480000_abcd1234",
        "client_request_index": 0,
        "status": "submitted",
        "type": "voice_generate",
        "title": "夏夜海风",
        "prompt": "写一首关于夏夜海边的中文流行歌曲"
      },
      {
        "placeholder_id": "pending:cu_1780480000_abcd1234:1",
        "client_request_id": "cu_1780480000_abcd1234",
        "client_request_index": 1,
        "status": "submitted",
        "type": "voice_generate",
        "title": "夏夜海风",
        "prompt": "写一首关于夏夜海边的中文流行歌曲"
      }
    ],
    "pre_consumed_quota": 600000,
    "billing_source": "wallet"
  }
}
```

### 关于占位任务和最终 `song_id`

`generate-with-voice` 是异步生成接口。接口返回成功只表示生成任务已经提交，不表示歌曲已经生成完成。

响应中的关键字段含义：

| 字段 | 说明 |
|---|---|
| `client_request_id` | 本次生成请求的追踪 ID。一次请求通常生成 2 首歌，两个结果都使用同一个 `client_request_id`。 |
| `items[].placeholder_id` | 平台本地占位 ID，格式通常是 `pending:{client_request_id}:{index}`。它不是最终歌曲 ID。 |
| `items[].client_request_index` | 同一次请求中的结果序号，通常为 `0` 和 `1`。 |
| `items[].status` | 提交后的初始状态，例如 `submitted`。后续生成成功或失败以最终任务记录为准。 |

注意：`pending:` 开头的 `placeholder_id` 不能作为最终 `song_id` 使用，也不能直接用于 `/api/music/query` 或下载接口。只用 `pending:*` 调用 `/api/music/query` 时，可能会返回空数组 `[]`，这是因为真实歌曲还没有完成，或占位任务还没有替换成最终歌曲 ID。

错误示例：

```json
{
  "song_ids": "pending:cu_1780480000_abcd1234:0"
}
```

正确流程：

1. 调用 `POST /api/music/generate-with-voice` 提交人声生成音乐任务。
2. 保存响应里的 `client_request_id`、`items[].placeholder_id` 和 `items[].client_request_index`。
3. 轮询 `GET /api/music/generate-with-voice/results?client_request_id=cu_xxx`。
4. 等返回里的 `items[].song_id` 有值且不以 `pending:` 开头后，再调用 `/api/music/query`、`/api/music/download-file` 或 `/api/music/download-all`。

当前版本已新增公开查询接口：

`GET /api/music/generate-with-voice/results?client_request_id=cu_xxx`

它返回当前用户下同一个 `client_request_id` 对应的任务结果，适合客户自助查询最终 `song_id`。返回列表里：

- `song_id` 是真实歌曲 ID；
- `placeholder_id` 仅在任务仍处于占位状态时出现；
- `pending:` 开头的值不能用于 `/api/music/query` 或下载接口。

若你只保存了 `client_request_id` 或 `pending:*` 占位 ID，可以先调用这个结果接口查询；如果还没查到真实 `song_id`，再把 `client_request_id` 发给技术支持协助定位。

### 查询人声生成音乐结果

**接口地址**: `GET /api/music/generate-with-voice/results`

**计费**: 免费。

### Query 参数

| 参数名 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `client_request_id` | string | 是 | `generate-with-voice` 返回的请求追踪 ID |

### 请求示例

```bash
curl -X GET "https://www.suno-api.io/api/music/generate-with-voice/results?client_request_id=cu_1780480000_abcd1234" \
  -H "Authorization: Bearer YOUR_API_KEY"
```

### 生成中响应示例

```json
{
  "success": true,
  "message": "",
  "data": {
    "client_request_id": "cu_1780480000_abcd1234",
    "status": "processing",
    "items": [
      {
        "song_id": "",
        "placeholder_id": "pending:cu_1780480000_abcd1234:0",
        "client_request_id": "cu_1780480000_abcd1234",
        "client_request_index": 0,
        "status": "processing",
        "type": "voice_generate",
        "title": "夏夜海风"
      }
    ]
  }
}
```

### 生成完成响应示例

```json
{
  "success": true,
  "message": "",
  "data": {
    "client_request_id": "cu_1780480000_abcd1234",
    "status": "completed",
    "items": [
      {
        "song_id": "song_abc123",
        "client_request_id": "cu_1780480000_abcd1234",
        "client_request_index": 0,
        "status": "completed",
        "type": "voice_generate",
        "title": "夏夜海风",
        "audio_url": "https://...",
        "image_url": "https://...",
        "duration": 180.5
      }
    ]
  }
}
```

### 顶层 `status` 含义

| 状态 | 说明 |
|---|---|
| `not_found` | 当前用户下还没有查到该 `client_request_id` 的任务记录 |
| `processing` | 至少还有一个结果未完成，继续轮询 |
| `completed` | 所有结果都已完成，可以使用 `song_id` 查询或下载 |
| `partial` | 部分完成、部分失败，可先处理已完成的 `song_id` |
| `failed` | 所有结果失败，查看 `items[].error_message` |

## 8. 下载单个文件

**接口地址**: `POST /api/music/download-file`

### Body 参数

| 参数名 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `song_id` | string | 是 | 歌曲 ID |
| `kind` | string | 是 | 下载类型：`audio`、`cover`、`wav`、`video` |

### 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/download-file \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_id": "song_abc123",
    "kind": "audio"
  }' \
  --output song.mp3
```

响应为文件流，`Content-Type` 和文件名以后端返回为准。

## 9. 打包下载歌曲资源

**接口地址**: `POST /api/music/download-all`

### Body 参数

| 参数名 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `song_id` | string | 是 | 歌曲 ID |

### 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/download-all \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_id": "song_abc123"
  }' \
  --output song.zip
```

打包文件通常包含音频、封面和 `metadata.json`；如果某类资源暂未生成，则不会放入压缩包。

## 常见错误

| message | 说明 |
|---|---|
| `voice audio is required` | 提交源人声时未提供 `voice_url` 或 `file_base64` |
| `invalid voice task id` | 路径中的人声任务 ID 无效 |
| `voice validation is not ready` | 尚未拿到验证文本，不能提交验证音频 |
| `selected voice is not ready` | 选择的人声尚不可用于生成歌曲 |
| `selected voice does not match voice task` | 请求中的 `voice_id` 与任务不一致 |
| `voice task is required` | 生成人声歌曲时缺少 `voice_task_id` |
| `record not found` | 下载或查询的歌曲不属于当前用户，或歌曲 ID 不存在 |
