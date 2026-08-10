# PeaceTalk

基于 Vue 3 + Pinia + Vite 网页端、.NET 8 WebApi + SignalR、Ollama、Qdrant、SqlServer 的简约风格 AI 语音翻译与写作平台。

## 当前已包含

- Vue 3 网页端（简约灰白主题）
- 登录 / 注册页面与 JWT 鉴权
- Web Speech API 语音输入入口
- SpeechSynthesis 译文播放入口
- SignalR 流式翻译客户端
- .NET 8 WebApi 后端骨架
- JWT 登录/注册基础实现
- 密码强度校验
- SignalR TranslationHub
- Ollama `/api/generate` 流式调用
- Ollama Embedding 调用入口
- Qdrant 写入入口
- 翻译历史内存存储入口
- SqlServer 核心建表脚本
- Docker Compose：SqlServer + Qdrant

## 目录结构

```text
apps/
  desktop/                    Vue 3 网页端（PeaceTalk Web）
  server/CyberTranslator.Api/ .NET 8 WebApi 后端
docker/
  docker-compose.yml
  init.sql
storage/audio/
docs/
```

## 启动基础设施

```bash
cd docker
docker compose up -d
```

## 启动后端

```bash
cd apps/server/CyberTranslator.Api
dotnet run
```

Swagger 地址：

```text
http://localhost:5226/swagger
```

## 启动前端（网页端）

```bash
cd apps/desktop
npm install
npm run dev
```

浏览器访问：`http://127.0.0.1:5173`

- 未登录会自动跳转 `/login`
- 支持登录 / 注册、记住登录状态
- 开发环境已配置 Vite 代理（`/api`、`/hubs` → `http://localhost:5226`）
- 生产 / Tunnel：`.env` 中将 `VITE_API_BASE_URL` 留空以走同源代理

## 外网访问（cpolar）

见 [`deploy/cpolar/README.md`](deploy/cpolar/README.md)。最短路径：本机 API + `npm run dev` 后，用 cpolar 暴露 `127.0.0.1:5173`（客户端新建 http 隧道，或 `cpolar http 5173`）。

```powershell
cd f:\cursorProject\90\apps\desktop
copy .env.tunnel .env.local
npm run dev
# 另开窗口：cpolar http 5173
```

## Ollama 准备

```bash
ollama pull qwen2:7b
ollama pull nomic-embed-text
ollama serve
```

## 测试账号

可在登录页注册新账号，或使用以下示例账号（需后端已启动且数据库可用）：

```text
邮箱：demo@cyber.local
密码：Demo@123456
```

## 项目文档

详细文档见 [`docs/`](./docs/README.md)：

- [项目文档](./docs/项目文档.md) — 架构、目录、业务流程
- [API 参考](./docs/api.md) — REST 与 SignalR 接口
- [故障排查指南](./docs/故障排查指南.md) — 端到端流程检测与 Bug 定位

## 后续建议

1. 完成 Refresh Token 持久化与校验。
2. 接入真实邮件验证码与密码重置邮件。
3. 实现翻译反馈入库。
4. 修复 Translation Hub 连接泄漏、角色批量保存 API。
5. 使用 `VITE_API_BASE_URL` 环境变量配置后端地址。
