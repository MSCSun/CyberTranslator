# 风格增强 API

## 接口说明

风格增强用于把简短风格标签扩展成更完整、更适合 Suno 生成的风格描述。

**接口地址**: `POST /api/music/boost-style`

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
| originalTags | string | 否 | - | 原始风格标签 |
| style | string | 否 | - | 原始风格标签，和 `originalTags` 二选一 |
| instrumental | boolean | 否 | false | 是否按纯音乐方向增强 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/boost-style \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "originalTags": "pop, piano, male vocal",
    "style": "pop, piano, male vocal",
    "instrumental": false
  }'
```

## 响应结果

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "originalTags": "pop, piano, male vocal",
    "instrumental": false,
    "upsampledStyle": "Mandopop, expressive male vocal, warm piano ballad...",
    "requestId": "request_id"
  }
}
```
