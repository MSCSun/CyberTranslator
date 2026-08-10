# cpolar 外网访问（PeaceTalk）

把 **Vite 前端** 作为入口，`/api` 与 `/hubs` 由 Vite 代理到本机 API。  
用 cpolar 把本机 `5173`（或预览 `4173`）映射到公网即可。

```text
外网浏览器
  → cpolar (HTTPS 公网域名)
  → 本机 Vite :5173 / :4173
       ├─ /          前端
       ├─ /api/*  → 127.0.0.1:5226
       └─ /hubs/* → 127.0.0.1:5226  (WebSocket)
```

## 1. 安装 cpolar

1. 打开 https://www.cpolar.com/ 注册并下载 Windows 客户端  
2. 安装后登录（客户端或命令行均可）  
3. 验证命令行（若已加入 PATH）：

```powershell
cpolar version
```

## 2. 本机先跑通服务

终端 1 — Docker：

```powershell
cd f:\cursorProject\90\docker
docker compose up -d
```

终端 2 — API：

```powershell
cd f:\cursorProject\90\apps\server\CyberTranslator.Api
dotnet run
```

终端 3 — 前端：

```powershell
cd f:\cursorProject\90\apps\desktop
copy .env.tunnel .env.local
npm run dev
```

本机确认：`http://127.0.0.1:5173` 能打开。

> `.env.local` 中 `VITE_API_BASE_URL=` **必须为空**，否则外网会请求用户自己电脑的 `localhost:5226` 而失败。

## 3. 用 cpolar 暴露 Vite

### 方式 A：图形界面（推荐）

1. 打开 cpolar 客户端  
2. 新建隧道：  
   - 协议：`http`  
   - 本地地址：`127.0.0.1:5173`  
   - 域名：免费随机 或 你购买的固定域名  
3. 启动隧道，复制给出的 `https://xxxx.cpolar.cn`（或 `.cpolar.top`）  
4. 外网浏览器打开该链接

### 方式 B：命令行

```powershell
cpolar http 5173
```

或使用脚本（需 cpolar 在 PATH 中）：

```powershell
cd f:\cursorProject\90\deploy\cpolar
.\start-cpolar.ps1
```

## 4. 预览模式（可选）

```powershell
cd f:\cursorProject\90\apps\desktop
copy .env.tunnel .env.production.local
npm run build
npm run preview
```

cpolar 本地地址改为 `127.0.0.1:4173`：

```powershell
cpolar http 4173
```

## 5. 固定域名 / 自有域名

在 cpolar 控制台购买或绑定域名后，隧道本地端口仍指向 `5173`/`4173`。  
若需要把正式域名写入 CORS（一般同源代理不必），编辑 `appsettings.json`：

```json
"Cors": {
  "AllowCpolarTunnel": true,
  "AllowedOrigins": [ "https://your-name.cpolar.cn" ]
}
```

改完后重启 API。

## 6. 排障

| 现象 | 处理 |
|------|------|
| 页面开了但接口失败 | `.env.local` 是否为空 `VITE_API_BASE_URL=`，并重启 `npm run dev` |
| 流式问答断线 | 确认暴露的是 Vite 端口，不是只暴露 5226；cpolar 需支持 WebSocket（多数套餐默认支持） |
| 502 / 无法访问 | API 未启动，或 Vite 未在对应端口监听 |
| 免费域名经常变 | 升级 cpolar 固定域名，或每次把新链接发给访问者 |

## 7. 安全提醒

- 公网可访问登录页，请使用强密码，用完可关闭隧道  
- 不要把 SQL / Qdrant / Ollama 端口单独做穿透  
- 开发用 JWT/SMTP 配置勿直接当正式生产环境  

## 8. 卸载本机 cloudflared（若以前装过）

本仓库已不再使用 Cloudflare Tunnel。可选卸载：

```powershell
winget uninstall --id Cloudflare.cloudflared
```
