# 七猫作家后台发布指南

七猫作家中心 [zuozhe.qimao.com](https://zuozhe.qimao.com/) **没有稳定公开 API**。本仓库提供两种发布方式：

| 方式 | 适用 | 文档/工具 |
|------|------|-----------|
| **Playwright 浏览器发布（推荐）** | 抓包为空、流程与番茄差异大 | [`tools/qimao-browser-publish/README.md`](../tools/qimao-browser-publish/README.md) |
| API 直连（实验性） | 已成功抓包存草稿接口 | 本文「抓包配置」章节 |

## Playwright 快速开始

1. 书本管理 → 七猫 → 绑定作品名 → 选章 → **Playwright 发布到草稿**
2. `cd tools/qimao-browser-publish && npm install && npm run login`
3. `npm run publish -- --payload "<下载的json完整路径>"`

---

## API 抓包（可选，用于实验性 API 发布）


1. 使用 Chrome / Edge 登录 [七猫作家中心](https://zuozhe.qimao.com/)
2. 安装 Tampermonkey，加载 [`tools/browser-capture/platform-api-capture.user.js`](../tools/browser-capture/platform-api-capture.user.js)
3. 在本系统 **写作配置 → 七猫凭证** 中保存有效的 Cookie 与 CSRF Token

## 二、抓包步骤

### 1. 打开抓包助手

1. 访问 `zuozhe.qimao.com` 任意作家后台页面
2. 右下角 **API 抓包助手** → **开始录制**
3. Network 过滤器可辅助输入：`/api/`、`/front/`、`draft`、`chapter`

### 2. 长篇：存草稿

| 操作 | 在后台做什么 | 配置项 |
|------|-------------|--------|
| 作品列表 | 打开「我的作品」 | `BookListPath` |
| 创建作品 | 新建长篇（可选） | `CreateBookPath` |
| 新建章节草稿 | 进入作品 → 写新章节 | `NewDraftPath` |
| 存草稿 | 填写标题正文 → 存草稿 | `SaveDraftPath` |

记录 `new_draft` 与 `save_draft` 的 Method、Path、请求头名称、Form/JSON 字段。

### 3. 短篇：存草稿

| 操作 | 配置项 |
|------|--------|
| 短篇/故事列表 | `ShortStoryListPath` |
| 创建短篇 | `ShortStoryCreatePath` |
| 存草稿 | `ShortStorySavePath` |

短篇可能与长篇共用章节 API，也可能独立；以抓包为准。

### 4. 鉴权头

在任意成功请求的 Request Headers 中记录：

- `Cookie`（完整，保存到写作配置）
- CSRF 相关头（常见：`X-Csrf-Token`、`X-XSRF-TOKEN`、`X-Secsdk-Csrf-Token`）→ 写入 `CsrfHeaderName`

## 三、写入配置

编辑 `apps/server/CyberTranslator.Api/appsettings.json`：

```json
"Qimao": {
  "BaseUrl": "https://zuozhe.qimao.com",
  "CsrfHeaderName": "X-Csrf-Token",
  "CredentialTtlDays": 45,
  "MaxRetryCount": 3,
  "AccountInfoPath": "/front/api/author/info",
  "BookListPath": "/front/api/author/book/list",
  "CategoryListPath": "/front/api/author/book/category_list",
  "CreateBookPath": "/front/api/author/book/create",
  "VolumeListPath": "/front/api/author/volume/list",
  "ChapterListPath": "/front/api/author/chapter/list",
  "NewDraftPath": "/front/api/author/chapter/new",
  "SaveDraftPath": "/front/api/author/chapter/save_draft",
  "ShortStoryListPath": "/front/api/author/short_story/list",
  "ShortStoryCreatePath": "/front/api/author/short_story/create",
  "ShortStorySavePath": "/front/api/author/short_story/save_draft",
  "ShortStoryPublishMode": "dedicated",
  "ShortStoryEditorUrlPattern": "/front/page/editor/{storyId}"
}
```

**以上 Path 为占位默认值**，必须与抓包报告一致；可在写作配置中运行「路径探测」辅助定位。

## 四、在本系统中使用

1. **写作配置** → 填写七猫 Cookie + CSRF Token → 保存（会在线校验）
2. **书本管理** → 打开书本详情
   - **长篇**：绑定七猫作品 → **一键发布到七猫草稿箱**（自动选中全部已生成章节）
   - **短篇**：七猫 Tab → 绑定短篇 → **一键发布到七猫草稿箱**
3. 任务列表每 5 秒刷新，失败时查看 `lastError` 并对照抓包字段

## 五、故障排查

| 现象 | 处理 |
|------|------|
| 凭证校验失败 | 重新登录七猫后台，更新 Cookie/Token |
| 路径 404 / not_found | 更新 `appsettings.json` 中对应 Path |
| code=-2 参数有误 | Path 正确，检查 Form 字段名是否与抓包一致 |
| 浏览器版本不兼容 | 使用 Chrome/Edge 最新版抓包；服务端请求带现代 UA |

抓包报告 Markdown 可粘贴给 Cursor，说明：「请根据报告修正 QimaoOptions 与 QimaoAuthorClient 字段映射。」
