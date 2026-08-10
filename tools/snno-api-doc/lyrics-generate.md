# 歌词生成 API

## 接口说明

歌词生成功能可以根据您提供的主题或描述，由 AI 自动创作完整的歌词。生成的歌词包含完整的结构标记（如 Verse、Chorus 等），可直接用于自定义音乐生成。

**接口地址**: `POST /api/lyrics/generate`

**计费**: ¥0.1/次

**平均耗时**: ~10 秒

## 请求参数

### Headers

| 参数名 | 类型 | 必填 | 说明 |
|--------|------|------|------|
| Authorization | string | 是 | Bearer YOUR_API_KEY |
| Content-Type | string | 是 | application/json |

### Body 参数

| 参数名 | 类型 | 必填 | 默认值 | 说明 |
|--------|------|------|--------|------|
| theme | string | 是 | - | 歌词主题或描述。告诉 AI 你想要什么主题的歌词，支持中英文，建议 10-100 字 |
| model | string | 是 | - | 模型版本，必填。推荐使用 `suno-v5-5`。支持的版本请参考[模型文档](./models.md) |

## 请求示例

### 示例 1：中文歌词

```bash
curl -X POST https://www.suno-api.io/api/lyrics/generate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "theme": "关于春天和希望的歌词，积极向上",
    "model": "suno-v5-5"
  }'
```

### 示例 2：英文歌词

```bash
curl -X POST https://www.suno-api.io/api/lyrics/generate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "theme": "A love song about missing someone far away",
    "model": "suno-v5-5"
  }'
```

### 示例 3：特定风格歌词

```bash
curl -X POST https://www.suno-api.io/api/lyrics/generate \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "theme": "摇滚风格的歌词，关于追逐梦想和突破困境",
    "model": "suno-v5-5"
  }'
```

## 响应结果

### 成功响应

```json
{
  "success": true,
  "lyrics": "[Verse 1]\n春风吹过田野\n花儿悄悄绽放\n阳光洒在脸上\n温暖了我的心房\n\n[Pre-Chorus]\n冬天已经过去\n新的季节来临\n让我们张开双臂\n拥抱这美好时光\n\n[Chorus]\n春天来了\n带来希望和梦想\n让我们一起歌唱\n迎接美好时光\n春天来了\n万物生长绽放\n让我们勇敢前行\n追寻心中的光\n\n[Verse 2]\n小鸟在枝头歌唱\n溪水欢快流淌\n大地披上新装\n生命充满力量\n\n[Bridge]\n无论昨天多么艰难\n今天我们重新开始\n带着希望和信念\n走向更美好的明天\n\n[Chorus]\n春天来了\n带来希望和梦想\n让我们一起歌唱\n迎接美好时光\n春天来了\n万物生长绽放\n让我们勇敢前行\n追寻心中的光\n\n[Outro]\n春天的歌声\n永远在心中回响",
  "title": "春天的希望"
}
```

### 响应字段说明

| 字段名 | 类型 | 说明 |
|--------|------|------|
| success | boolean | 请求是否成功 |
| lyrics | string | 生成的歌词内容，包含结构标记（[Verse]、[Chorus] 等） |
| title | string | AI 自动生成的歌词标题 |

### 错误响应

```json
{
  "success": false,
  "message": "theme 参数不能为空",
  "error_code": "INVALID_PARAMETER"
}
```

## 代码示例

### Python

```python
import requests

def generate_lyrics(theme):
    """生成歌词"""
    url = "https://www.suno-api.io/api/lyrics/generate"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "theme": theme,
        "model": "suno-v5-5"
    }
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

# 使用示例
result = generate_lyrics("关于友谊和陪伴的温暖歌词")

if result["success"]:
    print(f"标题: {result['title']}")
    print(f"\n歌词:\n{result['lyrics']}")
    
    # 可以直接用于自定义生成
    print(f"\n可以使用这些歌词创建音乐了！")
else:
    print(f"生成失败: {result.get('message', '未知错误')}")
```

### Node.js

```javascript
const axios = require('axios');

const API_KEY = 'YOUR_API_KEY';
const BASE_URL = 'https://www.suno-api.io';

async function generateLyrics(theme) {
  const response = await axios.post(
    `${BASE_URL}/api/lyrics/generate`,
    { 
      theme,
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
    const result = await generateLyrics('关于友谊和陪伴的温暖歌词');
    
    if (result.success) {
      console.log(`标题: ${result.title}`);
      console.log(`\n歌词:\n${result.lyrics}`);
      console.log('\n可以使用这些歌词创建音乐了！');
    } else {
      console.error(`生成失败: ${result.message}`);
    }
  } catch (error) {
    console.error('错误:', error.message);
  }
})();
```

### PHP

```php
<?php

function generateLyrics($theme) {
    $url = "https://www.suno-api.io/api/lyrics/generate";
    $data = [
        "theme" => $theme,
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
$result = generateLyrics("关于友谊和陪伴的温暖歌词");

if ($result['success']) {
    echo "标题: " . $result['title'] . "\n\n";
    echo "歌词:\n" . $result['lyrics'] . "\n\n";
    echo "可以使用这些歌词创建音乐了！\n";
} else {
    echo "生成失败: " . ($result['message'] ?? '未知错误') . "\n";
}
?>
```

## 与自定义生成结合使用

### Python 完整示例

```python
import requests
import time

def generate_lyrics(theme):
    """生成歌词"""
    url = "https://www.suno-api.io/api/lyrics/generate"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "theme": theme,
        "model": "suno-v5-5"
    }
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

def create_custom_music(lyrics, style_tags, song_title):
    """使用歌词创建音乐"""
    url = "https://www.suno-api.io/api/music/create/custom"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "lyrics": lyrics,
        "style_tags": style_tags,
        "song_title": song_title,
        "model": "suno-v5-5"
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
    data = {
        "song_ids": song_ids,
        "model": "suno-v5-5"
    }
    
    response = requests.post(url, json=data, headers=headers)
    response.raise_for_status()
    return response.json()

# 完整流程：生成歌词 -> 创建音乐
print("步骤 1: 生成歌词...")
lyrics_result = generate_lyrics("关于夏天海边的轻快歌曲")

if not lyrics_result["success"]:
    print(f"歌词生成失败: {lyrics_result.get('message')}")
    exit(1)

print(f"歌词生成成功！标题: {lyrics_result['title']}")
print(f"歌词预览:\n{lyrics_result['lyrics'][:200]}...\n")

print("步骤 2: 使用歌词创建音乐...")
songs = create_custom_music(
    lyrics=lyrics_result['lyrics'],
    style_tags="pop, upbeat, summer, beach",
    song_title=lyrics_result['title']
)

song_ids = [song["song_id"] for song in songs]
print(f"音乐创建任务已提交，共 {len(songs)} 首")

print("步骤 3: 等待音乐生成完成...")
while True:
    results = query_music(song_ids)
    completed = [s for s in results if s["status"] == "completed"]
    
    if len(completed) == len(song_ids):
        print("所有音乐生成完成！")
        for song in completed:
            print(f"- {song['song_title']}: {song['audio_url']}")
        break
    
    print(f"生成中... ({len(completed)}/{len(song_ids)})")
    time.sleep(5)
```

## 使用技巧

### 1. 主题描述编写

**好的主题描述**:
- ✅ "关于春天和希望的歌词，积极向上"
- ✅ "一首关于失恋的悲伤情歌"
- ✅ "摇滚风格，关于追逐梦想和突破困境"
- ✅ "温暖的民谣，讲述回家的路"

**不好的主题描述**:
- ❌ "歌词" （太模糊）
- ❌ "好听的" （没有具体信息）
- ❌ 超过 200 字的长篇描述（太冗长）

### 2. 主题要素

一个好的主题描述通常包含：
- **情感/氛围**: 快乐、悲伤、浪漫、激昂等
- **主题内容**: 爱情、友谊、梦想、自然等
- **风格提示**: 流行、摇滚、民谣等（可选）
- **具体场景**: 海边、城市、夜晚等（可选）

### 3. 语言选择

- **中文主题**: 生成中文歌词
- **英文主题**: 生成英文歌词
- 建议使用目标语言描述主题，以获得更好的效果

### 4. 歌词修改

生成的歌词可以根据需要进行修改：
- 调整部分词句以更符合需求
- 修改结构标记的位置
- 增加或删减段落
- 修改后可直接用于自定义生成

## 常见问题

### Q: 生成的歌词可以修改吗？

A: 可以。生成的歌词是纯文本，您可以自由修改。修改后可直接用于自定义音乐生成接口。

### Q: 可以指定歌词的长度吗？

A: 目前不支持指定长度。AI 会根据主题自动生成合适长度的歌词，通常为 200-500 字。

### Q: 生成的歌词包含结构标记吗？

A: 是的。生成的歌词会自动包含 [Verse]、[Chorus]、[Bridge] 等结构标记，可直接用于自定义生成。

### Q: 可以生成特定风格的歌词吗？

A: 可以。在主题描述中加入风格提示，如"摇滚风格"、"民谣风格"等，AI 会生成相应风格的歌词。

### Q: 生成的歌词有版权吗？

A: 您拥有生成歌词的使用权，可用于商业用途。详见服务条款。

### Q: 生成失败怎么办？

A: 可能的原因：
- 主题描述为空或过短
- 主题描述包含不当内容
- 服务器繁忙

建议检查主题描述是否合理，稍后重试。

### Q: 可以生成多语言混合的歌词吗？

A: 可以在主题中说明，如"中英文混合的歌词"，AI 会尝试生成混合语言的歌词。

## 相关接口

- [自定义生成 API](./music-create-custom.md) - 使用歌词创建音乐
- [灵感生成 API](./music-create.md) - AI 自动创作音乐
- [音乐查询 API](./music-query.md) - 查询生成状态
