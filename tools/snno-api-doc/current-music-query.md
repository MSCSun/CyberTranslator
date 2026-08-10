# 歌曲查询 API

## 接口说明

歌曲查询用于查询一个或多个歌曲 ID 的生成状态和最终结果。

**接口地址**: `POST /api/music/query`

**计费**: 免费。

## 请求参数

### Headers

| 参数名 | 类型 | 必填 | 说明 |
|---|---|---|---|
| Authorization | string | 是 | Bearer YOUR_API_KEY |
| Content-Type | string | 是 | application/json |

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|---|---|---|---|---|
| model | string | 否 | suno-v5-5 | 模型版本 |
| song_ids | string | 是 | - | 歌曲 ID，多个用英文逗号分隔 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/query \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "song_ids": "clip_id_1,clip_id_2"
  }'
```

## 响应结果

```json
[
  {
    "song_id": "clip_id_1",
    "song_title": "歌曲标题",
    "status": "completed",
    "audio_url": "https://...",
    "video_url": "https://...",
    "cover_url": "https://...",
    "lyrics": "...",
    "style_tags": "Mandopop, acoustic",
    "duration": 180.5,
    "model_version": "suno-v5-5",
    "created_at": "2026-05-21T10:00:00Z"
  }
]
```

## 兼容说明

旧版文档中 `song_ids` 可能写为数组。新版推荐使用逗号分隔字符串，与当前 Create UI 调用方式保持一致。

`song_ids` 必须是真实歌曲 ID。`pending:` 开头的占位 ID（例如人声生成音乐接口返回的 `placeholder_id`）不是最终 `song_id`，不能用于本接口；只查询这类占位 ID 时可能返回空数组 `[]`。
