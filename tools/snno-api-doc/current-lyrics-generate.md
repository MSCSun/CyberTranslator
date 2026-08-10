# 歌词生成 API

## 接口说明

歌词生成可根据主题和风格生成歌词文本，可直接用于专业模式生成。

**接口地址**: `POST /api/lyrics/generate`

**计费**: 收费，0.1 元/次。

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
| theme | string | 是 | - | 歌词主题或描述 |
| style | string | 否 | - | 风格要求 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/lyrics/generate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "theme": "关于毕业季和重新出发的中文歌词",
    "style": "流行摇滚，真挚，副歌有记忆点"
  }'
```

## 响应结果

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "lyrics": "[Verse]\n风吹过操场\n我们挥手告别昨天"
  }
}
```

## 兼容说明

旧版文档中的 `theme` 和 `model` 仍可使用。新版推荐同时支持可选 `style` 字段，并以当前响应格式为准。
