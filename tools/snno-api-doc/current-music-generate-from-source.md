# 基于源 clip 翻唱 API

## 接口说明

基于源 clip 翻唱用于复用已经上传或已有的源 clip，并基于它生成新的翻唱版本。

**接口地址**: `POST /api/music/generate-from-source`

**计费**: 收费，当前默认 0.6 元/次。上传源音频本身免费，基于源 clip 生成翻唱时收费；实际扣费以当前后台价格配置为准。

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
| sourceClipId | string | 是 | - | 源 clip ID |
| sourceAudioUrl | string | 否 | - | 源音频 URL |
| sourceTitle | string | 否 | - | 源音频标题 |
| prompt | string | 否 | - | 新歌词或创作方向 |
| customMode | boolean | 否 | true | 是否使用专业模式 |
| style | string | 否 | - | 风格标签 |
| title | string | 否 | - | 标题 |
| negativeTags | string | 否 | - | 负向风格 |
| instrumental | boolean | 否 | false | 是否纯音乐 |
| waitAudio | boolean | 否 | false | 是否等待音频完成 |
| vocalGender | string | 否 | - | 演唱性别 |
| lyricsMode | string | 否 | - | 歌词模式 |
| weirdnessConstraint | number | 否 | - | 随机度 |
| styleWeight | number | 否 | - | 风格影响权重 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/generate-from-source \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "sourceClipId": "uploaded_or_existing_clip_id",
    "sourceAudioUrl": "https://example.com/source.mp3",
    "sourceTitle": "原始音频标题",
    "prompt": "新的歌词或创作方向",
    "customMode": true,
    "style": "Mandopop, warm vocal",
    "title": "翻唱标题",
    "negativeTags": "noise",
    "instrumental": false,
    "waitAudio": false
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
        "song_id": "new_clip_id",
        "song_title": "翻唱标题",
        "status": "pending"
      }
    ],
    "source_update": {}
  }
}
```

## 说明

该接口会尽量处理源 clip 所属账号问题。若源 clip 无法直接使用，服务端可能根据源音频信息重新上传后再生成。
