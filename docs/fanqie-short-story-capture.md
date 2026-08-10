# 番茄短故事 API 抓包与配置指南

番茄「短故事」专区**没有公开 API 文档**。本系统通过 Cookie + CSRF 调用作家后台私有接口。

## 已确认的编辑页与存草稿链路

短故事编辑器 URL 形如：

```
https://fanqienovel.com/main/writer/publish-short/{storyId}?enter_from=2
```

示例：`7657280206889026110` 即 `book_id` / `story_id`。

在该页面点击 **存草稿** 时，Network 中常见请求链路与连载章节相同：

| 步骤 | Path | 说明 |
|------|------|------|
| 1 | `POST /api/author/article/new_article/v0/` | `book_id` = 编辑页 ID，`need_reuse=1` 复用已有草稿 |
| 2 | `POST /api/author/article/cover_article/v0/` | **存草稿**：`item_id`、`book_id`、`title`、`content`、`volume_id`、`volume_name` |
| 3 | `POST /api/author/publish_article/v0/` | 发布（可选） |

本系统默认 **`ShortStoryPublishMode: article`**，绑定已有短故事时直接填写编辑页 ID 或完整 URL 即可，无需单独抓 save 路径。

若您抓到的 Path 与上表不同，请将真实 Path 写入 `appsettings.json` 并设置 `ShortStoryPublishMode: dedicated`。

## 一、准备工作

1. 使用 Chrome / Edge 登录 [番茄作家后台](https://fanqienovel.com/main/writer/)
2. 确认账号已开通**短故事**创作入口
3. 在本系统 **写作配置** 中已保存有效的 Cookie 与 CSRF Token（与连载发布共用）

## 二、抓包步骤（Chrome DevTools）

### 1. 打开网络面板

1. 按 `F12` → 切到 **Network（网络）**
2. 勾选 **Preserve log（保留日志）**
3. 过滤器输入：`/api/author`

### 2. 在编辑页触发存草稿

1. 打开 `publish-short/{storyId}` 编辑页
2. 修改正文后点击 **存草稿**
3. 记录 `new_article` 与 `cover_article` 的 Form 字段（若与上表一致则无需改代码）

### 3. 仍需抓包的操作（可选）

| 操作 | 在后台做什么 | 配置项 |
|------|-------------|--------|
| **列表** | 短故事作品列表页 | `ShortStoryListPath` |
| **创建** | 作家后台点击「创建短故事」 | `ShortStoryCreatePath` |

抓包示例（2026-06）：

```
POST /api/author/short_article/new/v0/
Form: aid=2503&app_name=muye_novel
响应: { "code": 0, "data": { "item_id": "7657295238448284222", "latest_version": 0 } }
```

`item_id` 即编辑页 `publish-short/{item_id}` 中的 ID。

## 三、写入配置

编辑 `apps/server/CyberTranslator.Api/appsettings.json`：

```json
"Fanqie": {
  "ShortStoryPublishMode": "article",
  "ShortStoryListPath": "/api/author/short_story/list/v0",
  "ShortStoryCreatePath": "/api/author/short_article/new/v0/",
  "ShortStorySavePath": "/api/author/article/cover_article/v0/",
  "ShortStoryPublishPath": "/api/author/publish_article/v0/"
}
```

- `article`：存草稿/发布走章节 API（推荐，适配 publish-short 编辑页）
- `dedicated`：使用 `ShortStorySavePath` / `ShortStoryPublishPath` 专用接口

修改后需 **重启 API 服务**。

## 四、绑定已有短故事

在书本管理 → 短篇详情 → **番茄短故事发布** → 绑定：

- 直接粘贴 ID：`7657280206889026110`
- 或粘贴编辑页 URL：`https://fanqienovel.com/main/writer/publish-short/7657280206889026110`

## 五、使用内置探测工具

1. **写作配置 → 短故事 API 探测**
2. 探测结果中 **reachable/ok** 的路径可用于 `dedicated` 模式
3. `article` 模式下 save/publish 通常无需再改 Path

## 六、故障排查

| 现象 | 处理 |
|------|------|
| 存草稿失败 code=-2 | 对照抓包确认 `book_id` 是否为 publish-short 页 ID |
| 鉴权失败 | 重新复制 Cookie + CSRF |
| 列表为空 | 列表 API 可能与 save 不同，可用手动绑定编辑页 ID |

## 七、合规提示

自动化调用私有接口存在平台风控风险。建议仅用于个人创作发布，控制频率，并遵守番茄作家协议。
