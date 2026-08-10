# 灵感模式生成 API

## 接口说明

灵感模式生成适合用一句话描述生成完整歌曲。系统会根据描述自动生成歌词、旋律、编曲和演唱。

**接口地址**: `POST /api/music/create`

**计费**: 收费，当前默认 0.6 元/次。每次通常返回 2 首歌曲，实际扣费以当前后台价格配置为准。

**推荐模型**: `suno-v5-5`

## 请求参数

### Headers

| 参数名 | 类型 | 必填 | 说明 |
|---|---|---|---|
| Authorization | string | 是 | Bearer YOUR_API_KEY |
| Content-Type | string | 是 | application/json |

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|---|---|---|---|---|
| description | string | 是 | - | 歌曲描述，支持中英文 |
| model | string | 否 | suno-v5-5 | 模型版本 |
| instrumental | boolean | 否 | false | 是否纯音乐 |
| wait_completion | boolean | 否 | false | 是否等待生成完成后再返回 |

## 请求示例

```bash
curl -X POST https://www.suno-api.io/api/music/create \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "model": "suno-v5-5",
    "description": "一首轻快的中文流行歌，关于夏天海边",
    "instrumental": false,
    "wait_completion": false
  }'
```

## 响应结果

返回歌曲数组，通常包含 2 条任务或歌曲。

```json
[
  {
    "song_id": "clip_id",
    "song_title": "夏日海风",
    "status": "pending",
    "description": "一首轻快的中文流行歌，关于夏天海边",
    "audio_url": "",
    "cover_url": "",
    "video_url": "",
    "model_version": "suno-v5-5",
    "generation_type": "generate",
    "created_at": "2026-05-21T10:00:00Z"
  }
]
```

## 下一步

如果返回时歌曲还未完成，请使用 [歌曲查询 API](current-music-query.md) 查询最终结果。

## Node/Electron 接入案例

如果在 Electron 主进程、Node.js 服务端或桌面客户端中对接普通生成，推荐按下面的流程实现：

1. 调用 `POST /api/music/create` 创建生成任务。
2. 从响应里读取 `song_id` 或 `id`。
3. 每隔 2 秒调用 `POST /api/music/query` 查询状态。
4. 查询结果中出现 `audio_url` 后，认为生成完成。

不要继续使用旧路径 `POST /api/generate` 或 `GET /api/clip?id=...`，这些不是当前推荐的公开接入路径。

```js
const http = require('http');
const https = require('https');

const BASE_URL = 'https://www.suno-api.io';
const MODEL = 'suno-v5-5';
const POLL_INTERVAL_MS = 2000;
const MAX_POLL_ATTEMPTS = 60;

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

function requestJson(urlString, apiKey, body) {
  const url = new URL(urlString);
  const transport = url.protocol === 'https:' ? https : http;
  const payload = JSON.stringify(body);

  return new Promise((resolve, reject) => {
    const req = transport.request(
      {
        method: 'POST',
        hostname: url.hostname,
        port: url.port || undefined,
        path: `${url.pathname}${url.search}`,
        headers: {
          Authorization: `Bearer ${apiKey}`,
          'Content-Type': 'application/json',
          'Content-Length': Buffer.byteLength(payload),
        },
      },
      (res) => {
        let raw = '';

        res.setEncoding('utf8');
        res.on('data', (chunk) => {
          raw += chunk;
        });
        res.on('end', () => {
          const data = raw ? JSON.parse(raw) : {};

          if (!res.statusCode || res.statusCode < 200 || res.statusCode >= 300) {
            reject(new Error(`Suno API request failed: HTTP ${res.statusCode} ${raw}`));
            return;
          }

          resolve(data);
        });
      }
    );

    req.on('error', reject);
    req.write(payload);
    req.end();
  });
}

function getPayload(response) {
  return response && response.data !== undefined ? response.data : response;
}

function toSongList(payload) {
  if (Array.isArray(payload)) return payload;
  if (Array.isArray(payload?.songs)) return payload.songs;
  if (Array.isArray(payload?.clips)) return payload.clips;
  return payload ? [payload] : [];
}

function collectSongIds(createResponse) {
  return toSongList(getPayload(createResponse))
    .map((song) => song.song_id || song.id)
    .filter(Boolean);
}

async function generateSunoSong({ apiKey, description, instrumental = false }) {
  const createResponse = await requestJson(`${BASE_URL}/api/music/create`, apiKey, {
    description,
    model: MODEL,
    instrumental,
    wait_completion: false,
  });

  const songIds = collectSongIds(createResponse);
  if (songIds.length === 0) {
    throw new Error(`Suno API did not return song ids: ${JSON.stringify(createResponse)}`);
  }

  for (let attempt = 0; attempt < MAX_POLL_ATTEMPTS; attempt += 1) {
    await sleep(POLL_INTERVAL_MS);

    const queryResponse = await requestJson(`${BASE_URL}/api/music/query`, apiKey, {
      song_ids: songIds,
      model: MODEL,
    });

    const songs = toSongList(getPayload(queryResponse));
    const completed = songs.find((song) => song.audio_url);

    if (completed) {
      return {
        audioUrl: completed.audio_url,
        title: completed.song_title || completed.title || 'Suno Song',
        duration: completed.duration,
      };
    }

    const allFailed = songs.length > 0 && songs.every((song) =>
      ['failed', 'error', 'rejected'].includes(String(song.status || '').toLowerCase())
    );

    if (allFailed) {
      throw new Error(`Suno generation failed: ${JSON.stringify(songs)}`);
    }
  }

  throw new Error('Suno generation timed out after 120 seconds. Please query again later.');
}

// Usage:
// generateSunoSong({
//   apiKey: process.env.SUNO_API_KEY,
//   description: 'A bright pop song about the ocean in summer',
// }).then(console.log).catch(console.error);
```

实际项目中建议把 API Key 放在服务端环境变量、桌面客户端设置或安全存储中，不要写进前端代码，也不要提交到代码仓库。
