# 音乐分离 API

## 接口说明

音乐分离功能可以将已生成的音乐分离为人声和伴奏两个独立的音轨。这对于制作卡拉OK、混音、音乐教学等场景非常有用。

**接口地址**: `POST /api/music/separate`

**计费**: `stem_mode=two` 默认 ¥0.6/次；`stem_mode=twelve` 默认 ¥3.0/次

**平均耗时**: ~30 秒

## 请求参数

### Headers

| 参数名 | 类型 | 必填 | 说明 |
|--------|------|------|------|
| Authorization | string | 是 | Bearer YOUR_API_KEY |
| Content-Type | string | 是 | application/json |

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|--------|------|------|--------|------|
| song_id | string | 是 | - | 要分离的歌曲 ID，从生成接口返回的 `song_id` 获取 |

## 请求示例

### 示例 1：分离人声和伴奏

```bash
curl -X POST https://www.suno-api.io/api/music/separate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_id": "abc123-def456-ghi789"
  }'
```

## 响应结果

### 成功响应（提交任务）

```json
{
  "success": true,
  "task_id": "sep-xyz789-abc123",
  "song_id": "abc123-def456-ghi789",
  "status": "pending",
  "message": "音乐分离任务已提交"
}
```

### 成功响应（查询完成后）

通过查询接口获取分离结果：

```json
{
  "success": true,
  "task_id": "sep-xyz789-abc123",
  "song_id": "abc123-def456-ghi789",
  "status": "completed",
  "song_title": "春天的歌",
  "vocals_url": "https://cdn.suno-api.io/stems/abc123-vocals.mp3",
  "instrumental_url": "https://cdn.suno-api.io/stems/abc123-instrumental.mp3",
  "duration": 185.6,
  "created_at": "2026-04-22T12:00:00Z"
}
```

### 响应字段说明

| 字段名 | 类型 | 说明 |
|--------|------|------|
| success | boolean | 请求是否成功 |
| task_id | string | 分离任务 ID，用于查询分离结果 |
| song_id | string | 原歌曲 ID |
| status | string | 分离状态：`pending`（等待中）、`processing`（处理中）、`completed`（已完成）、`failed`（失败） |
| song_title | string | 歌曲标题（完成后才有） |
| vocals_url | string | 人声音轨下载地址（MP3 格式）。完成后才有 |
| instrumental_url | string | 伴奏音轨下载地址（MP3 格式）。完成后才有 |
| duration | number | 音频时长（秒）。完成后才有 |
| created_at | string | 创建时间 |
| error_message | string | 错误信息（失败时） |
| message | string | 提示信息 |

### 错误响应

```json
{
  "success": false,
  "message": "歌曲不存在或尚未生成完成",
  "error_code": "INVALID_SONG_ID"
}
```

## 查询分离结果

分离任务提交后，需要通过查询接口获取结果。可以使用音乐查询接口，传入返回的 `task_id`：

```bash
curl -X POST https://www.suno-api.io/api/music/query \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_ids": ["sep-xyz789-abc123"]
  }'
```

## 代码示例

### Python

```python
import requests
import time

def separate_music(song_id):
    """提交音乐分离任务"""
    url = "https://www.suno-api.io/api/music/separate"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {"song_id": song_id}
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

def query_separation(task_id):
    """查询分离任务状态"""
    url = "https://www.suno-api.io/api/music/query"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {"song_ids": [task_id]}
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()[0]

def wait_for_separation(task_id, max_wait_time=60):
    """等待分离完成"""
    start_time = time.time()
    
    while time.time() - start_time < max_wait_time:
        result = query_separation(task_id)
        
        if result["status"] == "completed":
            return result
        elif result["status"] == "failed":
            raise Exception(result.get("error_message", "分离失败"))
        
        print(f"分离中... 状态: {result['status']}")
        time.sleep(3)
    
    raise TimeoutError("分离超时")

# 使用示例
song_id = "abc123-def456-ghi789"

print("步骤 1: 提交分离任务...")
result = separate_music(song_id)
task_id = result["task_id"]
print(f"任务已提交，task_id: {task_id}")

print("\n步骤 2: 等待分离完成...")
try:
    completed = wait_for_separation(task_id)
    print("\n分离完成！")
    print(f"歌曲: {completed['song_title']}")
    print(f"人声: {completed['vocals_url']}")
    print(f"伴奏: {completed['instrumental_url']}")
except Exception as e:
    print(f"分离失败: {e}")
```

### Node.js

```javascript
const axios = require('axios');

const API_KEY = 'YOUR_API_KEY';
const BASE_URL = 'https://www.suno-api.io';

async function separateMusic(songId) {
  const response = await axios.post(
    `${BASE_URL}/api/music/separate`,
    { song_id: songId },
    {
      headers: {
        'Authorization': `Bearer ${API_KEY}`,
        'Content-Type': 'application/json'
      }
    }
  );
  return response.data;
}

async function querySeparation(taskId) {
  const response = await axios.post(
    `${BASE_URL}/api/music/query`,
    { song_ids: [taskId] },
    {
      headers: {
        'Authorization': `Bearer ${API_KEY}`,
        'Content-Type': 'application/json'
      }
    }
  );
  return response.data[0];
}

async function waitForSeparation(taskId, maxWaitTime = 60000) {
  const startTime = Date.now();
  
  while (Date.now() - startTime < maxWaitTime) {
    const result = await querySeparation(taskId);
    
    if (result.status === 'completed') {
      return result;
    } else if (result.status === 'failed') {
      throw new Error(result.error_message || '分离失败');
    }
    
    console.log(`分离中... 状态: ${result.status}`);
    await new Promise(resolve => setTimeout(resolve, 3000));
  }
  
  throw new Error('分离超时');
}

// 使用示例
(async () => {
  try {
    const songId = 'abc123-def456-ghi789';
    
    console.log('步骤 1: 提交分离任务...');
    const result = await separateMusic(songId);
    const taskId = result.task_id;
    console.log(`任务已提交，task_id: ${taskId}`);
    
    console.log('\n步骤 2: 等待分离完成...');
    const completed = await waitForSeparation(taskId);
    
    console.log('\n分离完成！');
    console.log(`歌曲: ${completed.song_title}`);
    console.log(`人声: ${completed.vocals_url}`);
    console.log(`伴奏: ${completed.instrumental_url}`);
  } catch (error) {
    console.error('错误:', error.message);
  }
})();
```

### PHP

```php
<?php

function separateMusic($songId) {
    $url = "https://www.suno-api.io/api/music/separate";
    $data = ["song_id" => $songId];
    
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

function querySeparation($taskId) {
    $url = "https://www.suno-api.io/api/music/query";
    $data = ["song_ids" => [$taskId]];
    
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
    
    return json_decode($response, true)[0];
}

function waitForSeparation($taskId, $maxWaitTime = 60) {
    $startTime = time();
    
    while (time() - $startTime < $maxWaitTime) {
        $result = querySeparation($taskId);
        
        if ($result['status'] === 'completed') {
            return $result;
        } elseif ($result['status'] === 'failed') {
            throw new Exception($result['error_message'] ?? '分离失败');
        }
        
        echo "分离中... 状态: " . $result['status'] . "\n";
        sleep(3);
    }
    
    throw new Exception('分离超时');
}

// 使用示例
$songId = "abc123-def456-ghi789";

try {
    echo "步骤 1: 提交分离任务...\n";
    $result = separateMusic($songId);
    $taskId = $result['task_id'];
    echo "任务已提交，task_id: $taskId\n\n";
    
    echo "步骤 2: 等待分离完成...\n";
    $completed = waitForSeparation($taskId);
    
    echo "\n分离完成！\n";
    echo "歌曲: " . $completed['song_title'] . "\n";
    echo "人声: " . $completed['vocals_url'] . "\n";
    echo "伴奏: " . $completed['instrumental_url'] . "\n";
} catch (Exception $e) {
    echo "错误: " . $e->getMessage() . "\n";
}
?>
```

## 使用技巧

### 1. 何时使用音乐分离

**适用场景**:
- 制作卡拉OK 版本（只保留伴奏）
- 音乐教学（分析人声和伴奏）
- 混音和二次创作
- 提取伴奏用于其他用途
- 分析音乐编曲

**不适用场景**:
- 纯音乐（instrumental）没有人声，无需分离
- 如果只需要纯音乐，建议直接生成时设置 `instrumental: true`

### 2. 分离质量

- 使用先进的 AI 分离算法
- 人声和伴奏分离清晰
- 音质损失极小
- 适合大多数应用场景

### 3. 轮询策略

**推荐轮询间隔**:
- 建议每 3-5 秒查询一次
- 分离通常需要 20-40 秒
- 建议设置 60 秒超时

### 4. 文件格式

- 人声和伴奏均为 MP3 格式
- 320kbps 高品质
- 与原音乐时长相同

## 常见问题

### Q: 可以分离纯音乐吗？

A: 纯音乐（instrumental）没有人声，无法分离。该接口只适用于带人声的音乐。

### Q: 分离需要多长时间？

A: 平均约 30 秒。具体时间取决于音乐长度和服务器负载。

### Q: 分离会影响音质吗？

A: 使用先进的 AI 算法，音质损失极小。对于大多数应用场景，分离后的音质完全可以接受。

### Q: 可以只获取人声或只获取伴奏吗？

A: 分离会同时生成人声和伴奏两个文件。您可以根据需要选择使用其中一个。

### Q: 分离后的文件可以商用吗？

A: 如果原音乐可以商用，分离后的文件也可以商用。使用权与原音乐相同。

### Q: 可以分离其他用户的音乐吗？

A: 不可以。只能分离您自己账号生成的音乐。

### Q: 分离失败怎么办？

A: 可能的原因：
- 原歌曲 ID 不存在或尚未生成完成
- 原音乐是纯音乐（无人声）
- 系统错误

建议先通过查询接口确认原音乐状态为 `completed` 且不是纯音乐，然后再进行分离。

### Q: 分离后的文件链接会过期吗？

A: 分离后的文件链接长期有效，不会过期。建议保存 URL 以便后续使用。

### Q: 可以对同一首歌曲多次分离吗？

A: 可以，但没有必要。每次分离的结果是相同的，建议保存第一次分离的结果。

## 实际应用示例

### 制作卡拉OK 应用

```javascript
// 1. 生成音乐
const songs = await createMusic('一首欢快的流行歌曲');
const songId = songs[0].song_id;

// 2. 等待生成完成
await waitForCompletion([songId]);

// 3. 分离人声和伴奏
const separateResult = await separateMusic(songId);
const taskId = separateResult.task_id;

// 4. 等待分离完成
const separated = await waitForSeparation(taskId);

// 5. 使用伴奏作为卡拉OK 背景音乐
console.log('卡拉OK 伴奏:', separated.instrumental_url);

// 6. 获取歌词时间轴用于同步显示
const lyrics = await getLyricsTimeline(songId);
console.log('歌词时间轴:', lyrics);
```

### 音乐教学应用

```python
# 1. 分离音乐
result = separate_music(song_id)
task_id = result["task_id"]
separated = wait_for_separation(task_id)

# 2. 下载人声和伴奏
import urllib.request
urllib.request.urlretrieve(separated['vocals_url'], 'vocals.mp3')
urllib.request.urlretrieve(separated['instrumental_url'], 'instrumental.mp3')

# 3. 用于教学
print("人声文件: vocals.mp3 - 用于分析演唱技巧")
print("伴奏文件: instrumental.mp3 - 用于分析编曲")
```

## 相关接口

- [灵感生成 API](./music-create.md) - AI 自动创作音乐
- [自定义生成 API](./music-create-custom.md) - 指定歌词和风格
- [音乐查询 API](./music-query.md) - 查询生成状态
- [带时间戳歌词 API](./lyrics-timeline.md) - 获取歌词时间轴
