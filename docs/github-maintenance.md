# GitHub 仓库维护手册

仓库：[https://github.com/MSCSun/CyberTranslator](https://github.com/MSCSun/CyberTranslator)  
默认分支：`main`  
远程：`git@github.com:MSCSun/CyberTranslator.git`（SSH）或 HTTPS 等价地址

本文说明如何日常同步代码、保护密钥、规避大文件拒收，以及常见推送问题处理。

---

## 1. 克隆与身份验证

### 首次克隆

```powershell
git clone git@github.com:MSCSun/CyberTranslator.git
cd CyberTranslator
```

### SSH（推荐）

1. 本机已有公钥：`%USERPROFILE%\.ssh\id_rsa.pub`
2. 打开 [GitHub SSH keys](https://github.com/settings/keys) → New SSH key → 粘贴公钥
3. 验证：

```powershell
ssh -T git@github.com
# 成功会看到：Hi MSCSun! You've successfully authenticated...
```

### HTTPS + Token

若不用 SSH，使用 [Personal Access Token](https://github.com/settings/tokens)（勾选 `repo`），`git push` 时密码栏填 Token。

---

## 2. 日常开发与推送

### 推荐工作流

```powershell
# 1. 更新本地
git pull origin main

# 2. 开发……改完后检查（确认无密钥、无大文件）
git status
git diff

# 3. 提交
git add .
git commit -m "简述改动目的（why），而非文件清单"

# 4. 推送
git push origin main
```

### 分支建议（多人协作时）

| 分支 | 用途 |
|------|------|
| `main` | 可运行主干，保持可编译 |
| `feature/xxx` | 功能开发 |
| `fix/xxx` | 缺陷修复 |

```powershell
git checkout -b feature/knowledge-graph-ui
# …开发…
git push -u origin feature/knowledge-graph-ui
# 在 GitHub 上开 Pull Request → 合并进 main
```

单人维护时可直接在 `main` 上提交，仍建议小步、可回滚的提交信息。

### 提交信息约定

- 用中文或英文均可，一句话说明**为什么**改
- 示例：`fix: 图谱抽取兼容 evidenceChunkIndex 为数组`  
- 避免：`update`、`改了一下` 这类无法检索的描述

---

## 3. 绝不能提交的内容

根目录 `.gitignore` 已覆盖常见项，推送前仍请人工确认 `git status`。

| 类别 | 示例 | 处理方式 |
|------|------|----------|
| 密钥 / 本地配置 | `appsettings.Development.json`、`.env*`、SMTP 授权码、API Key | 只放本机；仓库用 `*.example` |
| 运行时数据 | `storage/`、`结果地址/`、`output/` | 本地保留，不入库 |
| 构建产物 | `bin/`、`obj/`、`node_modules/`、`dist/` | 各环境自行还原 |
| 大体积工具链 | `tools/ffmpeg/` | 本机自行安装 ffmpeg |
| 大资料包 | `docs/资料/`、`*.pptx` / `*.ppt` / `*.pdf` | 本地或网盘；勿推 GitHub |
| 临时脚本产物 | `tmp-*`、`_drama_token.txt` 等 | 忽略 |

### 本地密钥怎么配（克隆后必做）

后端：

```powershell
cd apps/server/CyberTranslator.Api
copy appsettings.Development.json.example appsettings.Development.json
# 编辑 Development.json：填入 Smtp、连接串等真实值
```

前端（按需）：

```powershell
cd apps/desktop
copy .env.example .env.local
```

Docker（按需）：

```powershell
cd docker
copy .env.example .env
```

`appsettings.json` 中的密钥字段应为**空占位**；真实值只写在已被 ignore 的 Development / `.env` 里。

---

## 4. GitHub 文件大小限制

| 限制 | 说明 |
|------|------|
| 单文件 **> 100 MB** | `pre-receive hook` **直接拒收**（曾发生在 `docs/资料/*.pptx` ≈ 141 MB） |
| 单文件 **> 50 MB** | 警告，仍可推，但不推荐 |
| 仓库总体积 | 尽量精简；资料、视频、安装包走网盘 / Release Asset / Git LFS |

### 若不慎把大文件加进提交

在**尚未成功推送**或可接受改写历史时：

```powershell
# 从索引移除并 ignore（示例）
git rm -r --cached -- "docs/资料"
# 确认 .gitignore 已包含 docs/资料/ 等规则
git add .gitignore
git commit --amend --no-edit   # 仅当该提交尚未被他人拉取时
# 或新建一次 commit 删除跟踪

git gc --prune=now
git push origin main
```

若大文件**已经推上远程**，需用 `git filter-repo` / BFG 清理历史后再 force-push（危险操作，先备份，且与协作者沟通）。

超大文件长期方案：[Git LFS](https://git-lfs.github.com)（仍有配额；资料类更建议外置存储）。

---

## 5. 克隆后本地启动检查清单

```text
□ git clone / pull 成功
□ 复制 appsettings.Development.json.example → Development.json 并填密钥
□ docker compose up -d（SqlServer / Qdrant 等）
□ Ollama 模型已拉取
□ dotnet run（Api）
□ npm install && npm run dev（desktop）
□ 浏览器可打开登录页；Swagger http://localhost:5226/swagger
```

更完整的业务文档见 [docs/README.md](./README.md)。

---

## 6. 发布与版本标签（可选）

```powershell
git tag -a v1.0.0 -m "Release 1.0.0"
git push origin v1.0.0
```

在 GitHub → Releases 可附安装说明；**大于 100MB 的安装包/资料请用 Release 附件或外部链接**，不要塞进 Git 树。

---

## 7. 常见问题

### `Permission denied (publickey)`

SSH 公钥未加到 GitHub，或当前终端没用到对应私钥。按第 1 节重新添加公钥。

### `GH001: Large files detected` / `exceeds GitHub's file size limit of 100.00 MB`

提交里含 >100MB 文件。按第 4 节从历史移除后再推。

### `remote rejected` / `pre-receive hook declined`

多为大文件或分支保护规则。看 remote 返回的具体 `error:` 行。

### 推送后仓库里出现真实密码

1. **立刻轮换**该密钥（邮箱授权码、JWT SigningKey、第三方 API Key）  
2. 从仓库删除明文并提交  
3. 若已公开过，视为泄露，仅删文件不够，必须轮换凭证  

### 本地有改动但 `.gitignore` 已忽略却仍被跟踪

```powershell
git rm -r --cached -- path/to/file
git add .
git commit -m "stop tracking ignored path"
```

---

## 8. 维护者速查

| 事项 | 命令 / 链接 |
|------|-------------|
| 仓库主页 | https://github.com/MSCSun/CyberTranslator |
| 当前远程 | `git remote -v` |
| 同步 | `git pull` → 开发 → `git push` |
| 看将推送什么 | `git status` / `git log origin/main..HEAD` |
| 忽略规则 | 根目录 `.gitignore` |
| 配置模板 | `appsettings.Development.json.example`、`.env.example` |

---

## 9. 与本仓库相关的约定摘要

1. **Public 仓库**：默认无真实密钥；密钥只在本机 Development / `.env`。  
2. **`docs/资料/` 不入库**：汇报 PPT、样例视频等仅本地。  
3. **`tools/ffmpeg` 不入库**：各环境自行安装。  
4. **图谱 / 知识库数据在数据库与 `storage/`**：克隆代码不会带上你的业务数据，需自备 SqlServer / Qdrant。  
5. 改完 ignore 或清过大文件后，确认 `git push` 成功再关掉终端。
