namespace CyberTranslator.Api.Services;

public static class RbacPermissions
{
    public const string UsersReadSelf = "users.read.self";
    public const string UsersReadAll = "users.read.all";
    public const string UsersWriteSelf = "users.write.self";
    public const string UsersWriteAll = "users.write.all";
    public const string UsersPasswordSelf = "users.password.self";
    public const string UsersPasswordReset = "users.password.reset";

    public const string RolesRead = "roles.read";
    public const string RolesWrite = "roles.write";
    public const string PermissionsRead = "permissions.read";
    public const string RbacAssign = "rbac.assign";

    public const string TranslationUse = "translation.use";
    public const string PhrasesRead = "phrases.read";
    public const string PhrasesWrite = "phrases.write";

    public const string NovelUse = "novel.use";
    public const string WritingSettingsRead = "writing.settings.read";
    public const string WritingSettingsWrite = "writing.settings.write";

    public const string MenuSystemUsers = "menu.system.users";
    public const string MenuSystemRoles = "menu.system.roles";
    public const string MenuSystemPermissions = "menu.system.permissions";
    public const string MenuSystemModels = "menu.system.models";
    public const string MenuSystemSessions = "menu.system.sessions";

    public const string SessionsReadAll = "sessions.read.all";
    public const string SessionsRevoke = "sessions.revoke";

    public const string OperationLogsReadAll = "operation_logs.read.all";
    public const string MenuSystemOperationLogs = "menu.system.operation_logs";

    public const string MenuHome = "menu.home";
    public const string MenuTranslationTranslate = "menu.translation.translate";
    public const string MenuTranslationHistory = "menu.translation.history";
    public const string MenuTranslationFavorites = "menu.translation.favorites";
    public const string MenuTranslationPhrases = "menu.translation.phrases";
    public const string MenuWritingBooks = "menu.writing.books";
    public const string MenuWritingNovel = "menu.writing.novel";
    public const string MenuWritingShortStory = "menu.writing.short_story";
    public const string MenuWritingShortStorySkills = "menu.writing.short_story_skills";
    public const string MenuWritingShortStoryBatch = "menu.writing.short_story_batch";
    public const string MenuWritingSettings = "menu.writing.settings";
    public const string ShortStorySkillsManage = "short_story_skills.manage";
    public const string ShortStoryBatchManage = "short_story_batch.manage";

    public const string MusicUse = "music.use";
    public const string MusicProvidersRead = "music.providers.read";
    public const string MusicProvidersWrite = "music.providers.write";
    public const string MenuMusicProjects = "menu.music.projects";
    public const string MenuMusicStudio = "menu.music.studio";
    public const string MenuMusicProviders = "menu.music.providers";
    public const string MenuMusicSkills = "menu.music.skills";
    public const string MusicSkillsManage = "music.skills.manage";

    public const string DramaUse = "drama.use";
    public const string DramaSkillsManage = "drama.skills.manage";
    public const string DramaProvidersRead = "drama.providers.read";
    public const string DramaProvidersWrite = "drama.providers.write";
    public const string MenuDramaProjects = "menu.drama.projects";
    public const string MenuDramaStudio = "menu.drama.studio";
    public const string MenuDramaSkills = "menu.drama.skills";
    public const string MenuDramaProviders = "menu.drama.providers";

    public const string PrototypeUse = "prototype.use";
    public const string PrototypeSkillsManage = "prototype.skills.manage";
    public const string MenuPrototypeStudio = "menu.prototype.studio";
    public const string MenuPrototypeSkills = "menu.prototype.skills";

    public const string ModelsRead = "models.read";
    public const string ModelsWrite = "models.write";

    public const string ExternalAgentRun = "external.agent.run";
    public const string ExternalAgentManage = "external.agent.manage";
    public const string MenuExternalAgent = "menu.external.agent";
    public const string MenuExternalAgentSettings = "menu.external.agent.settings";

    public const string KnowledgeUse = "knowledge.use";
    public const string MenuKnowledge = "menu.knowledge";
    public const string MenuKnowledgeAssets = "menu.knowledge.assets";

    public const string RoleSuperAdmin = "SuperAdmin";
    public const string RoleAdmin = "Admin";
    public const string RoleUser = "User";
    public const string RoleGuest = "Guest";

    public static IReadOnlyList<(string Code, string Name, string Module, string Description)> Catalog { get; } =
    [
        (UsersReadSelf, "查看本人账户", "users", "查看自己的账户信息"),
        (UsersReadAll, "查看全部用户", "users", "查看用户列表"),
        (UsersWriteSelf, "编辑本人账户", "users", "修改自己的昵称、邮箱"),
        (UsersWriteAll, "编辑全部用户", "users", "修改任意用户的账户与状态"),
        (UsersPasswordSelf, "修改本人密码", "users", "修改自己的登录密码"),
        (UsersPasswordReset, "重置用户密码", "users", "管理员重置他人密码"),
        (RolesRead, "查看角色", "rbac", "查看角色列表与权限分配"),
        (RolesWrite, "管理角色", "rbac", "创建、编辑、删除自定义角色"),
        (PermissionsRead, "查看权限", "rbac", "查看系统权限清单"),
        (RbacAssign, "分配用户角色", "rbac", "为用户分配或移除角色"),
        (TranslationUse, "使用翻译", "translation", "实时翻译、历史、收藏"),
        (PhrasesRead, "查看常用语", "phrases", "查看常用语列表"),
        (PhrasesWrite, "管理常用语", "phrases", "新增、编辑、删除常用语"),
        (NovelUse, "使用写作", "novel", "AI 写作与参考库解析"),
        (WritingSettingsRead, "查看写作配置", "writing", "查看参考库解析并发等配置"),
        (WritingSettingsWrite, "修改写作配置", "writing", "修改参考库解析并发等配置"),
        (MenuSystemUsers, "菜单-用户管理", "menu", "显示系统菜单中的用户管理"),
        (MenuSystemRoles, "菜单-角色管理", "menu", "显示系统菜单中的角色管理"),
        (MenuSystemPermissions, "菜单-权限清单", "menu", "显示系统菜单中的权限清单"),
        (MenuSystemModels, "菜单-AI模型配置", "menu", "显示系统菜单中的 AI 模型配置"),
        (MenuSystemSessions, "菜单-登录管理", "menu", "显示系统菜单中的登录管理"),
        (SessionsReadAll, "查看登录会话", "sessions", "查看用户登录 IP、来源与在线状态"),
        (SessionsRevoke, "强制下线", "sessions", "手动下线指定登录会话"),
        (OperationLogsReadAll, "查看操作日志", "operation_logs", "查看系统操作审计日志"),
        (MenuSystemOperationLogs, "菜单-操作日志", "menu", "显示系统菜单中的操作日志"),
        (MenuHome, "菜单-首页", "menu", "显示首页入口"),
        (MenuTranslationTranslate, "菜单-实时翻译", "menu", "显示翻译助手下的实时翻译"),
        (MenuTranslationHistory, "菜单-翻译历史", "menu", "显示翻译助手下的翻译历史"),
        (MenuTranslationFavorites, "菜单-收藏夹", "menu", "显示翻译助手下的收藏夹"),
        (MenuTranslationPhrases, "菜单-常用语", "menu", "显示翻译助手下的常用语"),
        (MenuWritingBooks, "菜单-书本管理", "menu", "显示写作系统下的书本管理"),
        (MenuWritingNovel, "菜单-AI写作", "menu", "显示写作系统下的 AI 写作"),
        (MenuWritingShortStory, "菜单-短篇创作", "menu", "显示写作系统下的短篇创作"),
        (MenuWritingShortStorySkills, "菜单-短篇SKILL", "menu", "显示写作系统下的短篇 SKILL 管理"),
        (MenuWritingShortStoryBatch, "菜单-短篇批量生产", "menu", "显示写作系统下的短篇批量生产"),
        (ShortStorySkillsManage, "管理短篇SKILL", "novel", "创建、编辑、删除短篇 SKILL 模板"),
        (ShortStoryBatchManage, "管理短篇批量生产", "novel", "创建与管理短篇批量生产战役"),
        (MenuWritingSettings, "菜单-写作配置", "menu", "显示写作系统下的写作配置"),
        (MusicUse, "使用 AI 音乐", "music", "创建音乐项目、生成与导出"),
        (MusicProvidersRead, "查看音乐 Provider", "music", "查看音乐 AI Provider 配置"),
        (MusicProvidersWrite, "管理音乐 Provider", "music", "配置音乐 AI Provider API Key"),
        (MenuMusicProjects, "菜单-音乐项目", "menu", "显示 AI 音乐下的项目管理"),
        (MenuMusicStudio, "菜单-音乐工作台", "menu", "显示 AI 音乐下的创作工作台"),
        (MenuMusicProviders, "菜单-音乐 Provider", "menu", "显示 AI 音乐 Provider 配置"),
        (MenuMusicSkills, "菜单-音乐 SKILL", "menu", "显示 AI 音乐 SKILL 管理"),
        (MusicSkillsManage, "管理音乐SKILL", "music", "创建、编辑、删除音乐 SKILL 模板"),
        (DramaUse, "使用 AI 漫剧", "drama", "创建漫剧项目、生成剧本与视频"),
        (DramaSkillsManage, "管理漫剧SKILL", "drama", "创建、编辑、删除漫剧 SKILL 模板"),
        (DramaProvidersRead, "查看漫剧 Provider", "drama", "查看视频 AI Provider 配置"),
        (DramaProvidersWrite, "管理漫剧 Provider", "drama", "配置视频 AI Provider API Key"),
        (MenuDramaProjects, "菜单-漫剧项目", "menu", "显示 AI 漫剧下的项目管理"),
        (MenuDramaStudio, "菜单-漫剧工作台", "menu", "显示 AI 漫剧下的创作工作台"),
        (MenuDramaSkills, "菜单-漫剧 SKILL", "menu", "显示 AI 漫剧 SKILL 管理"),
        (MenuDramaProviders, "菜单-漫剧 Provider", "menu", "显示 AI 漫剧 Provider 配置"),
        (PrototypeUse, "使用 UI 原型", "prototype", "根据想法生成 HTML/CSS 界面原型"),
        (PrototypeSkillsManage, "管理 UI SKILL", "prototype", "创建、编辑、删除 UI 原型 SKILL 模板"),
        (MenuPrototypeStudio, "菜单-UI 原型", "menu", "显示 UI 原型工作台"),
        (MenuPrototypeSkills, "菜单-UI SKILL", "menu", "显示 UI 原型 SKILL 管理"),
        (ModelsRead, "查看模型配置", "models", "查看 AI 模型供应商配置"),
        (ModelsWrite, "管理模型配置", "models", "新增、编辑、删除 AI 模型配置"),
        (ExternalAgentRun, "运行外部 Agent", "external_agent", "提交 Cursor 桥接任务并查看结果"),
        (ExternalAgentManage, "管理外部 Agent 配置", "external_agent", "配置 Python/脚本/Cursor/续杯路径"),
        (MenuExternalAgent, "菜单-外部 Agent", "menu", "显示外部 Agent 工作台"),
        (MenuExternalAgentSettings, "菜单-外部 Agent 设置", "menu", "显示外部 Agent 路径配置"),
        (KnowledgeUse, "使用知识库问答", "knowledge", "资料入库、检索问答与引用导出"),
        (MenuKnowledge, "菜单-知识库问答", "menu", "显示知识库问答工作台"),
        (MenuKnowledgeAssets, "菜单-知识资料", "menu", "显示知识资料上传与解析预览"),
    ];

    public static IReadOnlyList<string> AllCodes { get; } = Catalog.Select(x => x.Code).ToList();
}
