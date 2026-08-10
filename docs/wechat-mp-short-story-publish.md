# 微信公众号短篇发布

## 前置条件

- 已认证订阅号或服务号
- 开通「发布能力」与草稿箱接口权限
- 在写作配置中填写 **AppId**、**AppSecret**

## 发布流程（本系统）

1. `GET /cgi-bin/token` 获取 `access_token`
2. `POST /cgi-bin/draft/add` 创建图文草稿（HTML 正文）
3. `POST /cgi-bin/freepublish/submit` 提交发布（immediate 模式）

## HTML 规范

- 正文使用 `<section>` + 多个 `<p>` 段落
- 段首使用全角空格 `　　` 缩进
- 图片需先 `uploadimg` 获取 URL（当前版本不含自动封面）

## 常见错误

| errcode | 说明 |
|---------|------|
| 40001 | access_token 无效，检查 AppSecret |
| 45106 | 发布频次限制 |
| 53503 | 正文 HTML 格式不合法 |

## 配置

`appsettings.json`:

```json
"WeChatMp": {
  "ApiBaseUrl": "https://api.weixin.qq.com"
}
```

## 合规

遵守微信公众平台运营规范，控制群发/发布频率。
