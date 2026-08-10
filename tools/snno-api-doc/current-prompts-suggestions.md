# 灵感提示词 API

## 接口说明

灵感提示词接口用于获取随机歌曲描述灵感和歌词主题灵感，适合做“随机灵感”按钮。

**接口地址**: `POST /api/prompts/suggestions`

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

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/prompts/suggestions \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5"
  }'
```

## 响应结果

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "prompts": [
      "A dreamy synth-pop track about city lights after rain"
    ],
    "lyrics_prompts": [
      "写一首关于夜晚、重逢和遗憾的中文歌词"
    ]
  }
}
```

## 字段说明

| 字段 | 类型 | 说明 |
|---|---|---|
| prompts | string[] | 歌曲描述灵感 |
| lyrics_prompts | string[] | 歌词主题灵感 |
