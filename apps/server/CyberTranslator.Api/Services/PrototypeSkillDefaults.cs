namespace CyberTranslator.Api.Services;

public static class PrototypeSkillDefaults
{
    public const string DefaultName = "默认移动端 UI";

    public const string DefaultContent = """
        # 移动端 UI 原型 SKILL

        ## 设计定位
        iPhone 15 竖屏（393×852）高保真 HTML 原型，现代简洁，信息层级清晰，可直接用于产品评审。

        ## 视觉规范
        - 主色克制、对比清晰；避免紫色渐变与过度发光
        - 字体：系统字体栈（-apple-system / PingFang SC）
        - 圆角 8–16px，间距 8 的倍数；列表与卡片信息密度适中
        - 状态栏/底部 Tab 可用页面内组件模拟，禁止再包一层手机外框

        ## 交互与结构
        - 每页单一根容器（.screen / .app），铺满 393×852
        - 主导航页保留底部 Tab；详情/表单页可用顶部返回
        - 文案中文、口语化；价格/数量等关键数据写真实示例

        ## HTML 输出约束
        - 完整 HTML 文档；CSS 写在 <style>；禁止外链/CDN/script/on*
        - 禁止 phone-frame / device 机身壳、模拟刘海外框、大段 Markdown 解析进 body
        - 图片可用纯色块或 CSS 占位，不依赖外网图床
        """;

    public static string EnsureConstraints(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.Contains("393", StringComparison.Ordinal) ||
            trimmed.Contains("竖屏", StringComparison.Ordinal) ||
            trimmed.Contains("phone-frame", StringComparison.OrdinalIgnoreCase))
            return trimmed;
        return trimmed + "\n\n## HTML 输出约束\n- 按 iPhone 15 393×852 设计；禁止再包 phone-frame 外框";
    }
}
