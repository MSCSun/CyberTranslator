using CyberTranslator.Business.Knowledge.Models;
using System.Text.Json;

namespace CyberTranslator.Business.Knowledge.Services;

public static class KnowledgeOntologyDefaults
{
    /// <summary>通用文档本体：软件说明、产品资料、制度文档等非领域专库优先使用。</summary>
    public static readonly OntologyTemplate General = new(
        "general",
        "通用知识",
        [
            "概念", "系统", "组件", "技术", "组织", "人物", "文档", "步骤", "产品", "功能"
        ],
        [
            "包含", "依赖", "属于", "关联", "使用", "实现", "描述"
        ],
        [
            "名称", "别名", "用途", "版本", "位置", "说明", "状态"
        ]);

    public static readonly OntologyTemplate DamSafety = new(
        "dam_safety",
        "大坝安全",
        [
            "大坝", "构筑物", "缺陷", "监测指标", "加固措施", "安全等级", "运行单位"
        ],
        [
            "属于", "存在缺陷", "影响指标", "采取措施", "属安全等级", "由产生"
        ],
        [
            "大坝名称", "位置", "坝型", "坝高", "库容量", "建设时间", "运行状态",
            "安全类别", "缺陷类型", "缺陷位置", "监测指标值", "加固措施", "执行单位", "时间"
        ]);

    public static readonly OntologyTemplate WaterDispatch = new(
        "water_dispatch",
        "水务调度",
        [
            "水库", "河流", "闸门", "泵站", "调度规则"
        ],
        [
            "上下游", "隶属", "适用规则", "连接"
        ],
        [
            "水位", "流量", "库容曲线", "名称", "位置", "调度约束"
        ]);

    public static IReadOnlyList<OntologyTemplate> All { get; } = [General, DamSafety, WaterDispatch];

    public static OntologyTemplate Resolve(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return General;
        return All.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase))
               ?? General;
    }

    public static string EntityTypesJson(OntologyTemplate t) =>
        JsonSerializer.Serialize(t.EntityTypes);

    public static string RelationTypesJson(OntologyTemplate t) =>
        JsonSerializer.Serialize(t.RelationTypes);

    public static string FieldHintsJson(OntologyTemplate t) =>
        JsonSerializer.Serialize(t.FieldHints);

    /// <summary>
    /// 将 LLM 返回的类型归一到本体允许列表：精确匹配 → 别名/包含 → 通用「概念」回落（仅当本体含「概念」）。
    /// </summary>
    public static string? NormalizeEntityType(string? raw, OntologyTemplate ontology)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var type = raw.Trim();
        var allow = ontology.EntityTypes;
        foreach (var a in allow)
        {
            if (string.Equals(a, type, StringComparison.OrdinalIgnoreCase))
                return a;
        }

        // 常见别名（跨本体）
        var aliases = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["概念"] = ["术语", "名词", "知识点", "主题", "Concept"],
            ["系统"] = ["平台", "服务", "应用", "System", "应用系统"],
            ["组件"] = ["模块", "部件", "服务组件", "子系统", "目录", "文件夹"],
            ["技术"] = ["框架", "语言", "工具", "中间件", "数据库", "引擎"],
            ["组织"] = ["公司", "单位", "部门", "团队", "厂商"],
            ["人物"] = ["人员", "作者", "角色", "用户"],
            ["文档"] = ["资料", "手册", "说明书", "章节", "页面"],
            ["步骤"] = ["操作", "流程", "任务", "安装步骤"],
            ["产品"] = ["商品", "方案", "套件"],
            ["功能"] = ["特性", "能力", "接口"],
            ["大坝"] = ["坝", "枢纽"],
            ["构筑物"] = ["建筑物", "结构物"],
            ["缺陷"] = ["病害", "裂缝", "渗漏", "隐患"],
            ["监测指标"] = ["指标", "测点", "监测项"],
            ["水库"] = ["库区", "蓄水池"],
        };

        foreach (var a in allow)
        {
            if (aliases.TryGetValue(a, out var list) &&
                list.Any(x => string.Equals(x, type, StringComparison.OrdinalIgnoreCase)))
                return a;
        }

        // 子串包含（短类型优先）
        foreach (var a in allow.OrderBy(x => x.Length))
        {
            if (type.Contains(a, StringComparison.OrdinalIgnoreCase) ||
                a.Contains(type, StringComparison.OrdinalIgnoreCase))
                return a;
        }

        // 通用本体：未知类型回落到「概念」，避免整窗抽取被硬过滤清空
        if (allow.Any(x => string.Equals(x, "概念", StringComparison.OrdinalIgnoreCase)))
            return "概念";

        return null;
    }

    public static string? NormalizeRelationType(string? raw, OntologyTemplate ontology)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var type = raw.Trim();
        foreach (var a in ontology.RelationTypes)
        {
            if (string.Equals(a, type, StringComparison.OrdinalIgnoreCase))
                return a;
        }

        var aliases = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["包含"] = ["含有", "由…组成", "组成", "includes"],
            ["依赖"] = ["基于", "需要", "depends"],
            ["属于"] = ["隶属", "归于", "归属"],
            ["关联"] = ["相关", "对应", "related"],
            ["使用"] = ["采用", "调用", "uses"],
            ["实现"] = ["完成", "落地"],
            ["描述"] = ["说明", "介绍"],
            ["上下游"] = ["上游", "下游"],
            ["连接"] = ["连通", "相连"],
        };

        foreach (var a in ontology.RelationTypes)
        {
            if (aliases.TryGetValue(a, out var list) &&
                list.Any(x => string.Equals(x, type, StringComparison.OrdinalIgnoreCase)))
                return a;
        }

        foreach (var a in ontology.RelationTypes.OrderBy(x => x.Length))
        {
            if (type.Contains(a, StringComparison.OrdinalIgnoreCase) ||
                a.Contains(type, StringComparison.OrdinalIgnoreCase))
                return a;
        }

        if (ontology.RelationTypes.Any(x => string.Equals(x, "关联", StringComparison.OrdinalIgnoreCase)))
            return "关联";

        return null;
    }
}
