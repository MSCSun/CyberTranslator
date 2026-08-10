# PeaceTalk / CyberTranslator

基于 **Vue 3 + Pinia + Vite** 前端与 **.NET 8 Web API + SignalR** 后端的 AI 创作与知识平台，集成本地 **Ollama**、向量库 **Qdrant** 与 **SQL Server**，覆盖实时翻译、知识库问答与图谱、小说 / 漫剧 / 音乐等工作流。

仓库：[github.com/MSCSun/CyberTranslator](https://github.com/MSCSun/CyberTranslator)

## 功能概览

| 模块 | 能力 |
|------|------|
| 账号与安全 | 邮箱注册 / 登录、JWT、RBAC；可选人脸绑定与刷脸登录 |
| 实时翻译 | SignalR 流式译文、Web Speech 语音输入、SpeechSynthesis 播报、历史与常用语 |
| 知识库 | 多模态入库、父子分块、RAG 问答、本体约束图谱抽取与力导向可视化 |
| 小说写作 | 解析参考书、大纲 / 角色 / 章节生成、短篇批处理、番茄 / 七猫等发布对接 |
| 漫剧 / 音乐 | 分镜与镜头工作流、多供应商渲染；歌词与曲目生成、导出 |
| 系统运维 | 模型路由、登录会话、角色权限；Docker 一键起 SqlServer / Qdrant |

## 技术栈

| 层级 | 技术 |
|------|------|
| 前端 | Vue 3、Pinia、Vite、TypeScript、Element Plus |
| 后端 | .NET 8、SignalR、SqlSugar；Business.* 领域分层（Auth / Knowledge / Novel / …） |
| 数据 | SQL Server、Qdrant |
| AI | Ollama（对话 / Embedding / 视觉 OCR 等） |

## 目录结构

```text
apps/
  desktop/                         Vue 3 网页端
  server/
    CyberTranslator.Api/           宿主：Controllers、Hubs、Program
    src/
      CyberTranslator.Core/        跨域契约
      CyberTranslator.Common/      纯工具
      CyberTranslator.Infrastructure/
      CyberTranslator.Business.*/  各业务领域
docker/                            SqlServer、Qdrant、可选 Neo4j 等
deploy/cpolar/                     内网穿透说明
docs/                              架构、API、知识库、GitHub 维护手册
storage/                           运行时文件（不入库，需本地保留）
```

## 环境要求

- .NET 8 SDK、Node.js 18+（建议 LTS）
- Docker Desktop（基础设施）
- [Ollama](https://ollama.com)（本机推理）
- Git（推送请优先配置 [SSH Key](https://github.com/settings/keys)）

## 快速开始

### 1. 克隆

```bash
git clone git@github.com:MSCSun/CyberTranslator.git
cd CyberTranslator
```

### 2. 本地密钥（勿提交）

```powershell
cd apps/server/CyberTranslator.Api
copy appsettings.Development.json.example appsettings.Development.json
# 按需填写 Smtp、连接串等；Development.json 已被 .gitignore 忽略
```

前端按需：`apps/desktop/.env.example` → `.env.local`。

### 3. 基础设施

```bash
cd docker
docker compose up -d
```

### 4. Ollama 模型

```bash
ollama pull deepseek-r1:8b
ollama pull qwen2:7b
ollama pull nomic-embed-text
ollama pull qwen2.5vl:latest
ollama serve
```

图谱抽取默认倾向使用 `qwen2:7b`；对话 / 分析可按 `appsettings` 调整。

### 5. 后端

```bash
cd apps/server/CyberTranslator.Api
dotnet run
```

- Swagger：http://localhost:5226/swagger  
- 健康检查：`GET http://localhost:5226/api/health`

### 6. 前端

```bash
cd apps/desktop
npm install
npm run dev
```

浏览器打开：http://127.0.0.1:5173  

- 未登录跳转 `/login`  
- 开发环境 Vite 已代理 `/api`、`/hubs` → `http://localhost:5226`  
- 生产或 Tunnel：将 `VITE_API_BASE_URL` 留空，走同源相对路径  

### 测试账号

后端与数据库就绪后，可在登录页注册，或使用：

```text
邮箱：demo@cyber.local
密码：Demo@123456
```

## 外网访问（cpolar）

详见 [`deploy/cpolar/README.md`](deploy/cpolar/README.md)。本机 API + 前端 `npm run dev` 后，用 cpolar 暴露 `5173`：

```powershell
cd apps/desktop
copy .env.tunnel .env.local
npm run dev
# 另开窗口
cpolar http 5173
```

## 知识图谱（简要）

1. 知识资料 → 选择空间本体（通用文档用「通用知识」，大坝专库用「大坝安全」）  
2. 资料 Ready 后执行「深度抽取」  
3. 左侧「图谱」Tab 查看力导向可视化；可选同步 Neo4j（需容器与配置开启）  

更多见 [知识库 RAG](./docs/knowledge-rag.md)、[水跃中枢路线图](./docs/knowledge-shuiyue-roadmap.md)。

## 文档索引

| 文档 | 说明 |
|------|------|
| [docs/README.md](./docs/README.md) | 文档总索引 |
| [项目文档](./docs/项目文档.md) | 架构、目录、业务流程 |
| [GitHub 维护手册](./docs/github-maintenance.md) | 克隆推送、密钥、100MB 限制与拒收处理 |
| [API 参考](./docs/api.md) | REST 与 SignalR |
| [故障排查指南](./docs/故障排查指南.md) | 端到端排查与常见问题 |
| [知识库 RAG](./docs/knowledge-rag.md) | 问答依赖与接口 |
| [HyunAPI](./docs/hyunapi.md) | 远程中转与漫剧约定 |

## 贡献与同步

日常：`git pull` → 开发 → `git status` 确认无密钥 / 大文件 → `commit` → `git push`。  
大资料、`docs/资料/`、`tools/ffmpeg`、`.env` 与 `appsettings.Development.json` **不要提交**。细则见 [GitHub 维护手册](./docs/github-maintenance.md)。
