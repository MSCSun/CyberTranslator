# MusicGen Sidecar

本地音乐生成 Sidecar，供 PeaceTalk 后端 `MusicGenSidecarProvider` 调用。

## 启动

```bash
cd tools/musicgen-sidecar
pip install -r requirements.txt
python main.py
```

服务地址：`http://localhost:8090`

## API

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | `/health` | 健康检查 |
| POST | `/generate` | 提交生成任务 |
| GET | `/jobs/{id}` | 查询任务状态 |
| GET | `/jobs/{id}/audio` | 下载 WAV |

## 后端配置

在 `appsettings.json` 中设置：

```json
"Music": {
  "DefaultProvider": "MusicGenSidecar",
  "MusicGenSidecarUrl": "http://localhost:8090"
}
```

## 升级真实 MusicGen

当前默认生成测试音调 WAV。安装 CUDA + audiocraft 后，可在 `main.py` 的 `_run_job` 中替换为 MusicGen 推理。
