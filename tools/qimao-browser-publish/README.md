# 七猫 Playwright 草稿发布

将**本站**已生成的章节正文，通过浏览器自动化填入 [七猫作家中心](https://zuozhe.qimao.com/) 并点击「存草稿」。

不依赖七猫 API 抓包，适合七猫页面流程与番茄差异较大的情况。

## 流程概览

长篇发布流程（七猫）：

```text
/front/index 作品首页 → 点击你的作品 → 点击「新建章节」→ 填标题正文 → 存草稿
```

**不要**在浏览器地址栏直接打开 `chapter_list?book_id=...`（旧配置会这样做，七猫可能异常）。

## 1. 安装

```bash
cd tools/qimao-browser-publish
npm install
```

**重要**：七猫会拦截 Playwright **直接启动**的浏览器（提示「浏览器版本不兼容」）。  
本工具使用 **原生 Edge + CDP**，与手动打开 Edge 一致。

## 2. 登录（首次）

```bash
npm run login
```

弹出 Edge，登录七猫后，回到终端 **只按 Enter**（不要输入 publish 命令）。

看到 `===== 请在下一条命令行执行 publish =====` 后，再执行第 3 步。

## 3. 发布

```bash
npm run publish -- --payload "C:\path\to\qimao-publish-xxx.json"
```

脚本自动启动/连接原生 Edge（端口 9222）并完成发布。

可选：终端 1 运行 `npm run edge:debug` 保持 Edge，终端 2 加 `--cdp http://127.0.0.1:9222`。

## 使用方式（推荐）

### 在本站 UI 操作

1. 书本管理 → 七猫 Tab → **绑定作品名**（长篇）或 **短篇 ID**
2. 勾选章节 → **Playwright 发布到草稿** → 下载 JSON
3. 终端执行（见页面提示命令）

### 命令行

```bash
npm run publish -- --payload "C:\path\to\qimao-publish-xxx.json"
```

可选：

```bash
# 只填入不点存草稿（调试选择器）
npm run publish -- --payload job.json --dry-run

# 连接你已打开的 Chrome（需用 --remote-debugging-port=9222 启动）
npm run publish -- --payload job.json --cdp http://127.0.0.1:9222
```

也可不用 JSON 文件，直接拉取 API（需 JWT）：

```bash
set CYBER_ACCESS_TOKEN=你的token
npm run publish -- --novel <书本uuid> --chapters <章id1>,<章id2>
```

## 5. 校准页面选择器（七猫改版时）

```bash
npm run codegen
```

在浏览器里走一遍：**打开作品 → 新建章节 → 填标题正文 → 存草稿**，把稳定的选择器写入 `config/selectors.json`。

重点字段：

| 配置项 | 说明 |
|--------|------|
| `longNovel.newChapterButtonText` | 「写新章节」等按钮文案 |
| `longNovel.titleInputSelectors` | 章节标题输入框 |
| `longNovel.contentEditorSelectors` | 正文编辑器（含 contenteditable） |
| `longNovel.saveDraftButtonText` | 「存草稿」按钮文案 |
| `shortStory.editorPathTemplate` | 短篇编辑页路径，含 `{storyId}` |

## 故障排查

| 现象 | 处理 |
|------|------|
| 浏览器版本不兼容 | 必须先 `npm run login`（原生 Edge），再 `npm run publish`。不要用旧版 Playwright 直启方式 |
| 只到首页、找不到标题框 | 脚本未进入「新建章节」编辑页。终端会打印每步 URL；失败时有 `qimao-error-*.png`。请手动走一遍流程后 `npm run codegen` 更新 `selectors.json` |
| 找不到作品 | 核对绑定书名；**建议同时绑定 qimaoBookId**；改 `bookChapterListPathTemplate` |
| 找不到「新建章节」按钮 | 改 `longNovel.newChapterButtonText` 为七猫页面上真实按钮文案 |
| 填不进正文 | 用 `--dry-run` 调试；优先用 contenteditable + 剪贴板粘贴 |
| 进入首页后浏览器立刻关闭 | 说明脚本报错退出了。现已改为**失败时保持浏览器打开**，终端会提示「按 Enter 后关闭」；请看清报错（常见：登录失效、找不到作品） |
| 登录失效 | 重新 `npm run login`，确认在 Edge 里能看到作品列表后再 publish |
| 弹窗挡住 | 脚本会尝试点「知道了/关闭」；可手动关掉后重跑 |

## 与本站 API

- `POST /api/novel/{id}/qimao/browser-publish-payload`  
  请求体：`{ "chapterIds": ["..."] }`  
  返回章节标题、正文及七猫绑定信息，供 Playwright 使用。
