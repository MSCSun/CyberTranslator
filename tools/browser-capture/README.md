# 短篇发布 API 浏览器抓包助手

用于在**您本人账号**操作番茄作家后台时，自动记录 HTTPS 请求，并生成可供 Cursor / AI 阅读的抓包报告，便于实现远程 API 发布。

## 安装（Tampermonkey，推荐）

1. 浏览器安装 [Tampermonkey](https://www.tampermonkey.net/)（Chrome / Edge / Firefox）
2. 新建脚本，将 [`platform-api-capture.user.js`](./platform-api-capture.user.js) 全文粘贴保存
3. 确认脚本已启用，并匹配以下站点：
   - `https://fanqienovel.com/*`
   - `https://zuozhe.qimao.com/*`

## 使用流程

### 番茄短故事

1. 登录 [番茄作家后台](https://fanqienovel.com/main/writer/)
2. 右下角打开 **API 抓包助手** 浮窗 → 点击 **开始录制**
3. 按提示依次操作：
   - 创建短故事（或打开 `publish-short/{id}` 编辑页）
   - 填写标题、正文
   - 如有封面上传图片
   - 点击 **存草稿**
   - （可选）发布
4. 点击 **复制 Markdown 报告** 或 **下载 .md 报告**
5. 在 Cursor 中粘贴报告，并说明需求

**v1.4**：新增七猫作家中心 `zuozhe.qimao.com` 抓包支持。

**v1.3**：移除知乎盐选支持，脚本用于番茄/七猫抓包。

## 报告内容

| 区块 | 说明 |
|------|------|
| 任务说明 | 给 AI 的实现指引 |
| 流程摘要 | 按 create / upload_image / save_draft / publish 分组 |
| appsettings 草案 | 根据抓到的 Path 生成的 JSON 片段 |
| API 明细 | Method、Path、请求头（脱敏）、请求体、响应体、ID 字段 |

同时可导出完整 **JSON**，便于程序解析。

## 安全说明

- **Cookie、CSRF、Authorization** 等敏感头在报告中会替换为 `[REDACTED]`
- 录制数据保存在当前标签页的 `sessionStorage`，关闭浏览器后可能丢失，请及时导出
- 请勿将含真实 Cookie 的 DevTools HAR 直接发给他人；本脚本导出内容已脱敏
- 仅用于您自己的账号与合规自动化，请遵守平台协议

## 局限

- 仅能拦截页面内的 `fetch` / `XHR`，无法捕获 Service Worker 或扩展自身发起的请求
- 若站点使用 WebSocket 传正文，需另用 DevTools → Network 手动补充
- 超大响应体会截断（默认 12000 字符），避免报告过大

## 与本仓库文档的关系

- 番茄：抓包结果对照 [`docs/fanqie-short-story-capture.md`](../../docs/fanqie-short-story-capture.md)
- 七猫：抓包结果对照 [`docs/qimao-draft-capture.md`](../../docs/qimao-draft-capture.md)

## 在 Cursor 中的推荐 Prompt 模板

```text
附件是我在番茄作家后台手动走一遍「创建→上传图→存草稿」时抓到的 API 报告。

请结合本仓库现有发布模块（FanqieAuthorClient / PublishPlatformService / appsettings.json），
实现或修正远程调用，要求：
1. 鉴权从写作配置读取，不写死 Cookie
2. 支持 draft 模式：只存草稿不发布
3. 列出需要新增的配置项与字段映射
4. 说明与报告中不一致时的兼容处理
```
