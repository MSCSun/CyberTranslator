# Cyber Translator 项目文档

赛博朋克风格 AI 语音翻译桌面系统 — 文档索引。

## 文档列表

| 文档 | 说明 |
|------|------|
| [项目文档](./项目文档.md) | 架构、目录结构、技术栈、启动方式、核心业务流程 |
| [GitHub 维护手册](./github-maintenance.md) | 克隆推送、密钥保护、大文件限制、常见拒收处理 |
| [API 参考](./api.md) | REST 与 SignalR 接口清单 |
| [知识库 RAG](./knowledge-rag.md) | 知识库问答启动依赖、格式与 API |
| [知识库对齐水跃中枢路线图](./knowledge-shuiyue-roadmap.md) | 挂现有 Knowledge：P1 图谱 / P2 OCR 演进 |
| [汇云 API / HyunAPI](./hyunapi.md) | 远程 AI 中转说明、漫剧选型、分组费率、本项目接入约定 |
| [故障排查指南](./故障排查指南.md) | 端到端流程检测、常见问题定位、Bug 处理清单 |

## 快速启动

```bash
# 1. 基础设施（SqlServer + Qdrant）
cd docker && docker compose up -d

# 2. Ollama（另开终端）
ollama pull deepseek-r1:8b
ollama pull nomic-embed-text
ollama serve

# 3. 后端
cd apps/server/CyberTranslator.Api && dotnet run

# 4. 前端
cd apps/desktop && npm install && npm run dev
```

健康检查：`GET http://localhost:5226/api/health`

## 开发账号

前端启动后会自动 DEV 登录：

- 邮箱：`demo@cyber.local`
- 密码：`Demo@123456`
