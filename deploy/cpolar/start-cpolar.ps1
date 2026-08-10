# 启动 cpolar，把本机 Vite 暴露到公网
# 用法：先启动 API + npm run dev，再执行本脚本
param(
  [int]$Port = 5173
)

$ErrorActionPreference = "Stop"

Write-Host "PeaceTalk cpolar" -ForegroundColor Cyan
Write-Host "Local: http://127.0.0.1:$Port" -ForegroundColor Gray
Write-Host "请确认：API(:5226) 与 Vite(:$Port) 已启动，且 .env.local 中 VITE_API_BASE_URL 为空。" -ForegroundColor Yellow
Write-Host ""

$cpolar = Get-Command cpolar -ErrorAction SilentlyContinue
if (-not $cpolar) {
  Write-Host "未找到 cpolar 命令。请先安装并登录：https://www.cpolar.com/" -ForegroundColor Red
  Write-Host "若只用图形客户端，在客户端新建 http -> 127.0.0.1:$Port 即可，无需本脚本。" -ForegroundColor Yellow
  exit 1
}

try {
  $null = Invoke-WebRequest -Uri "http://127.0.0.1:$Port" -UseBasicParsing -TimeoutSec 3
} catch {
  Write-Host "无法访问 http://127.0.0.1:$Port ，请先启动前端（npm run dev 或 npm run preview）。" -ForegroundColor Red
  exit 1
}

Write-Host "启动 cpolar… 终端或客户端中会出现 https://*.cpolar.cn 公网地址。" -ForegroundColor Green
cpolar http $Port
