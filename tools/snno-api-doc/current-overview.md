# 新版 API 总览

本文档按当前 Create UI 已接入能力重新整理，推荐新接入客户优先阅读本章节。旧版接口文档仍保留在“旧版接口文档（兼容）”章节，老用户可以继续按原方式调用。

## 认证方式

所有对外 API Key 接口统一使用：

```http
Authorization: Bearer YOUR_API_KEY
Content-Type: application/json
```

接口基础地址：

```text
https://www.suno-api.io
```

## 推荐接口列表

| 能力 | 方法 | 路径 | 计费提示 | 文档 |
|---|---|---|---|---|
| 账户余额查询 | GET | `/api/user/balance` | 免费 | [查看](current-user-balance.md) |
| 灵感模式生成 | POST | `/api/music/create` | 收费，当前默认 0.6 元/次 | [查看](current-music-create.md) |
| 专业模式生成 | POST | `/api/music/create/custom` | 收费，当前默认 0.6 元/次 | [查看](current-music-create-custom.md) |
| 音色/声音生成 | POST | `/api/music/sounds` | 收费，当前默认 0.6 元/次 | [查看](current-music-sounds.md) |
| 歌词生成 | POST | `/api/lyrics/generate` | 收费，0.1 元/次 | [查看](current-lyrics-generate.md) |
| 人声克隆 | POST | `/api/voice/clone/validate` | 免费 | [查看](current-voice-clone.md) |
| 指定人声生成 | POST | `/api/music/generate-with-voice` | 收费，1.2 元/次 | [查看](current-voice-clone.md) |
| 风格增强 | POST | `/api/music/boost-style` | 免费 | [查看](current-music-boost-style.md) |
| 灵感提示词 | POST | `/api/prompts/suggestions` | 免费 | [查看](current-prompts-suggestions.md) |
| 上传源音频 | POST | `/api/music/upload-source` | 免费 | [查看](current-music-upload-source.md) |
| 强化上传 | POST/GET | `/api/music/enhanced-upload` | 收费，10 元/次 | [查看](current-music-enhanced-upload.md) |
| 上传后翻唱 | POST | `/api/music/upload-cover` | 收费，当前默认 0.6 元/次 | [查看](current-music-upload-cover.md) |
| 基于源 clip 翻唱 | POST | `/api/music/generate-from-source` | 收费，当前默认 0.6 元/次 | [查看](current-music-generate-from-source.md) |
| 续写 | POST | `/api/music/extend` | 收费，当前默认 0.6 元/次 | [查看](current-music-extend.md) |
| 替换段落 | POST | `/api/music/replace-section` | 收费，当前默认 0.6 元/次 | [查看](current-music-replace-section.md) |
| 人声/伴奏分离 | POST | `/api/music/separate` | 收费，`two` 默认 0.6 元/次；`twelve` 默认 3.0 元/次 | [查看](current-music-separate.md) |
| WAV 生成/获取 | POST | `/api/music/wav` | 免费 | [查看](current-music-wav.md) |
| 歌曲文件下载 | POST | `/api/music/download-file` | 免费 | [查看](current-voice-clone.md) |
| 歌曲资源打包下载 | POST | `/api/music/download-all` | 免费 | [查看](current-voice-clone.md) |
| 歌曲查询 | POST | `/api/music/query` | 免费 | [查看](current-music-query.md) |
| 时间轴歌词 | POST | `/api/lyrics/timeline` | 免费 | [查看](current-lyrics-timeline.md) |

## 通用歌曲返回字段

音乐生成、翻唱、续写、分离、查询等接口通常返回歌曲数组，常用字段如下：

| 字段 | 类型 | 说明 |
|---|---|---|
| `song_id` | string | 歌曲或任务 ID |
| `song_title` | string | 歌曲标题 |
| `status` | string | 状态，如 `pending`、`completed`、`failed` |
| `audio_url` | string | 音频地址，生成完成后返回 |
| `video_url` | string | 视频地址，可能为空 |
| `cover_url` | string | 封面地址 |
| `lyrics` | string | 歌词文本 |
| `style_tags` | string | 风格标签 |
| `duration` | number | 音频时长，单位秒 |
| `created_at` | string | 创建时间 |
| `model_version` | string | 模型版本 |
| `generation_type` | string | 生成类型 |
| `error_message` | string | 失败原因 |

## 调用建议

- 新接入客户建议统一使用 `suno-v5-5`。
- 标注默认价格的接口，实际扣费以当前后台价格配置和请求模型为准。
- 生成类接口通常会先返回任务，再通过 `/api/music/query` 查询最终音频。
- `wait_completion=true` 会阻塞等待，适合低频测试；生产环境更建议异步查询。
- 上传、翻唱、替换、WAV 等能力依赖上游账号和源 clip 权限，失败时请优先查看返回的 `message` 或 `error_message`。
