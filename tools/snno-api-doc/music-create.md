# 灵感生成 API

## 接口说明

灵感生成是最简单的音乐创作方式。您只需提供一句话描述，AI 会自动生成完整的歌曲，包括歌词、旋律、编曲和人声演唱。

**接口地址**: `POST /api/music/create`

**计费**: ¥0.6/次（每次请求通常生成 2 首歌曲）

**平均耗时**: ~60 秒

## 请求参数

### Headers

| 参数名 | 类型 | 必填 | 说明 |
|--------|------|------|------|
| Authorization | string | 是 | Bearer YOUR_API_KEY |
| Content-Type | string | 是 | application/json |

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|--------|------|------|--------|------|
| description | string | 是 | - | 音乐描述，告诉 AI 你想要什么样的音乐。支持中英文，建议 10-200 字 |
| model | string | 是 | - | 模型版本，必填。推荐使用 `suno-v5-5`。支持的版本请参考[模型文档](./models.md) |
| instrumental | boolean | 否 | false | 是否生成纯音乐（无人声）。`true` 为纯音乐，`false` 为带人声演唱 |
| wait_completion | boolean | 否 | false | 是否等待生成完成后再返回。`true` 会阻塞等待（最长 2 分钟），`false` 立即返回任务 ID |

## 请求示例

### 示例 1：基础用法（带人声）

```bash
curl -X POST https://www.suno-api.io/api/music/create \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "description": "一首关于夏天海边的轻快流行歌曲",
    "model": "suno-v5-5"
  }'
```

### 示例 2：生成纯音乐（无人声）

```bash
curl -X POST https://www.suno-api.io/api/music/create \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "description": "舒缓的钢琴背景音乐，适合阅读和工作",
    "model": "suno-v5-5",
    "instrumental": true
  }'
```

### 示例 3：等待生成完成

```bash
curl -X POST https://www.suno-api.io/api/music/create \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "description": "激昂的摇滚音乐，充满力量",
    "model": "suno-v5-5",
    "wait_completion": true
  }'
```

## 响应结果

### 成功响应（wait_completion=false）

返回任务信息，需要通过查询接口获取最终结果。

```json
[
  {
    "song_id": "f8e3a2b1-4c5d-6e7f-8a9b-0c1d2e3f4a5b",
    "status": "pending",
    "song_title": "夏日海风",
    "description": "一首关于夏天海边的轻快流行歌曲",
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T10:30:00Z"
  },
  {
    "song_id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "status": "pending",
    "song_title": "海边的夏天",
    "description": "一首关于夏天海边的轻快流行歌曲",
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T10:30:00Z"
  }
]
```

### 成功响应（wait_completion=true）

等待生成完成后返回完整信息。

```json
[
  {
    "song_id": "f8e3a2b1-4c5d-6e7f-8a9b-0c1d2e3f4a5b",
    "status": "completed",
    "song_title": "夏日海风",
    "description": "一首关于夏天海边的轻快流行歌曲",
    "prompt": "[Verse 1]\n海风轻轻吹过\n带来夏天的味道\n...",
    "lyrics": "海风轻轻吹过\n带来夏天的味道\n阳光洒在沙滩\n我们一起奔跑\n...",
    "style_tags": "pop, upbeat, summer, beach",
    "audio_url": "https://cdn.suno-api.io/audio/f8e3a2b1.mp3",
    "video_url": "https://cdn.suno-api.io/video/f8e3a2b1.mp4",
    "cover_url": "https://cdn.suno-api.io/cover/f8e3a2b1.jpg",
    "duration": 185.6,
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T10:30:00Z"
  },
  {
    "song_id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "status": "completed",
    "song_title": "海边的夏天",
    "audio_url": "https://cdn.suno-api.io/audio/a1b2c3d4.mp3",
    "duration": 192.3,
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T10:30:00Z"
  }
]
```

### 响应字段说明

| 字段名 | 类型 | 说明 |
|--------|------|------|
| song_id | string | 歌曲唯一标识符，用于后续查询 |
| status | string | 生成状态：`pending`（等待中）、`processing`（生成中）、`completed`（已完成）、`failed`（失败） |
| song_title | string | AI 自动生成的歌曲标题 |
| description | string | 您提供的音乐描述 |
| prompt | string | AI 生成的完整提示词（包含歌词结构） |
| lyrics | string | 歌词文本（纯文本格式） |
| style_tags | string | AI 识别的音乐风格标签，逗号分隔 |
| audio_url | string | 音频文件下载地址（MP3 格式，320kbps） |
| video_url | string | 视频文件下载地址（MP4 格式，1080p，带可视化效果） |
| cover_url | string | 封面图片地址（JPG 格式） |
| duration | number | 音频时长（秒） |
| model_version | string | 使用的模型版本 |
| created_at | string | 创建时间（ISO 8601 格式） |
| error_message | string | 错误信息（仅在 status 为 failed 时存在） |

### 错误响应

```json
{
  "success": false,
  "message": "description 参数不能为空",
  "error_code": "INVALID_PARAMETER"
}
```

## 代码示例

### Python

```python
import requests
import time

def create_music(description, instrumental=False):
    """创建音乐"""
    url = "https://www.suno-api.io/api/music/create"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "description": description,
        "model": "suno-v5-5",
        "instrumental": instrumental
    }
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

def query_music(song_ids):
    """查询音乐生成状态"""
    url = "https://www.suno-api.io/api/music/query"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {"song_ids": song_ids}
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

# 使用示例
songs = create_music("一首温暖的民谣，关于回家的路")
song_ids = [song["song_id"] for song in songs]
print(f"已创建 {len(songs)} 首歌曲，ID: {song_ids}")

# 轮询等待生成完成
while True:
    results = query_music(song_ids)
    completed = [s for s in results if s["status"] == "completed"]
    
    if len(completed) == len(song_ids):
        print("所有歌曲生成完成！")
        for song in completed:
            print(f"- {song['song_title']}: {song['audio_url']}")
        break
    
    print(f"生成中... ({len(completed)}/{len(song_ids)})")
    time.sleep(5)
```

### Node.js

```javascript
const axios = require('axios');

const API_KEY = 'YOUR_API_KEY';
const BASE_URL = 'https://www.suno-api.io';

async function createMusic(description, instrumental = false) {
  const response = await axios.post(
    `${BASE_URL}/api/music/create`,
    {
      description,
      model: 'suno-v5-5',
      instrumental
    },
    {
      headers: {
        'Authorization': `Bearer ${API_KEY}`,
        'Content-Type': 'application/json'
      }
    }
  );
  return response.data;
}

async function queryMusic(songIds) {
  const response = await axios.post(
    `${BASE_URL}/api/music/query`,
    { song_ids: songIds },
    {
      headers: {
        'Authorization': `Bearer ${API_KEY}`,
        'Content-Type': 'application/json'
      }
    }
  );
  return response.data;
}

async function waitForCompletion(songIds, maxWaitTime = 120000) {
  const startTime = Date.now();
  
  while (Date.now() - startTime < maxWaitTime) {
    const songs = await queryMusic(songIds);
    const allCompleted = songs.every(s => 
      s.status === 'completed' || s.status === 'failed'
    );
    
    if (allCompleted) {
      return songs;
    }
    
    await new Promise(resolve => setTimeout(resolve, 5000));
  }
  
  throw new Error('生成超时');
}

// 使用示例
(async () => {
  try {
    const songs = await createMusic('欢快的电子音乐，适合健身');
    const songIds = songs.map(s => s.song_id);
    console.log(`已创建 ${songs.length} 首歌曲`);
    
    const completed = await waitForCompletion(songIds);
    console.log('生成完成！');
    completed.forEach(song => {
      console.log(`- ${song.song_title}: ${song.audio_url}`);
    });
  } catch (error) {
    console.error('错误:', error.message);
  }
})();
```

### PHP

```php
<?php

function createMusic($description, $instrumental = false) {
    $url = "https://www.suno-api.io/api/music/create";
    $data = [
        "description" => $description,
        "model" => "suno-v5-5",
        "instrumental" => $instrumental
    ];
    
    $ch = curl_init($url);
    curl_setopt($ch, CURLOPT_RETURNTRANSFER, true);
    curl_setopt($ch, CURLOPT_POST, true);
    curl_setopt($ch, CURLOPT_POSTFIELDS, json_encode($data));
    curl_setopt($ch, CURLOPT_HTTPHEADER, [
        "Authorization: Bearer YOUR_API_KEY",
        "Content-Type: application/json"
    ]);
    
    $response = curl_exec($ch);
    curl_close($ch);
    
    return json_decode($response, true);
}

// 使用示例
$songs = createMusic("浪漫的爵士乐，适合晚餐");
foreach ($songs as $song) {
    echo "歌曲ID: " . $song['song_id'] . "\n";
    echo "标题: " . $song['song_title'] . "\n";
}
?>
```

## 使用技巧

### 1. 如何写好 description

**好的描述示例**：
- ✅ "一首轻快的流行歌曲，关于青春和梦想，带有吉他和钢琴"
- ✅ "舒缓的爵士乐，适合咖啡厅，萨克斯风为主"
- ✅ "激昂的摇滚音乐，电吉他solo，充满力量感"

**不好的描述示例**：
- ❌ "好听的歌" （太模糊）
- ❌ "音乐" （没有任何信息）
- ❌ 超过 500 字的长篇描述（太冗长）

### 2. 描述要素

一个好的描述通常包含：
- **风格/类型**: 流行、摇滚、爵士、电子、民谣等
- **情绪/氛围**: 欢快、舒缓、激昂、浪漫、悲伤等
- **乐器**: 吉他、钢琴、小提琴、萨克斯等
- **场景/用途**: 咖啡厅、健身、学习、派对等

### 3. 纯音乐 vs 带人声

- **纯音乐** (`instrumental: true`): 适合背景音乐、视频配乐、工作学习
- **带人声** (`instrumental: false`): 适合完整歌曲、MV、音乐作品

### 4. 模型选择

- **suno-v5-5**: 最新版本，音质最佳，推荐使用
- **suno-v4/v4-5**: 音质优秀，速度较快
- **suno-v3.5**: 稳定版本

详细的模型对比请参考[模型文档](./models.md)

## 常见问题

### Q: 每次请求为什么返回 2 首歌曲？

A: 为了给您更多选择，AI 会基于同一个描述生成 2 首不同风格的歌曲。您可以选择最喜欢的一首使用。

### Q: 生成需要多长时间？

A: 平均约 60 秒。复杂的音乐可能需要更长时间。建议使用异步方式，通过查询接口获取结果。

### Q: 可以指定歌词吗？

A: 灵感生成不支持指定歌词，AI 会自动创作。如需自定义歌词，请使用 [自定义生成 API](./music-create-custom.md)。

### Q: 生成的音乐版权归谁？

A: 您拥有生成音乐的使用权，可用于商业用途。详见服务条款。

### Q: 可以生成多长的音乐？

A: 默认生成 2-3 分钟的完整歌曲。如需更长，可使用 [音乐扩展 API](./music-extend.md)。

## 相关接口

- [自定义生成 API](./music-create-custom.md) - 指定歌词和风格
- [音乐查询 API](./music-query.md) - 查询生成状态
- [音乐扩展 API](./music-extend.md) - 延长音乐
