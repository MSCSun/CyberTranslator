# 替换段落 API

## 接口说明

替换段落用于对已有歌曲的指定时间段进行局部重生成，适合修正一句歌词或替换某个片段。

**接口地址**: `POST /api/music/replace-section`

**计费**: 收费，当前默认 0.6 元/次。实际扣费以当前后台价格配置为准。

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
| audioId | string | 是 | - | 原歌曲 ID |
| startSeconds | number | 是 | - | 替换开始秒数 |
| endSeconds | number | 是 | - | 替换结束秒数 |
| contextLyrics | string | 否 | - | 完整上下文歌词 |
| contextWindowLyrics | string | 否 | - | 窗口上下文歌词 |
| infillLyrics | string | 是 | - | 替换后的歌词 |
| style | string | 否 | - | 风格标签 |
| title | string | 否 | - | 标题 |
| negativeTags | string | 否 | - | 负向风格 |
| requestedAt | number | 否 | - | 请求时间戳 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/replace-section \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "audioId": "clip_id",
    "startSeconds": 30,
    "endSeconds": 45,
    "contextLyrics": "完整上下文歌词",
    "contextWindowLyrics": "窗口上下文歌词",
    "infillLyrics": "替换后的歌词",
    "style": "Mandopop, acoustic",
    "title": "替换版本",
    "negativeTags": "noise"
  }'
```

## 响应结果

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "clips": [
      {
        "song_id": "replace_clip_id",
        "song_title": "替换版本",
        "status": "pending"
      }
    ],
    "replaceTask": "infill",
    "clipId": "clip_id",
    "source_update": {}
  }
}
```

## 兼容字段

- `audioId` / `audio_id` / `clipId` / `clip_id`
- `startSeconds` / `start_seconds` / `infillStartS` / `infill_start_s`
- `endSeconds` / `end_seconds` / `infillEndS` / `infill_end_s`
- `infillLyrics` / `infill_lyrics` / `replacementLyrics` / `replacement_lyrics`
- `style` / `tags`
- `negativeTags` / `negative_tags`
