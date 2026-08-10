# 带时间戳歌词 API

## 接口说明

带时间戳歌词接口可以获取已生成音乐的歌词及其时间轴信息。每句歌词都包含开始和结束时间，方便实现歌词同步显示、卡拉OK 等功能。

**接口地址**: `POST /api/lyrics/timeline`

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
| song_id | string | 是 | - | 歌曲 ID，从生成接口返回的 `song_id` 获取 |
| model | string | 是 | - | 模型版本，必填。推荐使用 `suno-v5-5`。注意：查询接口不收费 |

## 请求示例

### 示例 1：获取歌词时间轴

```bash
curl -X POST https://www.suno-api.io/api/lyrics/timeline \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_id": "abc123-def456-ghi789",
    "model": "suno-v5-5"
  }'
```

## 响应结果

### 成功响应

```json
{
  "success": true,
  "song_id": "abc123-def456-ghi789",
  "song_title": "春天的歌",
  "lyrics": [
    {
      "text": "[Verse 1]",
      "start_time": 0.0,
      "end_time": 0.5
    },
    {
      "text": "春风吹过田野",
      "start_time": 0.5,
      "end_time": 3.2
    },
    {
      "text": "花儿悄悄绽放",
      "start_time": 3.2,
      "end_time": 5.8
    },
    {
      "text": "阳光洒在脸上",
      "start_time": 5.8,
      "end_time": 8.5
    },
    {
      "text": "温暖了我的心房",
      "start_time": 8.5,
      "end_time": 11.2
    },
    {
      "text": "",
      "start_time": 11.2,
      "end_time": 13.0
    },
    {
      "text": "[Chorus]",
      "start_time": 13.0,
      "end_time": 13.5
    },
    {
      "text": "春天来了",
      "start_time": 13.5,
      "end_time": 16.0
    },
    {
      "text": "带来希望和梦想",
      "start_time": 16.0,
      "end_time": 19.5
    },
    {
      "text": "让我们一起歌唱",
      "start_time": 19.5,
      "end_time": 23.0
    },
    {
      "text": "迎接美好时光",
      "start_time": 23.0,
      "end_time": 26.5
    }
  ],
  "duration": 180.5
}
```

### 响应字段说明

| 字段名 | 类型 | 说明 |
|--------|------|------|
| success | boolean | 请求是否成功 |
| song_id | string | 歌曲 ID |
| song_title | string | 歌曲标题 |
| lyrics | array | 歌词时间轴数组 |
| lyrics[].text | string | 歌词文本。空字符串表示间奏或停顿 |
| lyrics[].start_time | number | 该句歌词开始时间（秒） |
| lyrics[].end_time | number | 该句歌词结束时间（秒） |
| duration | number | 音频总时长（秒） |

### 错误响应

```json
{
  "success": false,
  "message": "歌曲不存在或尚未生成完成",
  "error_code": "SONG_NOT_FOUND"
}
```

## 代码示例

### Python

```python
import requests

def get_lyrics_timeline(song_id):
    """获取带时间戳的歌词"""
    url = "https://www.suno-api.io/api/lyrics/timeline"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "song_id": song_id,
        "model": "suno-v5-5"
    }
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

# 使用示例
song_id = "abc123-def456-ghi789"
result = get_lyrics_timeline(song_id)

if result["success"]:
    print(f"歌曲: {result['song_title']}")
    print(f"时长: {result['duration']} 秒")
    print(f"歌词行数: {len(result['lyrics'])}\n")
    
    # 打印前 10 行歌词
    print("歌词预览:")
    for i, line in enumerate(result['lyrics'][:10]):
        if line['text']:
            print(f"[{line['start_time']:.1f}s - {line['end_time']:.1f}s] {line['text']}")
        else:
            print(f"[{line['start_time']:.1f}s - {line['end_time']:.1f}s] (间奏)")
else:
    print(f"获取失败: {result.get('message', '未知错误')}")
```

### Node.js

```javascript
const axios = require('axios');

const API_KEY = 'YOUR_API_KEY';
const BASE_URL = 'https://www.suno-api.io';

async function getLyricsTimeline(songId) {
  const response = await axios.post(
    `${BASE_URL}/api/lyrics/timeline`,
    { 
      song_id: songId,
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

// 使用示例
(async () => {
  try {
    const songId = 'abc123-def456-ghi789';
    const result = await getLyricsTimeline(songId);
    
    if (result.success) {
      console.log(`歌曲: ${result.song_title}`);
      console.log(`时长: ${result.duration} 秒`);
      console.log(`歌词行数: ${result.lyrics.length}\n`);
      
      // 打印前 10 行歌词
      console.log('歌词预览:');
      result.lyrics.slice(0, 10).forEach(line => {
        if (line.text) {
          console.log(`[${line.start_time.toFixed(1)}s - ${line.end_time.toFixed(1)}s] ${line.text}`);
        } else {
          console.log(`[${line.start_time.toFixed(1)}s - ${line.end_time.toFixed(1)}s] (间奏)`);
        }
      });
    } else {
      console.error(`获取失败: ${result.message}`);
    }
  } catch (error) {
    console.error('错误:', error.message);
  }
})();
```

### PHP

```php
<?php

function getLyricsTimeline($songId) {
    $url = "https://www.suno-api.io/api/lyrics/timeline";
    $data = [
        "song_id" => $songId,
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

// 使用示例
$songId = "abc123-def456-ghi789";
$result = getLyricsTimeline($songId);

if ($result['success']) {
    echo "歌曲: " . $result['song_title'] . "\n";
    echo "时长: " . $result['duration'] . " 秒\n";
    echo "歌词行数: " . count($result['lyrics']) . "\n\n";
    
    // 打印前 10 行歌词
    echo "歌词预览:\n";
    foreach (array_slice($result['lyrics'], 0, 10) as $line) {
        if ($line['text']) {
            printf("[%.1fs - %.1fs] %s\n", 
                $line['start_time'], 
                $line['end_time'], 
                $line['text']
            );
        } else {
            printf("[%.1fs - %.1fs] (间奏)\n", 
                $line['start_time'], 
                $line['end_time']
            );
        }
    }
} else {
    echo "获取失败: " . ($result['message'] ?? '未知错误') . "\n";
}
?>
```

## 实际应用示例

### 1. 网页歌词同步显示

```javascript
// HTML 结构
// <audio id="audio" src="song.mp3"></audio>
// <div id="lyrics"></div>

const audio = document.getElementById('audio');
const lyricsContainer = document.getElementById('lyrics');
let lyricsData = [];

// 获取歌词时间轴
async function loadLyrics(songId) {
  const result = await getLyricsTimeline(songId);
  if (result.success) {
    lyricsData = result.lyrics;
    renderLyrics();
  }
}

// 渲染歌词
function renderLyrics() {
  lyricsContainer.innerHTML = lyricsData
    .map((line, index) => 
      `<div class="lyric-line" data-index="${index}">${line.text || '♪'}</div>`
    )
    .join('');
}

// 同步高亮当前歌词
audio.addEventListener('timeupdate', () => {
  const currentTime = audio.currentTime;
  
  lyricsData.forEach((line, index) => {
    const element = document.querySelector(`[data-index="${index}"]`);
    if (currentTime >= line.start_time && currentTime < line.end_time) {
      element.classList.add('active');
    } else {
      element.classList.remove('active');
    }
  });
});
```

### 2. 字幕文件生成（SRT 格式）

```python
def generate_srt(lyrics_timeline):
    """将歌词时间轴转换为 SRT 字幕格式"""
    srt_content = []
    
    for i, line in enumerate(lyrics_timeline['lyrics'], 1):
        if not line['text'] or line['text'].startswith('['):
            continue  # 跳过空行和结构标记
        
        # 转换时间格式
        start = format_srt_time(line['start_time'])
        end = format_srt_time(line['end_time'])
        
        srt_content.append(f"{i}")
        srt_content.append(f"{start} --> {end}")
        srt_content.append(line['text'])
        srt_content.append("")  # 空行分隔
    
    return "\n".join(srt_content)

def format_srt_time(seconds):
    """将秒数转换为 SRT 时间格式 (HH:MM:SS,mmm)"""
    hours = int(seconds // 3600)
    minutes = int((seconds % 3600) // 60)
    secs = int(seconds % 60)
    millis = int((seconds % 1) * 1000)
    return f"{hours:02d}:{minutes:02d}:{secs:02d},{millis:03d}"

# 使用示例
result = get_lyrics_timeline("abc123-def456-ghi789")
if result["success"]:
    srt_content = generate_srt(result)
    with open("lyrics.srt", "w", encoding="utf-8") as f:
        f.write(srt_content)
    print("SRT 字幕文件已生成")
```

### 3. 卡拉OK 进度条

```javascript
function createKaraokeProgress(line, currentTime) {
  const { text, start_time, end_time } = line;
  const duration = end_time - start_time;
  const elapsed = currentTime - start_time;
  const progress = Math.max(0, Math.min(1, elapsed / duration));
  
  return `
    <div class="karaoke-line">
      <div class="karaoke-text">${text}</div>
      <div class="karaoke-progress" style="width: ${progress * 100}%"></div>
    </div>
  `;
}
```

## 使用技巧

### 1. 何时使用

**适用场景**:
- 网页或 APP 中实现歌词同步显示
- 制作卡拉OK 应用
- 生成字幕文件（SRT、LRC 等格式）
- 音乐可视化应用
- 歌词分析和处理

### 2. 时间精度

- 时间精度为 0.1 秒
- 开始和结束时间是连续的，无重叠
- 空字符串的行表示间奏或停顿

### 3. 结构标记处理

- 结构标记（如 [Verse]、[Chorus]）也会出现在时间轴中
- 可以根据需要过滤或保留这些标记
- 标记通常持续时间很短（< 1 秒）

### 4. 性能优化

- 该接口响应速度快（< 1 秒），可以实时调用
- 建议缓存结果，避免重复请求
- 免费接口，无调用次数限制

## 常见问题

### Q: 所有歌曲都有带时间戳的歌词吗？

A: 只有带人声的歌曲才有歌词时间轴。纯音乐（instrumental）没有歌词，调用此接口会返回错误。

### Q: 歌词时间轴的精度如何？

A: 时间精度为 0.1 秒，对于大多数应用场景已经足够精确。

### Q: 可以修改歌词时间轴吗？

A: 该接口只能获取，不能修改。如需自定义时间轴，可以在客户端进行调整。

### Q: 空字符串的行是什么意思？

A: 空字符串表示该时间段没有歌词，通常是间奏、前奏或停顿。

### Q: 结构标记（[Verse]、[Chorus]）会出现在时间轴中吗？

A: 会的。结构标记也会作为独立的行出现，通常持续时间很短。您可以根据需要过滤这些标记。

### Q: 该接口收费吗？

A: 不收费。这是免费接口，无调用次数限制。

### Q: 歌曲生成后多久可以获取歌词时间轴？

A: 歌曲生成完成（status 为 completed）后即可获取。如果歌曲尚未完成，接口会返回错误。

### Q: 可以获取其他格式的歌词吗（如 LRC）？

A: 接口返回 JSON 格式的时间轴数据。您可以根据需要转换为其他格式（SRT、LRC 等），参考上面的代码示例。

## 相关接口

- [灵感生成 API](./music-create.md) - AI 自动创作音乐
- [自定义生成 API](./music-create-custom.md) - 指定歌词和风格
- [音乐查询 API](./music-query.md) - 查询生成状态
- [歌词生成 API](./lyrics-generate.md) - AI 生成歌词
