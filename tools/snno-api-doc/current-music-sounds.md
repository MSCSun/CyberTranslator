# 音色/声音生成 API

## 接口说明

音色/声音生成用于创建短采样、循环和单次音效，例如转场音效、环境声音、鼓点循环等。

**接口地址**: `POST /api/music/sounds`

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
| description | string | 是 | - | 声音描述 |
| title | string | 否 | - | 标题，不传时可根据描述生成 |
| type | string | 否 | one_shot | 类型，例如 `one_shot` |
| loop | boolean | 否 | false | 是否循环 |
| bpm | number | 否 | - | BPM |
| key | string | 否 | - | 调式；空或 `any` 表示不限 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/sounds \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "description": "cinematic whoosh transition, bright impact",
    "title": "cinematic whoosh",
    "type": "one_shot",
    "loop": false,
    "bpm": 120,
    "key": "C"
  }'
```

## 响应结果

返回歌曲数组，字段同 [新版 API 总览](current-overview.md) 中的通用歌曲返回字段。
