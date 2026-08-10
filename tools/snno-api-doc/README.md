# Suno-API 接口文档

欢迎使用 Suno-API！本文档将帮助您快速接入我们的 AI 音乐生成服务。

## 📚 文档导航

- [快速开始指南](./quick-start.md) - 5分钟快速上手
- [认证说明](./authentication.md) - API 密钥获取与使用
- [支持的模型](./models.md) - 模型版本说明

### 新版接口文档（推荐）
- [新版 API 总览](./current-overview.md) - 当前推荐接入能力总览
- [账户余额查询 API](./current-user-balance.md) - 查询账户余额，不扣费
- [灵感模式生成 API](./current-music-create.md) - AI 自动创作音乐
- [专业模式生成 API](./current-music-create-custom.md) - 指定歌词和风格创作
- [音色/声音生成 API](./current-music-sounds.md) - 创建短采样、循环和单次音效
- [歌词生成 API](./current-lyrics-generate.md) - AI 生成歌词
- [人声克隆与指定人声生成 API](./current-voice-clone.md) - 创建人声并用指定人声生成歌曲
- [Pixazo VoxCPM2 语音克隆 API 接入留存](./pixazo-voxcpm-provider-integration-2026-06-22.md) - 第三方语音/TTS provider 接入资料
- [风格增强 API](./current-music-boost-style.md) - 扩写风格标签
- [灵感提示词 API](./current-prompts-suggestions.md) - 获取随机灵感
- [上传源音频 API](./current-music-upload-source.md) - 上传后续创作素材
- [强化上传 API](./current-music-enhanced-upload.md) - 上传音频并生成增强结果
- [上传后翻唱 API](./current-music-upload-cover.md) - 上传音频并翻唱
- [基于源 clip 翻唱 API](./current-music-generate-from-source.md) - 复用已有源 clip 翻唱
- [续写 API](./current-music-extend.md) - 延长现有音乐
- [替换段落 API](./current-music-replace-section.md) - 局部替换歌曲片段
- [人声/伴奏分离 API](./current-music-separate.md) - 分离人声和伴奏
- [WAV 生成/获取 API](./current-music-wav.md) - 获取 WAV 音频
- [歌曲查询 API](./current-music-query.md) - 查询生成状态和结果
- [时间轴歌词 API](./current-lyrics-timeline.md) - 获取歌词时间轴

### 旧版接口文档（兼容）
以下文档保留给老用户继续参考，新接入建议优先使用新版接口文档。

- [灵感生成 API](./music-create.md) - 旧版灵感生成文档
- [自定义生成 API](./music-create-custom.md) - 旧版自定义生成文档
- [音乐扩展 API](./music-extend.md) - 旧版音乐扩展文档
- [歌词生成 API](./lyrics-generate.md) - 旧版歌词生成文档
- [带时间戳歌词 API](./lyrics-timeline.md) - 旧版时间轴歌词文档
- [音乐查询 API](./music-query.md) - 旧版音乐查询文档
- [音乐分离 API](./music-separate.md) - 旧版音乐分离文档

## 🚀 快速开始

### 1. 获取 API 密钥

访问 [https://www.suno-api.io](https://www.suno-api.io) 注册账号并获取您的 API 密钥。

### 2. 发起第一个请求

```bash
curl -X POST https://www.suno-api.io/api/music/create \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "description": "一首轻快的流行歌曲，关于夏天的海边",
    "model": "suno-v5-5"
  }'
```

### 3. 查询生成结果

```bash
curl -X POST https://www.suno-api.io/api/music/query \
  -H "Authorization: Bearer YOUR_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "song_ids": "your-song-id",
    "model": "suno-v5-5"
  }'
```

## 💰 计费说明

| 接口类型 | 价格 | 说明 |
|---------|------|------|
| 灵感生成 | ¥0.6/次 | 每次生成通常返回 2 首歌曲 |
| 自定义生成 | ¥0.6/次 | 每次生成通常返回 2 首歌曲 |
| 音色/声音生成 | ¥0.6/次 | 创建短采样、循环和单次音效 |
| 续写 | ¥0.6/次 | 延长现有音乐 |
| 上传源音频 | 免费 | 只上传后续创作素材，不开始生成 |
| 上传后翻唱 | ¥0.6/次 | `cover` 表示翻唱，不是上传图片封面 |
| 基于源 clip 翻唱 | ¥0.6/次 | 使用已上传或已有源 clip 生成翻唱 |
| 替换段落 | ¥0.6/次 | 局部替换歌曲片段 |
| 人声/伴奏分离 | 按模式计费 | `two` 默认 ¥0.6/次，`twelve` 默认 ¥3.0/次 |
| WAV 生成/获取 | 免费 | 生成或获取已有歌曲的 WAV 地址 |
| 强化上传 | ¥10/次 | 失败或允许阶段取消会自动退款 |
| 人声克隆 | 手动二次验证免费；长期有效克隆 ¥20/次 | Create UI 长期克隆走内部 Suno API + MiniMax 自动验证 |
| 指定人声生成 | ¥1.2/次 | 使用已克隆人声生成歌曲 |
| 歌词生成 | ¥0.1/次 | 生成歌词文本 |
| 查询接口 | 免费 | 查询音乐状态和结果 |
| 带时间戳歌词 | 免费 | 获取歌词时间轴 |

## ⚡ 性能指标

- **平均生成时间**: ~60 秒
- **并发支持**: 支持多任务并发
- **音频格式**: MP3, 320kbps
- **视频格式**: MP4, 1080p

## 🔧 技术支持

如有问题，请联系：
- 技术支持QQ群：926975276
- 在线文档: www.suno-api.io/docs


## 📝 更新日志

### 2026-04-22
- 初始版本发布
- 支持 Suno v2 到 v5-5 全系列模型
- 提供 8 个核心 API 接口
