# 支持的模型版本

## 模型列表

Suno-API 支持以下模型版本，按发布时间从旧到新排列：

| 模型名称 | 发布时间 | 状态 | 说明 |
|---------|---------|------|------|
| suno-v2 | 2023 | 已过时 | 早期版本，不推荐使用 |
| suno-v3 | 2024-03 | 稳定 | 稳定版本 |
| suno-v3-5 | 2024-05 | 稳定 | 改进版本 |
| suno-v4 | 2024-08 | 稳定 | 大幅提升音质 |
| suno-v4-5 | 2024-11 | 稳定 | 优化版本 |
| suno-v4-5-all | 2024-11 | 稳定 | 全功能版本 |
| suno-v4-5-plus | 2024-12 | 稳定 | 增强版本 |
| suno-v5 | 2025-02 | 稳定 | 最新一代 |
| suno-v5-5 | 2025-04 | 推荐 ⭐ | 最新版本，音质最佳 |

## 推荐使用

**默认推荐**: `suno-v5-5`

这是目前最新、音质最好的版本。除非有特殊需求，建议使用此版本。

## 模型参数说明

在所有生成类 API 中，`model` 参数是**可选的**：

- **不填写**: 自动使用 `suno-v5-5`（推荐）
- **填写**: 使用指定的模型版本

### 示例

```bash
# 不指定模型，使用默认的 suno-v5-5
curl -X POST https://www.suno-api.io/api/music/create \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "description": "一首轻快的流行歌曲"
  }'

# 指定使用 suno-v4
curl -X POST https://www.suno-api.io/api/music/create \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "description": "一首轻快的流行歌曲",
    "model": "suno-v4"
  }'
```

## 模型差异

### 音质对比

| 版本 | 音质 | 生成速度 | 稳定性 |
|------|------|---------|--------|
| v2 | ⭐⭐ | 快 | 一般 |
| v3 | ⭐⭐⭐ | 中等 | 稳定 |
| v3-5 | ⭐⭐⭐⭐ | 中等 | 稳定 |
| v4 | ⭐⭐⭐⭐ | 中等 | 稳定 |
| v4-5 | ⭐⭐⭐⭐ | 中等 | 稳定 |
| v5 | ⭐⭐⭐⭐⭐ | 稍慢 | 稳定 |
| v5-5 | ⭐⭐⭐⭐⭐ | 稍慢 | 稳定 |

### 功能支持

所有版本都支持以下功能：
- ✅ 灵感生成
- ✅ 自定义生成（指定歌词和风格）
- ✅ 音乐扩展
- ✅ 音乐分离（人声/伴奏）
- ✅ 带时间戳歌词

## 版本选择建议

### 追求最佳音质
使用 `suno-v5-5` 或 `suno-v5`

### 平衡音质和速度
使用 `suno-v4` 或 `suno-v4-5`

### 快速测试
使用 `suno-v3-5`

### 兼容性考虑
如果需要与旧版本保持一致，可以指定 `suno-v3`

## 代码示例

### Python

```python
import requests

def create_music(description, model="suno-v5-5"):
    """创建音乐，默认使用最新版本"""
    url = "https://www.suno-api.io/api/music/create"
    headers = {
        "Authorization": "Bearer YOUR_API_KEY",
        "Content-Type": "application/json"
    }
    data = {
        "description": description,
        "model": model  # 可选，不填则使用 suno-v5-5
    }
    
    response = requests.post(url, json=data, headers=headers)
    return response.json()

# 使用默认最新版本
result = create_music("一首轻快的流行歌曲")

# 使用指定版本
result = create_music("一首轻快的流行歌曲", model="suno-v4")
```

### Node.js

```javascript
const axios = require('axios');

async function createMusic(description, model = 'suno-v5-5') {
  const response = await axios.post(
    'https://www.suno-api.io/api/music/create',
    {
      description,
      model  // 可选，不填则使用 suno-v5-5
    },
    {
      headers: {
        'Authorization': 'Bearer YOUR_API_KEY',
        'Content-Type': 'application/json'
      }
    }
  );
  return response.data;
}

// 使用默认最新版本
const result = await createMusic('一首轻快的流行歌曲');

// 使用指定版本
const result = await createMusic('一首轻快的流行歌曲', 'suno-v4');
```

## 常见问题

### Q: 不同版本的价格一样吗？

A: 是的。所有版本的计费标准相同，不会因为使用新版本而额外收费。

### Q: 可以在一个账号中混用不同版本吗？

A: 可以。您可以根据需要在不同的请求中使用不同的模型版本。

### Q: 旧版本会被废弃吗？

A: 目前所有版本都可以正常使用。如果未来某个版本需要废弃，我们会提前通知。

### Q: 如何知道我使用的是哪个版本？

A: 查询接口返回的结果中包含 `model_version` 字段，显示实际使用的模型版本。

### Q: 不填 model 参数会怎样？

A: 系统会自动使用最新版本 `suno-v5-5`。这是推荐的做法。

### Q: v5-5 和 v5 有什么区别？

A: v5-5 是 v5 的优化版本，对应后端的 `chirp-fenix` 模型，在音质和稳定性上都有提升。

## 相关链接

- [快速开始指南](./quick-start.md)
- [灵感生成 API](./music-create.md)
- [自定义生成 API](./music-create-custom.md)
- [API 文档首页](./README.md)
