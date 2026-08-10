# WAV 生成/获取 API

## 接口说明

WAV 接口用于为已有歌曲生成或获取 WAV 无损音频地址。

**接口地址**: `POST /api/music/wav`

**计费**: 免费。该接口用于生成或获取已有歌曲的 WAV 地址，不扣除额度。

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
| audioId | string | 是 | - | 歌曲 ID |
| maxAttempts | number | 否 | 24 | 最大轮询次数 |
| intervalSeconds | number | 否 | 5 | 轮询间隔秒数 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/wav \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "audioId": "clip_id",
    "maxAttempts": 24,
    "intervalSeconds": 5
  }'
```

## 响应结果

```json
{
  "code": 200,
  "message": "success",
  "data": {
    "audioId": "clip_id",
    "status": "complete",
    "wavUrl": "https://example.com/audio.wav"
  }
}
```

## 注意事项

WAV 生成和查询必须使用歌曲的原始生成账号。系统会先根据 `song_account_mapping` 查找歌曲和账号的绑定关系，再使用该账号向上游请求 WAV。

如果歌曲缺少原账号映射，或者原账号暂时不可用，接口会返回 `409`，不会随机切换到其它账号重试。这样可以避免“偶尔成功、偶尔失败”的不稳定行为，也避免其它账号触发上游 `Not allowed` 权限错误。
