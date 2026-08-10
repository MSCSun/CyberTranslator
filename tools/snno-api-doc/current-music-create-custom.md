# 专业模式生成 API

## 接口说明

专业模式适合已经有歌词、风格和标题的场景。您可以指定歌词、风格标签、歌曲标题、纯音乐模式和负向风格。

**接口地址**: `POST /api/music/create/custom`

**计费**: 收费，当前默认 0.6 元/次。每次通常返回 2 首歌曲，实际扣费以当前后台价格配置为准。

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
| lyrics | string | 否 | - | 歌词。纯音乐时可为空或传极短占位文本 |
| style_tags | string | 是 | - | 风格标签 |
| song_title | string | 否 | - | 歌曲标题 |
| instrumental | boolean | 否 | false | 是否纯音乐 |
| negative_tags | string | 否 | - | 不希望出现的风格或效果 |
| wait_completion | boolean | 否 | false | 是否等待生成完成后再返回 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/create/custom \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "lyrics": "[Verse]\n夜色落在海面上\n晚风轻轻经过窗",
    "style_tags": "Mandopop, acoustic guitar, warm male vocal",
    "song_title": "海边的晚风",
    "instrumental": false,
    "negative_tags": "noise, low quality",
    "wait_completion": false
  }'
```

## 响应结果

返回歌曲数组，字段同 [灵感模式生成 API](current-music-create.md)。

## 兼容说明

旧版文档已经包含本接口。新版补充了 `negative_tags` 等字段。老用户原有请求仍可继续使用。
