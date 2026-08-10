# 音乐查询 API

## 接口说明

音乐查询接口用于查询音乐生成的状态和结果。由于音乐生成需要一定时间（平均约 60 秒），您需要通过此接口轮询查询生成进度，直到获取最终的音频文件地址。

**接口地址**: `POST /api/music/query`

**计费**: 免费（注意：虽然 model 参数必填，但查询接口不收费）

**平均耗时**: < 1 秒

## 请求参数

### Headers

| 参数名 | 类型 | 必填 | 说明 |
|--------|------|------|------|
| Authorization | string | 是 | Bearer YOUR_API_KEY |
| Content-Type | string | 是 | application/json |

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|--------|------|------|--------|------|
| song_ids | array | 是 | - | 要查询的歌曲 ID 数组，可同时查询多首歌曲 |
| model | string | 是 | - | 模型版本，必填。推荐使用 `suno-v5-5`。注意：查询接口不收费 |

## 请求示例

### 示例 1：查询单首歌曲

```bash
curl -X POST https://www.suno-api.io/api/music/query \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_ids": ["abc123-def456-ghi789"],
    "model": "suno-v5-5"
  }'
```

### 示例 2：批量查询多首歌曲

```bash
curl -X POST https://www.suno-api.io/api/music/query \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_ids": [
      "abc123-def456-ghi789",
      "xyz789-abc123-def456",
      "def456-ghi789-abc123"
    ],
    "model": "suno-v5-5"
  }'
```

## 响应结果

### 成功响应（生成中）

```json
[
  {
    "song_id": "abc123-def456-ghi789",
    "status": "processing",
    "song_title": "春天的歌",
    "description": "一首关于春天的轻快民谣",
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T10:30:00Z"
  }
]
```

### 成功响应（生成完成）

```json
[
  {
    "song_id": "abc123-def456-ghi789",
    "status": "completed",
    "song_title": "春天的歌",
    "description": "一首关于春天的轻快民谣",
    "prompt": "[Verse 1]\n春风吹过田野\n花儿悄悄绽放...",
    "lyrics": "春风吹过田野\n花儿悄悄绽放\n阳光洒在脸上\n温暖了我的心房...",
    "style_tags": "pop, acoustic, cheerful, spring",
    "audio_url": "https://cdn.suno-api.io/audio/abc123.mp3",
    "video_url": "https://cdn.suno-api.io/video/abc123.mp4",
    "cover_url": "https://cdn.suno-api.io/cover/abc123.jpg",
    "duration": 185.6,
    "model_version": "suno-v5-5",
    "generation_type": "create",
    "created_at": "2026-04-22T10:30:00Z"
  }
]
```

### 成功响应（生成失败）

```json
[
  {
    "song_id": "abc123-def456-ghi789",
    "status": "failed",
    "song_title": "春天的歌",
    "error_message": "生成超时，请重试",
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T10:30:00Z"
  }
]
```

### 响应字段说明

| 字段名 | 类型 | 说明 |
|--------|------|------|
| song_id | string | 歌曲唯一标识符 |
| status | string | 生成状态：`pending`（等待中）、`processing`（生成中）、`completed`（已完成）、`failed`（失败） |
| song_title | string | 歌曲标题 |
| description | string | 音乐描述（灵感生成时有） |
| prompt | string | 完整提示词，包含歌词结构（生成完成后才有） |
| lyrics | string | 纯文本歌词，不含结构标记（生成完成后才有） |
| style_tags | string | 音乐风格标签，逗号分隔（生成完成后才有） |
| audio_url | string | 音频文件下载地址（MP3 格式，320kbps）。生成完成后才有 |
| video_url | string | 视频文件下载地址（MP4 格式，1080p）。生成完成后才有 |
| cover_url | string | 封面图片地址（JPG 格式）。生成完成后才有 |
| duration | number | 音频时长（秒）。生成完成后才有 |
| model_version | string | 使用的模型版本 |
| generation_type | string | 生成类型：`create`（灵感生成）、`custom`（自定义生成）、`extend`（扩展） |
| created_at | string | 创建时间（ISO 8601 格式） |
| error_message | string | 错误信息（仅在 status 为 failed 时存在） |

### 错误响应

```json
{
  "success": false,
  "message": "song_ids 参数不能为空",
  "error_code": "INVALID_PARAMETER"
}
```

## 代码示例

### Python

```python
import requests
import time

def query_music(song_ids):
    """查询音乐生成状态"""
    url = "https://www.suno-api.io/api/music/query"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "song_ids": song_ids,
        "model": "suno-v5-5"
    }
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

def wait_for_completion(song_ids, max_wait_time=120, check_interval=5):
    """轮询等待音乐生成完成"""
    start_time = time.time()
    
    while time.time() - start_time < max_wait_time:
        results = query_music(song_ids)
        
        # 检查所有歌曲是否完成
        all_done = all(
            song["status"] in ["completed", "failed"] 
            for song in results
        )
        
        if all_done:
            return results
        
        # 显示进度
        completed = sum(1 for s in results if s["status"] == "completed")
        processing = sum(1 for s in results if s["status"] == "processing")
        pending = sum(1 for s in results if s["status"] == "pending")
        
        print(f"进度: 完成 {completed}, 生成中 {processing}, 等待中 {pending}")
        
        time.sleep(check_interval)
    
    raise TimeoutError("等待超时")

# 使用示例
song_ids = ["abc123-def456-ghi789", "xyz789-abc123-def456"]

try:
    results = wait_for_completion(song_ids)
    
    for song in results:
        if song["status"] == "completed":
            print(f"✓ {song['song_title']}")
            print(f"  音频: {song['audio_url']}")
            print(f"  时长: {song['duration']} 秒")
        else:
            print(f"✗ {song['song_title']}: {song.get('error_message', '生成失败')}")
            
except TimeoutError:
    print("生成超时，请稍后再试")
```

### Node.js

```javascript
const axios = require('axios');

const API_KEY = 'YOUR_API_KEY';
const BASE_URL = 'https://www.suno-api.io';

async function queryMusic(songIds) {
  const response = await axios.post(
    `${BASE_URL}/api/music/query`,
    { 
      song_ids: songIds,
      model: 'suno-v5-5'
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

async function waitForCompletion(songIds, maxWaitTime = 120000, checkInterval = 5000) {
  const startTime = Date.now();
  
  while (Date.now() - startTime < maxWaitTime) {
    const results = await queryMusic(songIds);
    
    // 检查所有歌曲是否完成
    const allDone = results.every(song => 
      song.status === 'completed' || song.status === 'failed'
    );
    
    if (allDone) {
      return results;
    }
    
    // 显示进度
    const completed = results.filter(s => s.status === 'completed').length;
    const processing = results.filter(s => s.status === 'processing').length;
    const pending = results.filter(s => s.status === 'pending').length;
    
    console.log(`进度: 完成 ${completed}, 生成中 ${processing}, 等待中 ${pending}`);
    
    await new Promise(resolve => setTimeout(resolve, checkInterval));
  }
  
  throw new Error('等待超时');
}

// 使用示例
(async () => {
  try {
    const songIds = ['abc123-def456-ghi789', 'xyz789-abc123-def456'];
    const results = await waitForCompletion(songIds);
    
    results.forEach(song => {
      if (song.status === 'completed') {
        console.log(`✓ ${song.song_title}`);
        console.log(`  音频: ${song.audio_url}`);
        console.log(`  时长: ${song.duration} 秒`);
      } else {
        console.log(`✗ ${song.song_title}: ${song.error_message || '生成失败'}`);
      }
    });
  } catch (error) {
    console.error('错误:', error.message);
  }
})();
```

### PHP

```php
<?php

function queryMusic($songIds) {
    $url = "https://www.suno-api.io/api/music/query";
    $data = [
        "song_ids" => $songIds,
        "model" => "suno-v5-5"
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

function waitForCompletion($songIds, $maxWaitTime = 120, $checkInterval = 5) {
    $startTime = time();
    
    while (time() - $startTime < $maxWaitTime) {
        $results = queryMusic($songIds);
        
        // 检查所有歌曲是否完成
        $allDone = true;
        foreach ($results as $song) {
            if ($song['status'] !== 'completed' && $song['status'] !== 'failed') {
                $allDone = false;
                break;
            }
        }
        
        if ($allDone) {
            return $results;
        }
        
        // 显示进度
        $completed = count(array_filter($results, fn($s) => $s['status'] === 'completed'));
        $processing = count(array_filter($results, fn($s) => $s['status'] === 'processing'));
        $pending = count(array_filter($results, fn($s) => $s['status'] === 'pending'));
        
        echo "进度: 完成 $completed, 生成中 $processing, 等待中 $pending\n";
        
        sleep($checkInterval);
    }
    
    throw new Exception('等待超时');
}

// 使用示例
$songIds = ["abc123-def456-ghi789", "xyz789-abc123-def456"];

try {
    $results = waitForCompletion($songIds);
    
    foreach ($results as $song) {
        if ($song['status'] === 'completed') {
            echo "✓ " . $song['song_title'] . "\n";
            echo "  音频: " . $song['audio_url'] . "\n";
            echo "  时长: " . $song['duration'] . " 秒\n";
        } else {
            echo "✗ " . $song['song_title'] . ": " . 
                 ($song['error_message'] ?? '生成失败') . "\n";
        }
    }
} catch (Exception $e) {
    echo "错误: " . $e->getMessage() . "\n";
}
?>
```

## 使用技巧

### 1. 轮询策略

**推荐轮询间隔**:
- 建议每 5-10 秒查询一次
- 不要过于频繁（< 3 秒），避免浪费资源
- 不要间隔过长（> 15 秒），影响用户体验

**超时设置**:
- 建议最长等待 120 秒（2 分钟）
- 超时后可以提示用户稍后再试
- 或者继续轮询，但降低频率

### 2. 批量查询

**优势**:
- 一次请求可查询多首歌曲
- 减少 API 调用次数
- 提高效率

**建议**:
- 每次最多查询 10 首歌曲
- 超过 10 首建议分批查询

### 3. 状态处理

**pending（等待中）**:
- 任务已提交，等待处理
- 继续轮询

**processing（生成中）**:
- 正在生成音乐
- 继续轮询

**completed（已完成）**:
- 生成成功
- 可以下载音频文件
- 停止轮询

**failed（失败）**:
- 生成失败
- 查看 error_message 了解原因
- 停止轮询

### 4. 错误处理

**常见失败原因**:
- 生成超时（服务器繁忙）
- 内容违规（歌词包含不当内容）
- 系统错误

**处理建议**:
- 失败后可以重新提交生成请求
- 检查输入参数是否合理
- 联系技术支持

## 常见问题

### Q: 查询接口收费吗？

A: 不收费。查询接口完全免费，无调用次数限制。

### Q: 多久查询一次比较合适？

A: 建议每 5-10 秒查询一次。过于频繁会浪费资源，间隔过长会影响用户体验。

### Q: 可以同时查询多少首歌曲？

A: 建议每次最多查询 10 首。虽然没有硬性限制，但查询过多可能影响响应速度。

### Q: 生成需要多长时间？

A: 平均约 60 秒。复杂的音乐可能需要更长时间。建议设置 120 秒的超时时间。

### Q: 如果一直是 pending 状态怎么办？

A: 可能是服务器繁忙。建议继续等待或稍后重试。如果长时间（> 5 分钟）仍是 pending，可能是系统问题，请联系技术支持。

### Q: 音频文件链接会过期吗？

A: 音频文件链接长期有效，不会过期。建议保存 audio_url 以便后续使用。

### Q: 可以查询其他用户的歌曲吗？

A: 不可以。只能查询您自己账号生成的歌曲。

### Q: 查询不存在的 song_id 会怎样？

A: 会返回空数组或错误信息。建议检查 song_id 是否正确。

## 相关接口

- [灵感生成 API](./music-create.md) - AI 自动创作音乐
- [自定义生成 API](./music-create-custom.md) - 指定歌词和风格
- [音乐扩展 API](./music-extend.md) - 延长音乐
- [带时间戳歌词 API](./lyrics-timeline.md) - 获取歌词时间轴
