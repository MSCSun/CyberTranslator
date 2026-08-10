# 音乐扩展 API

## 接口说明

音乐扩展功能允许您延长已生成的音乐。您可以指定从哪个时间点开始扩展，AI 会基于原有音乐的风格和旋律继续创作，生成更长的版本。

**接口地址**: `POST /api/music/extend`

**计费**: ¥0.6/次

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
| song_id | string | 是 | - | 要扩展的歌曲 ID，从生成接口返回的 `song_id` 获取 |
| description | string | 是 | - | 扩展描述，告诉 AI 如何继续创作。支持中英文，建议 10-100 字 |
| model | string | 是 | - | 模型版本，必填。推荐使用 `suno-v5-5`。支持的版本请参考[模型文档](./models.md) |
| start_time | integer | 否 | - | 从第几秒开始扩展。不提供时 AI 自动选择合适的扩展点 |

## 请求示例

### 示例 1：基础扩展（自动选择扩展点）

```bash
curl -X POST https://www.suno-api.io/api/music/extend \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_id": "abc123-def456-ghi789",
    "description": "继续演奏，加入更多乐器，营造高潮氛围",
    "model": "suno-v5-5"
  }'
```

### 示例 2：指定扩展起点

```bash
curl -X POST https://www.suno-api.io/api/music/extend \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_id": "abc123-def456-ghi789",
    "description": "从副歌部分继续，保持欢快的节奏",
    "model": "suno-v5-5",
    "start_time": 120
  }'
```

### 示例 3：风格变化扩展

```bash
curl -X POST https://www.suno-api.io/api/music/extend \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_id": "abc123-def456-ghi789",
    "description": "转为更舒缓的风格，加入钢琴独奏",
    "model": "suno-v5-5"
  }'
```

## 响应结果

### 成功响应

```json
[
  {
    "song_id": "xyz789-abc123-def456",
    "status": "pending",
    "song_title": "春天的歌 (Extended)",
    "description": "继续演奏，加入更多乐器，营造高潮氛围",
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T12:00:00Z"
  }
]
```

### 成功响应（生成完成后）

通过查询接口获取完成后的结果：

```json
[
  {
    "song_id": "xyz789-abc123-def456",
    "status": "completed",
    "song_title": "春天的歌 (Extended)",
    "description": "继续演奏，加入更多乐器，营造高潮氛围",
    "audio_url": "https://cdn.suno-api.io/audio/xyz789.mp3",
    "video_url": "https://cdn.suno-api.io/video/xyz789.mp4",
    "cover_url": "https://cdn.suno-api.io/cover/xyz789.jpg",
    "duration": 285.4,
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T12:00:00Z"
  }
]
```

### 响应字段说明

| 字段名 | 类型 | 说明 |
|--------|------|------|
| song_id | string | 扩展后的新歌曲 ID（与原歌曲 ID 不同） |
| status | string | 生成状态：`pending`、`processing`、`completed`、`failed` |
| song_title | string | 歌曲标题（通常会添加 Extended 后缀） |
| description | string | 您提供的扩展描述 |
| audio_url | string | 音频文件地址（生成完成后才有） |
| video_url | string | 视频文件地址（生成完成后才有） |
| cover_url | string | 封面图片地址（生成完成后才有） |
| duration | number | 扩展后的音频总时长（秒） |
| model_version | string | 模型版本 |
| created_at | string | 创建时间 |
| error_message | string | 错误信息（失败时） |

### 错误响应

```json
{
  "success": false,
  "message": "song_id 不存在或音乐尚未生成完成",
  "error_code": "INVALID_SONG_ID"
}
```

## 代码示例

### Python

```python
import requests
import time

def extend_music(song_id, description, start_time=None):
    """扩展音乐"""
    url = "https://www.suno-api.io/api/music/extend"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "song_id": song_id,
        "description": description,
        "model": "suno-v5-5"
    }
    if start_time is not None:
        data["start_time"] = start_time
    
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
original_song_id = "abc123-def456-ghi789"
extended = extend_music(
    song_id=original_song_id,
    description="继续演奏，加入更多乐器，营造高潮氛围"
)

new_song_id = extended[0]["song_id"]
print(f"扩展任务已创建，新歌曲ID: {new_song_id}")

# 轮询等待生成完成
while True:
    results = query_music([new_song_id])
    song = results[0]
    
    if song["status"] == "completed":
        print(f"扩展完成！")
        print(f"原时长: 假设 180 秒")
        print(f"新时长: {song['duration']} 秒")
        print(f"下载地址: {song['audio_url']}")
        break
    elif song["status"] == "failed":
        print(f"扩展失败: {song.get('error_message', '未知错误')}")
        break
    
    print(f"生成中... 状态: {song['status']}")
    time.sleep(5)
```

### Node.js

```javascript
const axios = require('axios');

const API_KEY = 'YOUR_API_KEY';
const BASE_URL = 'https://www.suno-api.io';

async function extendMusic(songId, description, startTime = null) {
  const data = {
    song_id: songId,
    description: description,
    model: 'suno-v5-5'
  };
  
  if (startTime !== null) {
    data.start_time = startTime;
  }
  
  const response = await axios.post(
    `${BASE_URL}/api/music/extend`,
    data,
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

async function waitForCompletion(songId, maxWaitTime = 120000) {
  const startTime = Date.now();
  
  while (Date.now() - startTime < maxWaitTime) {
    const songs = await queryMusic([songId]);
    const song = songs[0];
    
    if (song.status === 'completed') {
      return song;
    } else if (song.status === 'failed') {
      throw new Error(song.error_message || '扩展失败');
    }
    
    await new Promise(resolve => setTimeout(resolve, 5000));
  }
  
  throw new Error('生成超时');
}

// 使用示例
(async () => {
  try {
    const originalSongId = 'abc123-def456-ghi789';
    
    const extended = await extendMusic(
      originalSongId,
      '继续演奏，加入更多乐器，营造高潮氛围'
    );
    
    const newSongId = extended[0].song_id;
    console.log(`扩展任务已创建，新歌曲ID: ${newSongId}`);
    
    const completed = await waitForCompletion(newSongId);
    console.log('扩展完成！');
    console.log(`新时长: ${completed.duration} 秒`);
    console.log(`下载地址: ${completed.audio_url}`);
  } catch (error) {
    console.error('错误:', error.message);
  }
})();
```

### PHP

```php
<?php

function extendMusic($songId, $description, $startTime = null) {
    $url = "https://www.suno-api.io/api/music/extend";
    $data = [
        "song_id" => $songId,
        "description" => $description,
        "model" => "suno-v5-5"
    ];
    
    if ($startTime !== null) {
        $data["start_time"] = $startTime;
    }
    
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

function queryMusic($songIds) {
    $url = "https://www.suno-api.io/api/music/query";
    $data = ["song_ids" => $songIds];
    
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
$originalSongId = "abc123-def456-ghi789";
$extended = extendMusic(
    $originalSongId,
    "继续演奏，加入更多乐器，营造高潮氛围"
);

$newSongId = $extended[0]['song_id'];
echo "扩展任务已创建，新歌曲ID: $newSongId\n";

// 轮询等待生成完成
$maxAttempts = 24;
$attempt = 0;

while ($attempt < $maxAttempts) {
    $results = queryMusic([$newSongId]);
    $song = $results[0];
    
    if ($song['status'] === 'completed') {
        echo "扩展完成！\n";
        echo "新时长: " . $song['duration'] . " 秒\n";
        echo "下载地址: " . $song['audio_url'] . "\n";
        break;
    } elseif ($song['status'] === 'failed') {
        echo "扩展失败: " . ($song['error_message'] ?? '未知错误') . "\n";
        break;
    }
    
    echo "生成中... 状态: " . $song['status'] . "\n";
    sleep(5);
    $attempt++;
}
?>
```

## 使用技巧

### 1. 何时使用音乐扩展

**适用场景**:
- 生成的音乐太短，需要更长的版本
- 想要在原有基础上继续发展音乐
- 需要为视频、活动等创作更长的配乐
- 想要探索音乐的不同发展方向

**不适用场景**:
- 想要完全不同风格的音乐（建议重新生成）
- 原音乐质量不满意（建议重新生成）

### 2. 扩展描述编写

**好的描述示例**:
- ✅ "继续演奏，加入更多乐器，营造高潮氛围"
- ✅ "保持欢快的节奏，加入鼓点和贝斯"
- ✅ "转为更舒缓的风格，逐渐淡出"
- ✅ "重复副歌部分，增强情感表达"

**不好的描述示例**:
- ❌ "继续" （太简单）
- ❌ "更长一点" （没有方向）
- ❌ "完全改变风格，变成摇滚" （变化太大）

### 3. 扩展起点选择

**不指定 start_time**:
- AI 会自动选择合适的扩展点
- 通常在音乐的自然段落处开始
- 推荐大多数情况使用

**指定 start_time**:
- 精确控制从哪个时间点开始扩展
- 适合有明确需求的场景
- 建议选择在小节或段落的开始处（如 60、120、180 秒等）

### 4. 扩展长度

- 每次扩展通常增加 60-120 秒
- 可以对扩展后的音乐再次扩展
- 建议不要连续扩展超过 3 次，以保持音乐质量

## 常见问题

### Q: 扩展后的音乐会保留原有风格吗？

A: 是的。AI 会分析原音乐的风格、旋律、节奏等特征，在扩展时保持一致性。但您也可以通过 description 参数引导 AI 做出一些变化。

### Q: 可以扩展多长？

A: 每次扩展通常增加 60-120 秒。如需更长，可以对扩展后的音乐再次扩展。

### Q: 扩展会修改原音乐吗？

A: 不会。扩展会生成一个新的歌曲 ID，原音乐保持不变。新音乐包含原音乐的内容加上扩展部分。

### Q: 可以只扩展某一段吗？

A: 可以通过 start_time 参数指定从哪个时间点开始扩展。扩展后的音乐会包含从开始到扩展结束的完整内容。

### Q: 扩展失败怎么办？

A: 可能的原因：
- 原歌曲 ID 不存在或尚未生成完成
- 原音乐生成失败
- 扩展描述不合理

建议先通过查询接口确认原音乐状态为 `completed`，然后再进行扩展。

### Q: 扩展需要多长时间？

A: 平均约 60 秒，与生成新音乐的时间相近。

### Q: 可以扩展纯音乐吗？

A: 可以。扩展会保持原音乐的特性，如果原音乐是纯音乐，扩展部分也会是纯音乐。

## 相关接口

- [灵感生成 API](./music-create.md) - AI 自动创作音乐
- [自定义生成 API](./music-create-custom.md) - 指定歌词和风格
- [音乐查询 API](./music-query.md) - 查询生成状态
