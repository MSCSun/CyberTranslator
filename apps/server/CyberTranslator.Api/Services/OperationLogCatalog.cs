namespace CyberTranslator.Api.Services;

public static class OperationLogCatalog
{
    private sealed record RouteRule(string Method, string PathPattern, string Content, string Module);

    private static readonly RouteRule[] Rules =
    [
        new("POST", "/api/auth/login", "用户登录", "auth"),
        new("POST", "/api/auth/register", "用户注册", "auth"),
        new("POST", "/api/auth/logout", "用户退出登录", "auth"),
        new("POST", "/api/auth/refresh-token", "刷新登录令牌", "auth"),
        new("PUT", "/api/users/me", "修改本人资料", "system"),
        new("PUT", "/api/users/", "更新用户信息", "system"),
        new("POST", "/api/users/me/change-password", "修改本人密码", "system"),
        new("POST", "/api/users/", "重置用户密码", "system"),
        new("POST", "/api/system/roles", "创建角色", "system"),
        new("PUT", "/api/system/roles/", "更新角色", "system"),
        new("DELETE", "/api/system/roles/", "删除角色", "system"),
        new("PUT", "/api/system/roles/", "配置角色权限", "system"),
        new("PUT", "/api/system/users/", "分配用户角色", "system"),
        new("POST", "/api/system/login-sessions/", "强制下线登录会话", "system"),
        new("POST", "/api/system/login-sessions/user/", "强制下线用户全部会话", "system"),
        new("POST", "/api/model-providers", "创建 AI 模型配置", "system"),
        new("PUT", "/api/model-providers/", "更新 AI 模型配置", "system"),
        new("DELETE", "/api/model-providers/", "删除 AI 模型配置", "system"),
        new("POST", "/api/model-providers/test", "测试 AI 模型连接", "system"),
        new("POST", "/api/phrases", "新增常用语", "translation"),
        new("PUT", "/api/phrases/", "更新常用语", "translation"),
        new("DELETE", "/api/phrases/", "删除常用语", "translation"),
        new("POST", "/api/novel", "创建小说项目", "writing"),
        new("DELETE", "/api/novel/", "删除小说项目", "writing"),
        new("PATCH", "/api/novel/", "更新书本资料", "writing"),
        new("POST", "/api/novel/", "生成角色", "writing"),
        new("PUT", "/api/novel/", "保存角色", "writing"),
        new("POST", "/api/novel/", "从正文更新人物库", "writing"),
        new("POST", "/api/novel/", "生成章节目录", "writing"),
        new("DELETE", "/api/novel/", "删除章节", "writing"),
        new("POST", "/api/novel/", "发布小说", "writing"),
        new("POST", "/api/novel/", "导出小说", "writing"),
        new("PUT", "/api/novel/writing-settings", "更新写作配置", "writing"),
        new("POST", "/api/fanqie/credentials", "保存番茄凭证", "writing"),
        new("POST", "/api/fanqie/publish", "番茄章节发布", "writing"),
    ];

    public static (string Content, string Module) Resolve(string httpMethod, string path)
    {
        var method = httpMethod.ToUpperInvariant();
        var normalized = path.TrimEnd('/').ToLowerInvariant();

        if (method == "POST" && normalized.Contains("/reset-password"))
        {
            return ("重置用户密码", "system");
        }

        if (method == "PUT" && normalized.Contains("/permissions"))
        {
            return ("配置角色权限", "system");
        }

        if (method == "PUT" && normalized.Contains("/users/") && normalized.EndsWith("/roles"))
        {
            return ("分配用户角色", "system");
        }

        if (method == "POST" && normalized.Contains("/revoke-all"))
        {
            return ("强制下线用户全部会话", "system");
        }

        if (method == "POST" && normalized.EndsWith("/revoke"))
        {
            return ("强制下线登录会话", "system");
        }

        if (method == "POST" && normalized.Contains("/reconcile-from-content"))
        {
            return ("从正文更新人物库", "writing");
        }

        if (method == "PUT" && normalized.Contains("/characters") && !normalized.Contains("/reconcile"))
        {
            return ("保存角色", "writing");
        }

        if (method == "POST" && normalized.Contains("/characters") && !normalized.Contains("/reconcile"))
        {
            return ("生成角色", "writing");
        }

        foreach (var rule in Rules)
        {
            if (!string.Equals(rule.Method, method, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var pattern = rule.PathPattern.ToLowerInvariant();
            if (string.Equals(normalized, pattern, StringComparison.Ordinal))
            {
                return (rule.Content, rule.Module);
            }

            if (pattern.EndsWith('/') && normalized.StartsWith(pattern, StringComparison.Ordinal))
            {
                return (rule.Content, rule.Module);
            }
        }

        return ($"{method} {path}", ResolveModuleFromPath(path));
    }

    private static string ResolveModuleFromPath(string path)
    {
        var lower = path.ToLowerInvariant();
        if (lower.StartsWith("/api/system") || lower.StartsWith("/api/users") || lower.StartsWith("/api/model-providers"))
        {
            return "system";
        }

        if (lower.StartsWith("/api/novel") || lower.StartsWith("/api/fanqie"))
        {
            return "writing";
        }

        if (lower.StartsWith("/api/phrases") || lower.StartsWith("/api/translation"))
        {
            return "translation";
        }

        if (lower.StartsWith("/api/auth"))
        {
            return "auth";
        }

        return "other";
    }
}
