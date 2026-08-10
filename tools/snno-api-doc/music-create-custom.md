# 自定义生成 API

## 接口说明

自定义生成允许您完全控制音乐创作的每个细节。您可以指定歌词、音乐风格、歌曲标题等，AI 会根据您的要求生成专属音乐。

**接口地址**: `POST /api/music/create/custom`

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
| lyrics | string | 是 | - | 歌词内容。支持中英文，可使用 `[Verse]`、`[Chorus]` 等标记结构 |
| style_tags | string | 是 | - | 音乐风格标签，多个标签用逗号分隔。如：`pop, acoustic, cheerful` |
| song_title | string | 否 | - | 歌曲标题。如不提供，AI 会自动生成 |
| model | string | 是 | - | 模型版本，必填。推荐使用 `suno-v5-5`。支持的版本请参考[模型文档](./models.md) |
| instrumental | boolean | 否 | false | 是否生成纯音乐（无人声）。注意：设为 true 时会忽略歌词 |
| wait_completion | boolean | 否 | false | 是否等待生成完成后再返回 |

## 请求示例

### 示例 1：基础自定义（带歌词和风格）

```bash
curl -X POST https://www.suno-api.io/api/music/create/custom \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "lyrics": "[Verse 1]\n春风吹过田野\n花儿悄悄绽放\n阳光洒在脸上\n温暖了我的心房\n\n[Chorus]\n春天来了\n带来希望和梦想\n让我们一起歌唱\n迎接美好时光",
    "style_tags": "pop, acoustic, cheerful, spring",
    "song_title": "春天的歌",
    "model": "suno-v5-5"
  }'
```

### 示例 2：英文歌词

```bash
curl -X POST https://www.suno-api.io/api/music/create/custom \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "lyrics": "[Verse 1]\nWalking down the street\nFeeling the summer heat\nMusic in my soul\nMakes me feel whole\n\n[Chorus]\nThis is my song\nWhere I belong\nSinging all day long",
    "style_tags": "pop, upbeat, summer",
    "song_title": "Summer Vibes",
    "model": "suno-v5-5"
  }'
```

### 示例 3：复杂歌曲结构

```bash
curl -X POST https://www.suno-api.io/api/music/create/custom \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "lyrics": "[Intro]\n轻轻的风\n\n[Verse 1]\n夜色渐浓\n星光闪烁\n我在等待\n你的归来\n\n[Pre-Chorus]\n时间慢慢流淌\n思念越来越长\n\n[Chorus]\n等你回来\n等你回来\n我会一直在这里\n等你回来\n\n[Verse 2]\n月光如水\n洒满窗台\n回忆涌现\n温暖依在\n\n[Bridge]\n无论多远\n无论多久\n我的心永远属于你\n\n[Chorus]\n等你回来\n等你回来\n我会一直在这里\n等你回来\n\n[Outro]\n等你...",
    "style_tags": "ballad, emotional, piano, strings",
    "song_title": "等你回来",
    "model": "suno-v5-5"
  }'
```

## 响应结果

### 成功响应（wait_completion=false）

```json
[
  {
    "song_id": "c1d2e3f4-a5b6-7890-cdef-1234567890ab",
    "status": "pending",
    "song_title": "春天的歌",
    "lyrics": "[Verse 1]\n春风吹过田野...",
    "style_tags": "pop, acoustic, cheerful, spring",
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T11:00:00Z"
  },
  {
    "song_id": "d2e3f4a5-b6c7-8901-def2-234567890abc",
    "status": "pending",
    "song_title": "春天的歌",
    "lyrics": "[Verse 1]\n春风吹过田野...",
    "style_tags": "pop, acoustic, cheerful, spring",
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T11:00:00Z"
  }
]
```

### 成功响应（wait_completion=true）

```json
[
  {
    "song_id": "c1d2e3f4-a5b6-7890-cdef-1234567890ab",
    "status": "completed",
    "song_title": "春天的歌",
    "lyrics": "[Verse 1]\n春风吹过田野\n花儿悄悄绽放...",
    "style_tags": "pop, acoustic, cheerful, spring",
    "audio_url": "https://cdn.suno-api.io/audio/c1d2e3f4.mp3",
    "video_url": "https://cdn.suno-api.io/video/c1d2e3f4.mp4",
    "cover_url": "https://cdn.suno-api.io/cover/c1d2e3f4.jpg",
    "duration": 178.3,
    "model_version": "suno-v5-5",
    "created_at": "2026-04-22T11:00:00Z"
  }
]
```

### 响应字段说明

| 字段名 | 类型 | 说明 |
|--------|------|------|
| song_id | string | 歌曲唯一标识符 |
| status | string | 生成状态：`pending`、`processing`、`completed`、`failed` |
| song_title | string | 歌曲标题 |
| lyrics | string | 歌词内容 |
| style_tags | string | 音乐风格标签 |
| audio_url | string | 音频文件地址（生成完成后才有） |
| video_url | string | 视频文件地址（生成完成后才有） |
| cover_url | string | 封面图片地址（生成完成后才有） |
| duration | number | 音频时长（秒） |
| model_version | string | 模型版本 |
| created_at | string | 创建时间 |
| error_message | string | 错误信息（失败时） |

### 错误响应

```json
{
  "success": false,
  "message": "lyrics 参数不能为空",
  "error_code": "INVALID_PARAMETER"
}
```

## 歌词格式说明

### 支持的结构标记

使用方括号标记歌曲的不同部分：

| 标记 | 说明 | 示例 |
|------|------|------|
| [Intro] | 前奏 | 纯音乐或简短引入 |
| [Verse] | 主歌 | [Verse 1]、[Verse 2] |
| [Pre-Chorus] | 副歌前 | 过渡段落 |
| [Chorus] | 副歌 | 歌曲高潮部分 |
| [Bridge] | 桥段 | 连接不同部分 |
| [Outro] | 尾奏 | 结束部分 |
| [Instrumental] | 间奏 | 纯音乐段落 |

### 歌词格式示例

**标准流行歌曲结构**:
```
[Intro]
（可选的前奏歌词或留空）

[Verse 1]
第一段主歌歌词
通常 4-8 行

[Chorus]
副歌部分
朗朗上口的旋律
通常会重复

[Verse 2]
第二段主歌歌词
与第一段旋律相同
但歌词不同

[Chorus]
副歌重复

[Bridge]
桥段
提供变化和对比

[Chorus]
最后的副歌

[Outro]
结尾
```

### 歌词编写技巧

1. **长度建议**: 每段 4-8 行，总长度 200-500 字
2. **换行**: 使用 `\n` 表示换行
3. **重复**: 副歌可以重复多次
4. **留白**: 可以在标记后留空，让 AI 生成纯音乐段落
5. **语言**: 支持中文、英文及混合

## 风格标签说明

### 常用风格标签

**音乐类型**:
- `pop` - 流行
- `rock` - 摇滚
- `jazz` - 爵士
- `electronic` - 电子
- `folk` - 民谣
- `classical` - 古典
- `hip-hop` - 嘻哈
- `r&b` - 节奏布鲁斯
- `country` - 乡村
- `blues` - 布鲁斯
- `reggae` - 雷鬼
- `metal` - 金属

**情绪氛围**:
- `cheerful` - 欢快
- `sad` - 悲伤
- `romantic` - 浪漫
- `energetic` - 充满活力
- `calm` - 平静
- `melancholic` - 忧郁
- `upbeat` - 欢快节奏
- `emotional` - 情感丰富
- `dreamy` - 梦幻
- `dark` - 黑暗

**乐器**:
- `acoustic` - 原声
- `piano` - 钢琴
- `guitar` - 吉他
- `violin` - 小提琴
- `drums` - 鼓
- `bass` - 贝斯
- `synthesizer` - 合成器
- `strings` - 弦乐
- `brass` - 铜管

**节奏速度**:
- `fast` - 快速
- `slow` - 慢速
- `medium` - 中速

### 标签组合示例

```
"pop, acoustic, cheerful, guitar"
"rock, energetic, electric guitar, drums"
"jazz, smooth, saxophone, piano"
"electronic, upbeat, synthesizer, dance"
"ballad, emotional, piano, strings, slow"
"folk, calm, acoustic guitar, nature"
```

## 代码示例

### Python

```python
import requests
import time

def create_custom_music(lyrics, style_tags, song_title=None):
    """自定义生成音乐"""
    url = "https://www.suno-api.io/api/music/create/custom"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "lyrics": lyrics,
        "style_tags": style_tags,
        "model": "suno-v5-5"
    }
    if song_title:
        data["song_title"] = song_title
    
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
lyrics = """[Verse 1]
春风吹过田野
花儿悄悄绽放
阳光洒在脸上
温暖了我的心房

[Chorus]
春天来了
带来希望和梦想
让我们一起歌唱
迎接美好时光"""

songs = create_custom_music(
    lyrics=lyrics,
    style_tags="pop, acoustic, cheerful, spring",
    song_title="春天的歌"
)

song_ids = [song["song_id"] for song in songs]
print(f"已创建 {len(songs)} 首歌曲")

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

async function createCustomMusic(lyrics, styleTags, songTitle = null) {
  const data = {
    lyrics,
    style_tags: styleTags,
    model: 'suno-v5-5'
  };
  
  if (songTitle) {
    data.song_title = songTitle;
  }
  
  const response = await axios.post(
    `${BASE_URL}/api/music/create/custom`,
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
    const lyrics = `[Verse 1]
Walking down the street
Feeling the summer heat
Music in my soul
Makes me feel whole

[Chorus]
This is my song
Where I belong
Singing all day long`;

    const songs = await createCustomMusic(
      lyrics,
      'pop, upbeat, summer',
      'Summer Vibes'
    );
    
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

function createCustomMusic($lyrics, $styleTags, $songTitle = null) {
    $url = "https://www.suno-api.io/api/music/create/custom";
    $data = [
        "lyrics" => $lyrics,
        "style_tags" => $styleTags,
        "model" => "suno-v5-5"
    ];
    
    if ($songTitle) {
        $data["song_title"] = $songTitle;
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
$lyrics = "[Verse 1]\n春风吹过田野\n花儿悄悄绽放\n\n[Chorus]\n春天来了\n带来希望和梦想";
$songs = createCustomMusic($lyrics, "pop, acoustic, cheerful", "春天的歌");

foreach ($songs as $song) {
    echo "歌曲ID: " . $song['song_id'] . "\n";
    echo "标题: " . $song['song_title'] . "\n";
}

// 轮询等待生成完成
$songIds = array_column($songs, 'song_id');
$maxAttempts = 24; // 最多等待 2 分钟（24 * 5秒）
$attempt = 0;

while ($attempt < $maxAttempts) {
    $results = queryMusic($songIds);
    $completed = array_filter($results, function($s) {
        return $s['status'] === 'completed';
    });
    
    if (count($completed) === count($songIds)) {
        echo "所有歌曲生成完成！\n";
        foreach ($completed as $song) {
            echo "- " . $song['song_title'] . ": " . $song['audio_url'] . "\n";
        }
        break;
    }
    
    echo "生成中... (" . count($completed) . "/" . count($songIds) . ")\n";
    sleep(5);
    $attempt++;
}
?>
```

## 使用技巧

### 1. 歌词编写建议

**长度控制**:
- 总长度建议 200-500 字
- 每段 4-8 行为宜
- 过短可能导致音乐过于简单
- 过长可能被截断

**结构设计**:
- 标准流行歌曲: Verse → Chorus → Verse → Chorus → Bridge → Chorus
- 简单歌曲: Verse → Chorus → Verse → Chorus
- 复杂歌曲: Intro → Verse → Pre-Chorus → Chorus → Verse → Bridge → Chorus → Outro

**语言混合**:
- 支持中英文混合歌词
- 可以在不同段落使用不同语言
- 建议保持风格统一

### 2. 风格标签选择

**标签数量**:
- 建议 3-6 个标签
- 太少可能风格不明确
- 太多可能导致风格混乱

**标签组合**:
- 类型 + 情绪 + 乐器: `pop, cheerful, guitar`
- 类型 + 速度 + 氛围: `rock, fast, energetic`
- 类型 + 乐器 + 情绪: `jazz, piano, romantic`

**避免冲突**:
- 不要同时使用矛盾的标签，如 `fast, slow`
- 不要混合风格差异过大的类型，如 `classical, hip-hop`

### 3. 纯音乐生成

设置 `instrumental: true` 时：
- 歌词参数会被忽略
- 只需提供风格标签
- 适合背景音乐、配乐等场景
- 生成速度与带人声版本相同

### 4. 模型选择

**suno-v5-5** (推荐):
- 最新版本
- 音质最佳
- 细节最丰富
- 人声最自然

**suno-v4/v4-5**:
- 音质优秀
- 速度较快
- 稳定可靠

详细的模型对比请参考[模型文档](./models.md)

## 常见问题

### Q: 歌词中的标记必须使用吗？

A: 不是必须的，但强烈建议使用。标记可以帮助 AI 更好地理解歌曲结构，生成更符合预期的音乐。没有标记时，AI 会自动判断结构，但可能不够准确。

### Q: 可以生成纯音乐吗？

A: 可以。设置 `instrumental: true` 即可生成纯音乐。此时歌词参数会被忽略，只需提供风格标签。

### Q: 为什么生成的音乐与我的歌词不完全一致？

A: AI 可能会对歌词进行微调以适应旋律和节奏。如果发现差异较大，可以尝试：
- 调整歌词的韵律和节奏
- 使用更明确的结构标记
- 简化歌词内容

### Q: 可以指定歌手的声音吗？

A: 目前不支持指定特定歌手的声音。AI 会根据风格标签自动选择合适的人声风格。

### Q: 生成的音乐可以商用吗？

A: 您拥有生成音乐的使用权，可用于商业用途。详见服务条款。

### Q: 一次请求为什么返回 2 首歌曲？

A: 为了给您更多选择，AI 会基于同一个歌词和风格生成 2 首不同编曲的歌曲。您可以选择最喜欢的一首使用。

### Q: 可以生成多长的音乐？

A: 默认生成 2-3 分钟的完整歌曲。如需更长，可使用 [音乐扩展 API](./music-extend.md)。

### Q: 风格标签可以用中文吗？

A: 建议使用英文标签，AI 对英文标签的识别更准确。常用标签请参考本文档的「风格标签说明」部分。

## 相关接口

- [灵感生成 API](./music-create.md) - AI 自动创作音乐
- [音乐查询 API](./music-query.md) - 查询生成状态
- [音乐扩展 API](./music-extend.md) - 延长音乐
- [歌词生成 API](./lyrics-generate.md) - AI 生成歌词
